using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace AlmediaSDK.UI
{
    internal static class AlmediaUIManager
    {
        private const string CanvasName = "AlmediaLinkNotificationCanvas";
        private const string BannerCanvasName = "AlmediaLinkBannerCanvas";
        private const int RememberedButtonNotificationIds = 128;

        private struct PendingMessage
        {
            public AlmediaButtonNotification Message;
            public float ExpiresAt;
        }

        private static AlmediaNotificationsController _notifications;
        private static GameObject _notificationsRoot;
        private static ActivityOverlayController _activityOverlay;
        private static AlmediaLinkPopupController _popup;
        private static AlmediaLinkPopupController _popupPrefab;
        private static AlmediaLinkBannerController _banner;
        private static GameObject _bannerRoot;
        private static bool _initialized;
        private static bool _missingLinkPopupWarned;
        private static bool _popupWithoutCanvasWarned;
        private static readonly HashSet<string> _missingPrefabsLogged = new HashSet<string>();
        private static readonly List<PendingMessage> _pendingMessages = new List<PendingMessage>();
        private static readonly HashSet<string> _seenButtonNotificationIds = new HashSet<string>(StringComparer.Ordinal);
        private static readonly Queue<string> _seenButtonNotificationOrder = new Queue<string>();

        internal static void Initialize()
        {
            if (_initialized) return;
            Almedia.OnNotificationsReceived += HandleNotifications;
            Almedia.OnButtonNotificationsReceived += HandleButtonNotifications;
            Almedia.OnStatusChanged += HandleStatusChanged;
            Almedia.OnLinkCompleted += HandleLinkCompleted;
            Almedia.OnErrorOccurred += HandleErrorOccurred;
            Almedia.OnScreenPresented += HandleScreenPresented;
            Almedia.OnScreenDismissed += HandleScreenDismissed;
            NotificationCardController.OnStackedCardTapped += HandleStackedCardTapped;
            _initialized = true;
        }

        internal static void Cleanup()
        {
            Almedia.OnNotificationsReceived -= HandleNotifications;
            Almedia.OnButtonNotificationsReceived -= HandleButtonNotifications;
            Almedia.OnStatusChanged -= HandleStatusChanged;
            Almedia.OnLinkCompleted -= HandleLinkCompleted;
            Almedia.OnErrorOccurred -= HandleErrorOccurred;
            Almedia.OnScreenPresented -= HandleScreenPresented;
            Almedia.OnScreenDismissed -= HandleScreenDismissed;
            NotificationCardController.OnStackedCardTapped -= HandleStackedCardTapped;
            _initialized = false;
            _missingPrefabsLogged.Clear();
            _missingLinkPopupWarned = false;
            _popupWithoutCanvasWarned = false;
            _pendingMessages.Clear();
            _seenButtonNotificationIds.Clear();
            _seenButtonNotificationOrder.Clear();

            if (_notificationsRoot != null)
                Object.Destroy(_notificationsRoot);
            _notificationsRoot = null;
            _notifications = null;
            _activityOverlay = null;

            if (_bannerRoot != null)
                Object.Destroy(_bannerRoot);
            _bannerRoot = null;
            _banner = null;

            if (_popup != null)
                Object.Destroy(_popup.gameObject);
            _popup = null;
            _popupPrefab = null;

            OfferPopupPresenter.Cleanup();
        }

        #region Link popup

        internal static void CloseLinkPopup() => LivePopup()?.Close();

        internal static void ShowLinkPopup(AlmediaLinkPopupController prefab, AlmediaLinkSource source)
            => ShowPopup(prefab, source);

        /// <summary>False when there is no popup to show or the popup failed to open.</summary>
        private static bool ShowPopup(AlmediaLinkPopupController prefab, AlmediaLinkSource source)
        {
            if (prefab == null) return false;
            Initialize();
            if (PopupAlreadyOpen()) return true;

            if (_popup != null && _popupPrefab != prefab)
            {
                Object.Destroy(_popup.gameObject);
                _popup = null;
            }
            if (_popup == null)
            {
                WarnIfNoCanvas(prefab);
                _popup = Object.Instantiate(prefab);
                Object.DontDestroyOnLoad(_popup.gameObject);
                _popupPrefab = prefab;
            }

            try
            {
                _popup.Present(source);
                OfferPopupPresenter.Close();
                return true;
            }
            catch (Exception e)
            {
                var failed = _popup;
                _popup = null;
                _popupPrefab = null;
                if (failed != null)
                {
                    failed.gameObject.SetActive(false);
                    Object.Destroy(failed.gameObject);
                }
                AlmediaLog.Error($"Link popup '{prefab.name}' failed to open: {e.GetType().Name}: {e.Message}");
                return false;
            }
        }

        internal static void ShowResolvedLinkPopup(AlmediaLinkPopupController buttonPopup, AlmediaLinkSource source)
        {
            if (PopupAlreadyOpen()) return;

            var settings = AlmediaSettings.Load();
            AlmediaLinkPopupController popup = buttonPopup;
            if (settings != null)
            {
                if (buttonPopup != null)
                    popup = settings.LegacyLinkPopupOverride != null ? settings.LegacyLinkPopupOverride : buttonPopup;
                else
                    popup = settings.LinkPopupPrefab != null ? settings.LinkPopupPrefab : settings.LegacyLinkPopupOverride;
            }

            if (popup != null)
            {
                if (ShowPopup(popup, source)) return;
                AlmediaLog.Warning("ShowLink: the link popup did not open; linking starts directly.");
            }
            else if (!_missingLinkPopupWarned)
            {
                _missingLinkPopupWarned = true;
                AlmediaLog.Warning(
                    "ShowLink: no Link Popup assigned in Almedia > Settings; linking starts directly. " +
                    "Assign the Link Popup there to show the popup first.");
            }
            Almedia.StartLinking(source.Placement);
        }

        private static void WarnIfNoCanvas(AlmediaLinkPopupController prefab)
        {
            if (_popupWithoutCanvasWarned || prefab.GetComponent<Canvas>() != null) return;
            _popupWithoutCanvasWarned = true;
            AlmediaLog.Warning($"Link popup '{prefab.name}' has no Canvas on its root object, so it cannot render. Put a Canvas on the prefab's root.");
        }

        private static bool PopupAlreadyOpen()
        {
            var popup = LivePopup();
            if (popup == null || !popup.IsOpen) return false;
            AlmediaLog.Debug("A link popup is already open.");
            return true;
        }

        // Null once the host has destroyed the instance.
        private static AlmediaLinkPopupController LivePopup()
        {
            if (_popup == null)
            {
                _popup = null;
                _popupPrefab = null;
            }
            return _popup;
        }

        private static void HandleStatusChanged(AlmediaStatus status) => LivePopup()?.HandleStatusChanged(status);

        private static void HandleLinkCompleted(string linkedAt) => LivePopup()?.Close();

        private static void HandleErrorOccurred(AlmediaError error)
        {
            if (error == null || error.Code != AlmediaErrorCode.LinkingFailed) return;
            LivePopup()?.Close();
        }

        private static void HandleScreenPresented(AlmediaScreen screen) => LivePopup()?.HandleScreenPresented(screen);

        private static void HandleScreenDismissed(AlmediaScreen screen, AlmediaInAppScreenResult result)
            => LivePopup()?.HandleScreenDismissed(screen, result);

        #endregion

        #region Notifications

        private static void HandleNotifications(List<AlmediaNotification> notifications)
        {
            if (!ShouldShowDefaultNotificationUI()) return;
            EnsureNotificationsControllerExists();
            if (_notifications != null)
                _notifications.Deliver(notifications);
        }

        // Never both: performing the action tracks the click. Returns true when the action started.
        internal static bool TapNotification(AlmediaNotification notification)
        {
            if (notification.Action != null)
                return Almedia.PerformActionCore(notification);
            Almedia.TrackNotificationClick(notification.Id);
            return false;
        }

        private static void HandleStackedCardTapped(List<AlmediaNotification> notifications)
        {
            if (notifications == null || notifications.Count == 0) return;
            EnsureActivityOverlayExists();
            if (_activityOverlay != null)
                _activityOverlay.Show(notifications);
        }

        private static bool ShouldShowDefaultNotificationUI()
        {
            var settings = AlmediaSettings.Load();
            return settings != null && settings.EnableDefaultNotificationUI;
        }

        private static void EnsureNotificationsControllerExists()
        {
            if (_notifications != null) return;
            if (_notificationsRoot != null)
                Object.Destroy(_notificationsRoot);

            var prefab = RequirePrefab(AlmediaSettings.Load()?.NotificationCardPrefab, "Notification Card");
            if (prefab == null) return;

            if (prefab.GetComponent<Canvas>() != null)
            {
                _notifications = Object.Instantiate(prefab);
                _notificationsRoot = _notifications.gameObject;
            }
            else
            {
                _notificationsRoot = CreateOverlayCanvas(CanvasName);
                _notifications = Object.Instantiate(prefab, _notificationsRoot.transform);
            }
            Object.DontDestroyOnLoad(_notificationsRoot);
        }

        private static GameObject CreateOverlayCanvas(string name)
        {
            var canvasGo = new GameObject(name);

            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 9999;

            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(780, 1688);
            scaler.matchWidthOrHeight = 0.8f;

            canvasGo.AddComponent<GraphicRaycaster>();
            return canvasGo;
        }

        private static void EnsureActivityOverlayExists()
        {
            if (_activityOverlay != null) return;

            var prefab = RequirePrefab(AlmediaSettings.Load()?.ActivityOverlayPrefab, "Activity Overlay");
            if (prefab == null) return;

            var canvas = _notifications != null ? _notifications.GetComponentInParent<Canvas>() : null;
            if (canvas == null)
            {
                AlmediaLog.Warning("Cannot create ActivityOverlay: the notification canvas does not exist.");
                return;
            }

            _activityOverlay = Object.Instantiate(prefab, canvas.transform);
        }

        // Warn-once resolver. The editor keeps these references in lockstep with the
        // EnableDefaultNotificationUI toggle, so a null here means a hand-edited settings asset.
        private static T RequirePrefab<T>(T prefab, string featureName) where T : Object
        {
            if (prefab != null) return prefab;
            if (_missingPrefabsLogged.Add(featureName))
            {
                AlmediaLog.Warning(
                    $"{featureName} prefab is not assigned in Almedia > Settings while the default " +
                    "notification UI is enabled. Assign it there (re-ticking " +
                    "'Enable Default Notification UI' restores the bundled prefabs), or disable the default UI.");
            }
            return null;
        }

        #endregion

        #region Button notifications

        private static void HandleButtonNotifications(List<AlmediaButtonNotification> notifications)
        {
            List<AlmediaButtonNotification> banners = null;
            bool queued = false;
            float now = Time.realtimeSinceStartup;
            float expiresAt = now + AlmediaLinkButtonController.MessageWaitSeconds;
            _pendingMessages.RemoveAll(pending => pending.ExpiresAt < now);
            foreach (var notification in notifications)
            {
                if (IsReplay(notification.Id))
                {
                    AlmediaLog.Debug($"Dropping replayed button notification '{notification.Id}'");
                    continue;
                }
                if (notification.Display == AlmediaButtonDisplay.Banner)
                {
                    (banners ??= new List<AlmediaButtonNotification>()).Add(notification);
                    continue;
                }
                _pendingMessages.Add(new PendingMessage { Message = notification, ExpiresAt = expiresAt });
                queued = true;
            }

            if (banners != null && ShouldShowDefaultNotificationUI())
            {
                EnsureBannerExists();
                if (_banner != null) _banner.Deliver(banners);
            }
            if (queued) AlmediaLinkButtonController.OfferMessagesToEnabled();
        }

        internal static bool TryTakeButtonMessage(out AlmediaButtonNotification message)
        {
            float now = Time.realtimeSinceStartup;
            while (_pendingMessages.Count > 0)
            {
                var pending = _pendingMessages[0];
                _pendingMessages.RemoveAt(0);
                if (pending.ExpiresAt < now)
                {
                    AlmediaLog.Debug($"Dropping button notification '{pending.Message.Id}': no Link button could show it in time");
                    continue;
                }
                message = pending.Message;
                return true;
            }
            message = null;
            return false;
        }

        private static bool IsReplay(string id)
        {
            if (!_seenButtonNotificationIds.Add(id)) return true;
            _seenButtonNotificationOrder.Enqueue(id);
            if (_seenButtonNotificationOrder.Count > RememberedButtonNotificationIds)
                _seenButtonNotificationIds.Remove(_seenButtonNotificationOrder.Dequeue());
            return false;
        }

        private static void EnsureBannerExists()
        {
            if (_banner != null) return;
            if (_bannerRoot != null)
                Object.Destroy(_bannerRoot);

            var prefab = RequirePrefab(AlmediaSettings.Load()?.LinkBannerPrefab, "Link Banner");
            if (prefab == null) return;

            if (prefab.GetComponent<Canvas>() != null)
            {
                _banner = Object.Instantiate(prefab);
                _bannerRoot = _banner.gameObject;
            }
            else
            {
                _bannerRoot = CreateOverlayCanvas(BannerCanvasName);
                _banner = Object.Instantiate(prefab, _bannerRoot.transform);
            }
            Object.DontDestroyOnLoad(_bannerRoot);
        }

        #endregion
    }
}
