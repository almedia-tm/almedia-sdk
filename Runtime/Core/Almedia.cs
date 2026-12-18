using System;
using System.Collections.Generic;
using System.ComponentModel;
using UnityEngine;
using AlmediaSDK.Bridge;
using AlmediaSDK.UI;

namespace AlmediaSDK
{
    public static class Almedia
    {
        public static string Version => "2.0.1";

        /// <summary>
        /// The player's current status. Reads <see cref="AlmediaStatus.NotInitialized"/> until the
        /// native bridge reports the first status. Never null. A component that loads after
        /// <see cref="OnStatusChanged"/> fired reads the latest status here.
        /// </summary>
        public static AlmediaStatus Status => _status;

        /// <summary>
        /// The latest progress snapshot, or <c>null</c> before the first one arrives and after native
        /// clears it with the message stream token. The SDK keeps it in memory only. A scene that
        /// loads after <see cref="OnProgressUpdated"/> fired can read it. It is current before that
        /// event fires.
        /// </summary>
        public static AlmediaProgress Progress => _progress;

        /// <summary>
        /// What the Link button shows right now, or <c>null</c> while there is nothing to show: before the
        /// first state arrives, when the backend has no content for the player's status, and after native
        /// resets it, for example when the account changes. The bundled Link button renders it. For your own button,
        /// render it on <see cref="OnButtonStateChanged"/> and call <see cref="PerformButtonAction"/> on tap.
        /// </summary>
        public static AlmediaButtonState ButtonState => _buttonState;

        /// <summary>
        /// Fires with the new status whenever <see cref="Status"/> changes, including a change inside a
        /// case, such as a linked player losing the reward hub. <see cref="Status"/> already holds the
        /// new value.
        /// </summary>
        public static event Action<AlmediaStatus> OnStatusChanged;
        public static event Action<string> OnLinkCompleted;
        public static event Action<List<AlmediaNotification>> OnNotificationsReceived;

        /// <summary>
        /// Fires when the backend instructs the game to grant in-game rewards. Credit
        /// the player and celebrate here. One event per grant: a grant is an atomic
        /// bundle of one or more rewards granted together (<see cref="AlmediaInGameRewardGrant.Rewards"/>),
        /// and three grants arriving at once raise three events.
        /// </summary>
        /// <remarks>
        /// Delivery is at-least-once. The server-to-server
        /// reward postback remains the authoritative record. Each grant has a unique
        /// <see cref="AlmediaInGameRewardGrant.Id"/> that a redelivery repeats, so deduplicate
        /// on it when a repeat credit matters to your economy.
        /// </remarks>
        public static event Action<AlmediaInGameRewardGrant> OnInGameRewardGrantRequested;

        /// <summary>
        /// Fires when <see cref="Progress"/> changes: a newer snapshot, or <c>null</c> when native
        /// clears the snapshot with the message stream token. The accessor already holds the new
        /// value. A handler can read the argument or the accessor. Render the progress UI here.
        /// </summary>
        public static event Action<AlmediaProgress> OnProgressUpdated;

        /// <summary>
        /// Fires when the server reports a completed task. The event is historical and best-effort.
        /// The task is not always in <see cref="Progress"/>, and the event does not update the
        /// snapshot. A replay can deliver it twice. Deduplicate on <see cref="AlmediaTaskCompletion.Id"/>.
        /// </summary>
        public static event Action<AlmediaTaskCompletion> OnTaskCompleted;

        /// <summary>
        /// Fires when the server reports a balance change. The event is historical and best-effort.
        /// The balance can differ from <see cref="Progress"/>, and the event does not update the
        /// snapshot. A replay can deliver it twice. Deduplicate on <see cref="AlmediaBalanceChange.Id"/>.
        /// </summary>
        public static event Action<AlmediaBalanceChange> OnBalanceChanged;

        /// <summary>
        /// Fires when <see cref="ButtonState"/> changes: a newer state, or <c>null</c> when there is nothing
        /// to show any more. The accessor already holds the new value. The same state never fires twice.
        /// </summary>
        public static event Action<AlmediaButtonState> OnButtonStateChanged;

        /// <summary>
        /// Fires with each batch of temporary messages for the Link button, oldest first. The bundled UI shows
        /// each one once, as a bubble next to the button or as a banner. For your own UI, show them and call
        /// <see cref="PerformAction(AlmediaButtonNotification)"/> on tap.
        /// </summary>
        public static event Action<List<AlmediaButtonNotification>> OnButtonNotificationsReceived;

        public static event Action<AlmediaError> OnErrorOccurred;

        /// <summary>
        /// Fires when an SDK screen (linking webview, reward hub, offer, boost, a notification's page) is now on top of the
        /// game - pause gameplay here. Fires when the native container commits to presenting,
        /// before the page loads. A call that opens nothing (wrong state, missing URL, a screen
        /// already open) fires neither this nor <see cref="OnScreenDismissed"/>. System-browser linking is not reported - only the
        /// link callbacks fire for it. Every emission is followed by exactly one matching
        /// <see cref="OnScreenDismissed"/>.
        /// </summary>
        public static event Action<AlmediaScreen> OnScreenPresented;

        /// <summary>
        /// Fires when the screen reported by <see cref="OnScreenPresented"/> is gone - resume
        /// gameplay here. Exactly one per <see cref="OnScreenPresented"/>. Carries how the screen
        /// was dismissed (<see cref="AlmediaInAppScreenResult.Completed"/>, Cancelled, or Failed with
        /// an <see cref="AlmediaError"/>). Native completes its sync-on-close before this fires;
        /// for webview linking it fires before the outcome link callbacks
        /// (<see cref="OnLinkCompleted"/> etc.).
        /// </summary>
        public static event Action<AlmediaScreen, AlmediaInAppScreenResult> OnScreenDismissed;

        public static event Action<AlmediaLogLevel, string> OnLog
        {
            add => AlmediaLog.OnLog += value;
            remove => AlmediaLog.OnLog -= value;
        }

        private static INativeBridge _bridge;
        private static AlmediaStatus _status = new AlmediaStatus.NotInitialized();
        private static AlmediaProgress _progress;
        private static AlmediaButtonState _buttonState;
        private static AlmediaLinkPopupController _linkRequestPopup;
        private static AlmediaLinkSource _linkRequestSource = AlmediaLinkSource.Notification;
        private static ResolvedAlmediaConfig _activeConfig;
        private static bool _raisingInitializeError;
        private static bool _pendingAutoInit;
        private static bool _adjustNativeCaptureRequested;
        private static bool _screenOpen;

        /// <summary>Replaced by tests. <see cref="ResetOnDomainReload"/> restores it.</summary>
        internal static Func<bool> IsDevelopmentBuild = () => Debug.isDebugBuild;

        internal static bool IsInitialized => _activeConfig != null;

        /// <summary>
        /// Boots the SDK with the given configuration and starts the status lifecycle.
        /// The result is delivered asynchronously through <see cref="OnStatusChanged"/> -
        /// do not call other SDK methods until the first transition out of
        /// <see cref="AlmediaStatus.NotInitialized"/> fires.
        /// </summary>
        /// <remarks>
        /// Safe to call more than once. A call with the same effective configuration is a
        /// no-op that preserves <see cref="Status"/>. A call with a different configuration
        /// resets <see cref="Status"/> to <see cref="AlmediaStatus.NotInitialized"/>, raising
        /// <see cref="OnStatusChanged"/>, and re-initializes. Missing
        /// integration key, unsupported platform, and bridge-construction failures are
        /// reported through <see cref="OnErrorOccurred"/> rather than thrown.
        /// </remarks>
        public static void Initialize(AlmediaConfig config)
        {
            if (_raisingInitializeError)
            {
                AlmediaLog.Warning("Initialize was called from an OnErrorOccurred handler that Initialize raised. Ignoring this call.");
                return;
            }

            config ??= new AlmediaConfig();

            AlmediaLog.Info($"Initializing SDK v{Version}");

            ResolvedAlmediaConfig resolved;
            try
            {
                resolved = config.Resolve();
            }
            catch (Exception e)
            {
                AlmediaLog.Error($"Configuration could not be resolved: {e.GetType().Name}: {e.Message}");
                RaiseInitializeError(new AlmediaError(
                    AlmediaErrorCode.InvalidConfiguration,
                    "Configuration could not be resolved."));
                return;
            }

            if (!resolved.IsValid)
            {
                AlmediaLog.Error("Integration key is missing. Cannot initialize.");
                RaiseInitializeError(new AlmediaError(
                    AlmediaErrorCode.InvalidConfiguration,
                    "Integration key is missing."));
                return;
            }

#if UNITY_EDITOR
            WarnAboutOversizedMeta(resolved);
            WarnAboutInvalidBackend(resolved);
#endif
            LogCustomBackendInReleaseBuild(resolved);

            // A repeat call with the same effective configuration is a no-op: leave the
            // current status untouched. The native layer dedupes a same-config init without
            // re-emitting a status, so resetting here would strand us at NotInitialized.
            if (_activeConfig != null && _activeConfig.Equals(resolved))
            {
                AlmediaLog.Info("Already initialized with the same configuration; ignoring.");
                return;
            }

            var previousStatus = _status;
            var previousButtonState = _buttonState;
            _status = new AlmediaStatus.NotInitialized();
            _progress = null;
            _buttonState = null;

            try
            {
                if (!TryCreateBridge()) return;

                if (!NativeCallbacks.CanDeliver)
                    AlmediaLog.Error(
                        "No Unity main-thread context was captured at startup; no native callback can be delivered.");

                SubscribeToBridge();

                var request = InitializeRequest.FromResolvedConfig(resolved);
                var json = JsonUtility.ToJson(request);
                _bridge.Initialize(json);
                if (_adjustNativeCaptureRequested) ActivateAdjustOnBridge();

                // Record only after a successful dispatch so a failed init (e.g. unsupported
                // platform above) leaves the cache null and a retry is not wrongly swallowed.
                _activeConfig = resolved;
            }
            finally
            {
                if (previousStatus != _status)
                    EventDispatch.Raise(nameof(OnStatusChanged), OnStatusChanged, _status);
                if (previousButtonState != null)
                    EventDispatch.Raise(nameof(OnButtonStateChanged), OnButtonStateChanged, (AlmediaButtonState)null);
            }

            try
            {
                AlmediaUIManager.Initialize();
            }
            catch (Exception e)
            {
                FailureReport.Bug("The bundled UI failed to initialize", e);
            }

            AlmediaLog.Info("SDK initialized. Waiting for native callback.");
        }

        /// <summary>
        /// The LinkButton prefab's weak initialization. A no-op once the host has initialized, and
        /// inert unless Auto-Initialize From Prefabs is on in the settings asset. Initializes after the
        /// button's first frame, so a host <see cref="Initialize"/> made by then takes precedence.
        /// </summary>
        internal static void InitializeIfNeeded()
        {
            if (IsInitialized || _pendingAutoInit) return;

            var settings = AlmediaSettings.Load();
            if (settings == null || !settings.AutoInitializeFromPrefab) return;

            try
            {
                NativeBridgeFactory.Create();
            }
            catch (PlatformNotSupportedException)
            {
                AlmediaLog.Warning($"Almedia SDK is not supported on {Application.platform}; the Link button stays hidden.");
                return;
            }
            catch (Exception e)
            {
                AlmediaLog.Error($"Unexpected failure creating native bridge: {e.GetType().Name}: {e.Message}");
                return;
            }

            _pendingAutoInit = true;
            if (NativeCallbacks.Post(DeferredAutoInit, Time.frameCount)) return;

            _pendingAutoInit = false;
            AlmediaLog.Error("No Unity main-thread context was captured at startup; the Link button cannot initialize the SDK.");
        }

        private static void DeferredAutoInit(object firstFrame)
        {
            if (!_pendingAutoInit) return;
            if (firstFrame is int frame && frame == Time.frameCount)
            {
                NativeCallbacks.Post(DeferredAutoInit, null);
                return;
            }

            _pendingAutoInit = false;
            if (IsInitialized) return;

            AlmediaLog.Info("Initializing from a LinkButton prefab (no host Initialize call).");
            Initialize(new AlmediaConfig());
        }

        private static bool TryCreateBridge()
        {
            try
            {
                _bridge = NativeBridgeFactory.Create();
                return true;
            }
            catch (PlatformNotSupportedException)
            {
                AlmediaLog.Error($"Almedia SDK is not supported on {Application.platform}. SDK will be inactive.");
                RaiseInitializeError(new AlmediaError(
                    AlmediaErrorCode.InvalidConfiguration,
                    $"Platform {Application.platform} is not supported."));
                return false;
            }
            catch (Exception e)
            {
                AlmediaLog.Error($"Unexpected failure creating native bridge: {e.GetType().Name}: {e.Message}");
                RaiseInitializeError(new AlmediaError(
                    AlmediaErrorCode.Unexpected,
                    $"Native bridge creation failed: {e.Message}"));
                return false;
            }
        }

        private static void RaiseInitializeError(AlmediaError error)
        {
            _raisingInitializeError = true;
            try
            {
                EventDispatch.Raise(nameof(OnErrorOccurred), OnErrorOccurred, error);
            }
            finally
            {
                _raisingInitializeError = false;
            }
        }

#if UNITY_EDITOR
        // Oversized meta is still forwarded: dropping it is the natives' call, and on a
        // device they warn about it themselves.
        private static void WarnAboutOversizedMeta(ResolvedAlmediaConfig config)
        {
            var oversized = config.OversizedMetaKeys();
            if (oversized.Count == 0) return;

            AlmediaLog.Warning(
                $"Dropped from the linking link - over {ResolvedAlmediaConfig.MetaMaxBytes} UTF-8 bytes: " +
                string.Join(", ", oversized));
        }

        private static void WarnAboutInvalidBackend(ResolvedAlmediaConfig config)
        {
            var backend = config.Backend;
            if (backend.IsProduction) return;

            WarnIfInvalid("BackendUrl", backend.Url, "On a device");
            if (backend.AttUrl != null) WarnIfInvalid("AttBackendUrl", backend.AttUrl, "On iOS");
        }

        private static void WarnIfInvalid(string field, string url, string where)
        {
            var reason = AlmediaBackend.InvalidityReason(url);
            if (reason == null) return;

            AlmediaLog.Warning($"{field} {reason}: \"{url}\". {where}, Initialize fails with InvalidConfiguration.");
        }
#endif

        private static void LogCustomBackendInReleaseBuild(ResolvedAlmediaConfig config)
        {
            if (config.Backend.IsProduction || IsDevelopmentBuild()) return;

            AlmediaLog.Error($"Custom backend in a release build: {config.Backend}. Remove BackendUrl from release builds.");
        }

        /// <summary>
        /// Presents the link popup to a player who can link, with <see cref="AlmediaLinkSource.ShowLink"/>
        /// as the source. The same as <c>ShowLink(AlmediaLinkSource.ShowLink)</c>.
        /// </summary>
        public static void ShowLink() => ShowLink(AlmediaLinkSource.ShowLink, null);

        /// <summary>
        /// Presents the link popup to a player who can link. The popup's button starts linking. The
        /// popup comes from the Link Popup slot in Almedia > Settings, or from the Link Popup Override
        /// slot of a settings asset from before 1.2.0 while that slot is empty. With neither assigned,
        /// or when the popup fails to open, linking starts directly and no popup event fires.
        /// The popup reports <paramref name="source"/> through the <see cref="AlmediaLinkPopupController"/>
        /// events. A null source reads as <see cref="AlmediaLinkSource.ShowLink"/>.
        /// </summary>
        /// <remarks>
        /// No-op (with a warning) until the SDK is ready. Does nothing, with a log, unless
        /// <see cref="AlmediaStatus.CanShowLink"/> is true, and while a link popup is open.
        /// </remarks>
        public static void ShowLink(AlmediaLinkSource source) => ShowLink(source ?? AlmediaLinkSource.ShowLink, null);

        private static void ShowLink(AlmediaLinkSource source, AlmediaLinkPopupController buttonPopup)
        {
            if (!GuardReady()) return;
            if (!_status.CanShowLink)
            {
                AlmediaLog.Info($"ShowLink is a no-op in status {_status}");
                return;
            }

            AlmediaLog.Info($"ShowLink requested (source: {source.Name}, kind: {source.Kind})");
            AlmediaUIManager.ShowResolvedLinkPopup(buttonPopup, source);
        }

        private static void HandleShowLinkRequested() => ShowLink(_linkRequestSource, _linkRequestPopup);

        /// <summary>
        /// Opens the account-linking flow directly, without the link popup. Use <see cref="ShowLink()"/>
        /// instead: with the Link Popup slot in Almedia > Settings empty, it starts linking directly too.
        /// </summary>
        /// <remarks>No-op (with a warning) until the SDK is ready - the first
        /// <see cref="OnStatusChanged"/> must have fired.</remarks>
        [EditorBrowsable(EditorBrowsableState.Never)]
        public static void StartLinking() => StartLinking(AlmediaPlacementType.Popup);

        /// <summary>
        /// Opens the account-linking flow directly and reports where it started from. Use
        /// <see cref="ShowLink()"/> instead: with the Link Popup slot in Almedia > Settings empty, it starts
        /// linking directly too. A null <paramref name="placement"/> reads as <see cref="AlmediaPlacementType.Popup"/>.
        /// </summary>
        /// <remarks>No-op (with a warning) until the SDK is ready - the first
        /// <see cref="OnStatusChanged"/> must have fired.</remarks>
        [EditorBrowsable(EditorBrowsableState.Never)]
        public static void StartLinking(AlmediaPlacementType placement)
        {
            if (!GuardReady()) return;
            placement = placement ?? AlmediaPlacementType.Popup;
            AlmediaLog.Info($"Starting link flow (placement: {placement})");
            _bridge.StartLinking(placement);
        }

        /// <summary>Opens the reward progression screen in a webview.</summary>
        /// <remarks>
        /// No-op (with a warning) until the SDK is ready. Opens while
        /// <see cref="AlmediaStatus.CanShowRewardHub"/> is true, whatever the status; otherwise the call is a no-op, reported through
        /// <see cref="OnLog"/>, and neither lifecycle event fires. When the screen appears,
        /// <see cref="OnScreenPresented"/> fires with <see cref="AlmediaScreen.RewardHub"/> and its
        /// dismissal is delivered via <see cref="OnScreenDismissed"/>.
        /// </remarks>
        public static void ShowRewardHub()
        {
            if (!GuardReady()) return;
            AlmediaLog.Info("Showing reward hub");
            _bridge.ShowRewardHub();
        }

        /// <summary>
        /// Presents the offer popup, whose button opens the offer screen. The popup comes from the Offer
        /// Popup slot in Almedia > Settings. With the slot empty, or when the popup fails to open, the
        /// offer screen opens directly.
        /// </summary>
        /// <remarks>
        /// No-op (with a warning) until the SDK is ready. The popup shows only while
        /// <see cref="AlmediaStatus.CanShowOffer"/> is true and no SDK screen is open, and one call while
        /// it is open does nothing.
        /// </remarks>
        public static void ShowOffer()
        {
            if (!GuardReady()) return;
            if (_status.CanShowOffer && !_screenOpen && OfferPopupPresenter.Show()) return;
            OpenOfferScreen();
        }

        /// <summary>
        /// Opens the offer screen in a webview directly, without the offer popup. Use
        /// <see cref="ShowOffer"/> instead: with the Offer Popup slot in Almedia > Settings empty, it opens
        /// the offer screen directly too.
        /// </summary>
        /// <remarks>
        /// No-op (with a warning) until the SDK is ready. Opens while
        /// <see cref="AlmediaStatus.CanShowOffer"/> is true, whatever the status. That can change between
        /// syncs, so a call that worked earlier may later be a no-op, reported through <see cref="OnLog"/>, and neither
        /// lifecycle event fires. When the screen appears, <see cref="OnScreenPresented"/> fires with
        /// <see cref="AlmediaScreen.Offer"/> and its dismissal is delivered via
        /// <see cref="OnScreenDismissed"/>.
        /// </remarks>
        [EditorBrowsable(EditorBrowsableState.Never)]
        public static void StartOffer()
        {
            if (!GuardReady()) return;
            OpenOfferScreen();
        }

        private static void OpenOfferScreen()
        {
            AlmediaLog.Info("Showing offer");
            _bridge.ShowOffer();
        }

        /// <summary>Opens the boost screen, where the player receives a boost for what they completed in your game.</summary>
        /// <remarks>
        /// Call it after the rewarded ad has closed, not from the ad's reward callback, or the screen opens behind the ad.
        /// No-op (with a warning) until the SDK is ready. Opens while
        /// <see cref="AlmediaStatus.CanShowBoost"/> is true, whatever the status; otherwise the call is a no-op, reported
        /// through <see cref="OnLog"/>, and neither lifecycle event fires. When it could open, a missing
        /// <see cref="AlmediaBoostRequest.Network"/> or <see cref="AlmediaBoostRequest.Currency"/> fires
        /// <see cref="OnErrorOccurred"/> with <see cref="AlmediaErrorCode.InvalidState"/> and opens nothing. When the screen
        /// appears, <see cref="OnScreenPresented"/> fires with <see cref="AlmediaScreen.Boost"/> and its dismissal is
        /// delivered via <see cref="OnScreenDismissed"/>.
        /// </remarks>
        public static void ShowBoost(AlmediaBoostRequest request)
        {
            if (!GuardReady()) return;
            AlmediaLog.Info($"Showing boost: {request}");
            _bridge.ShowBoost(request?.Network ?? "", request?.Revenue ?? 0, request?.Currency ?? "", request?.Reward ?? "");
        }

        /// <summary>Removed. The compile error names the replacements.</summary>
        [Obsolete("Use ShowLink() while the player can link and ShowRewardHub() while the reward hub is available.", true)]
        public static void Engage()
        {
        }

        /// <summary>
        /// Performs the action of <paramref name="notification"/>. Call it when the player taps a
        /// notification whose <see cref="AlmediaNotification.Action"/> is set.
        /// </summary>
        /// <remarks>
        /// <see cref="AlmediaNotificationAction.OpenWebview"/> opens the page in the SDK's in-app screen.
        /// <see cref="OnScreenPresented"/> fires with <see cref="AlmediaScreen.Notification"/>, then exactly one
        /// <see cref="OnScreenDismissed"/>. <see cref="AlmediaNotificationAction.OpenBrowser"/> opens the URL
        /// in the system browser or in the app that handles it, and fires neither event.
        /// <see cref="AlmediaNotificationAction.ShowRewardHub"/> and <see cref="AlmediaNotificationAction.ShowOffer"/>
        /// do what <see cref="ShowRewardHub"/> and <see cref="StartOffer"/> do, with the same guards and events.
        /// <see cref="AlmediaNotificationAction.ShowLink"/> does what <see cref="ShowLink()"/> does once native
        /// has run its guards and recorded the tap: the popup assigned in Almedia > Settings, or linking
        /// when none is assigned. The SDK records the tap.
        /// No-op (with a log) for a null notification, a notification without an action, and until the SDK
        /// is ready. Native also does nothing, with a log through <see cref="OnLog"/>, when the player's status
        /// does not allow the action, notifications are disabled or another SDK screen is open. Only
        /// notifications the SDK delivered through <see cref="OnNotificationsReceived"/> have an action.
        /// </remarks>
        public static void PerformAction(AlmediaNotification notification)
        {
            if (notification == null)
            {
                AlmediaLog.Warning("PerformAction was called with a null notification. Ignoring this call.");
                return;
            }
            if (notification.Action == null)
            {
                AlmediaLog.Info($"PerformAction is a no-op for notification '{notification.Id}': it has no action.");
                return;
            }

            PerformActionCore(notification);
        }

        // Every action goes to native, which owns the guards and the click. The link popup comes
        // back through OnShowLinkRequested, since native has no popup of its own.
        internal static bool PerformActionCore(AlmediaNotification notification)
        {
            if (!GuardReady()) return false;
            AlmediaLog.Info($"Performing the action of notification '{notification.Id}'");
            ExpectLinkRequest(null, AlmediaLinkSource.Notification);
            _bridge.PerformNotificationAction(notification.Id);
            return true;
        }

        /// <summary>
        /// Performs the action of <see cref="ButtonState"/>. Call it when the player taps your own Link button.
        /// The bundled button calls it for you.
        /// </summary>
        /// <remarks>
        /// Each action does what it does on a notification, with the same guards and events: see
        /// <see cref="PerformAction(AlmediaNotification)"/>. A state without an action opens the link popup while
        /// <see cref="AlmediaStatus.CanShowLink"/> is true, else the reward hub while
        /// <see cref="AlmediaStatus.CanShowRewardHub"/> is true. The SDK records the tap. No-op (with a log) while
        /// <see cref="ButtonState"/> is <c>null</c> and until the SDK is ready. Native also does nothing, with a log
        /// through <see cref="OnLog"/>, when the player's status does not allow the action or another SDK screen is
        /// open.
        /// </remarks>
        public static void PerformButtonAction() => PerformButtonActionCore(null, AlmediaLinkSource.DefaultLinkButtonName);

        internal static bool PerformButtonActionCore(AlmediaLinkPopupController buttonPopup, string sourceName)
        {
            if (!GuardReady()) return false;
            var state = _buttonState;
            if (state == null)
            {
                AlmediaLog.Info("PerformButtonAction is a no-op: the Link button has no state.");
                return false;
            }

            AlmediaLog.Info($"Performing the action of button state '{state.PresentationId}'");
            ExpectLinkRequest(buttonPopup, AlmediaLinkSource.ForLinkButton(sourceName));
            _bridge.PerformButtonAction(state.PresentationId);
            return true;
        }

        /// <summary>
        /// Performs the action of <paramref name="notification"/>, a temporary message for the Link button. Call
        /// it when the player taps the message in your own UI. The bundled bubble and banner call it for you.
        /// </summary>
        /// <remarks>
        /// Routes as <see cref="PerformButtonAction"/> does, and a message without an action opens what a tap on
        /// the button opens without one. No-op (with a log) for a null message and until the SDK is ready.
        /// </remarks>
        public static void PerformAction(AlmediaButtonNotification notification)
        {
            if (notification == null)
            {
                AlmediaLog.Warning("PerformAction was called with a null button notification. Ignoring this call.");
                return;
            }
            PerformButtonNotificationActionCore(notification, null);
        }

        internal static bool PerformButtonNotificationActionCore(AlmediaButtonNotification notification, AlmediaLinkPopupController buttonPopup)
        {
            if (!GuardReady()) return false;
            AlmediaLog.Info($"Performing the action of button notification '{notification.Id}'");
            ExpectLinkRequest(buttonPopup, AlmediaLinkSource.ForButtonMessage(notification));
            _bridge.PerformButtonNotificationAction(notification.Id);
            return true;
        }

        // The popup and source the next OnShowLinkRequested opens with: those of the last tap sent to native.
        private static void ExpectLinkRequest(AlmediaLinkPopupController popup, AlmediaLinkSource source)
        {
            _linkRequestPopup = popup;
            _linkRequestSource = source;
        }

        /// <summary>Issues a one-shot notification fetch.</summary>
        /// <remarks>No-op (with a warning) until the SDK is ready - the first
        /// <see cref="OnStatusChanged"/> must have fired.</remarks>
        public static void FetchNotifications()
        {
            if (!GuardReady()) return;
            _bridge.FetchNotifications();
        }

        /// <summary>
        /// Resumes automatic polling after <see cref="StopNotificationPolling"/>. Polling is on by
        /// default, and the choice is stored across launches.
        /// </summary>
        /// <remarks>
        /// Polling runs only while the backend asks for it and has not disabled messages, and only
        /// in the foreground; this call cannot override the backend or an
        /// <see cref="AlmediaFeature.Messages"/> in your config. No-op (with a warning) until the
        /// SDK is ready - the first <see cref="OnStatusChanged"/> must have fired.
        /// </remarks>
        public static void StartNotificationPolling()
        {
            if (!GuardReady()) return;
            _bridge.StartNotificationPolling();
        }

        /// <summary>
        /// Stops automatic polling for this player. The choice is stored, so it holds across launches
        /// and SDK updates until <see cref="StartNotificationPolling"/>. <see cref="FetchNotifications"/> still works.
        /// </summary>
        public static void StopNotificationPolling()
        {
            if (!GuardInitialized()) return;
            _bridge.StopNotificationPolling();
        }

        internal static void TrackPromoLoad(TrackPromoRequest promo)
        {
            if (!GuardInitialized()) return;
            _bridge.TrackPromoLoad(JsonUtility.ToJson(promo));
        }

        internal static void TrackButtonNotificationShown(string notificationId)
        {
            if (string.IsNullOrEmpty(notificationId) || !GuardInitialized()) return;
            _bridge.TrackButtonNotificationsShow(JsonUtility.ToJson(new TrackNotificationsShowRequest { notificationIds = new[] { notificationId } }));
        }

        internal static void TrackPopupShow(string popup)
        {
            if (!GuardInitialized()) return;
            _bridge.TrackPopupShow(popup);
        }

        internal static void TrackPopupDismiss(string popup)
        {
            if (!GuardInitialized()) return;
            _bridge.TrackPopupDismiss(popup);
        }

        internal static void TrackPopupCtaClick(string popup)
        {
            if (!GuardInitialized()) return;
            _bridge.TrackPopupCtaClick(popup);
        }

        internal static void TrackNotificationsShow(string notificationIdsJson)
        {
            if (!GuardInitialized()) return;
            _bridge.TrackNotificationsShow(notificationIdsJson);
        }

        internal static void TrackNotificationClick(string notificationId)
        {
            if (!GuardInitialized()) return;
            _bridge.TrackNotificationClick(notificationId);
        }

        /// <summary>
        /// Reports a player event, the one way to send one: build it with an <see cref="AlmediaEvent"/>
        /// factory. Never throws. An invalid event is logged and dropped. Never put personal data in events.
        /// </summary>
        public static void Track(AlmediaEvent e) => RecordEvent(e, "api", null);

        /// <summary>
        /// Adds a parameter to every later event, kept across launches. At most 10; a parameter set on the
        /// event itself wins.
        /// </summary>
        public static void SetGlobalEventParam(string key, string value) => SetGlobalEventParam(AlmediaEvent.Text(key, value));

        public static void SetGlobalEventParam(string key, long value) => SetGlobalEventParam(AlmediaEvent.Integer(key, value));

        public static void SetGlobalEventParam(string key, double value) => SetGlobalEventParam(AlmediaEvent.Number(key, value));

        public static void SetGlobalEventParam(string key, bool value) => SetGlobalEventParam(AlmediaEvent.Flag(key, value));

        public static void RemoveGlobalEventParam(string key)
        {
            if (!GuardInitialized() || key == null) return;
            CallGlobalParams(() => _bridge.RemoveGlobalEventParam(key));
        }

        /// <summary>
        /// Automatic capture of the host's AppsFlyer in-app events as Almedia events.
        /// Off unless activated: the SDK never reads another vendor's events without this
        /// deliberate call, and the server-side progress-events flag additionally gates whether
        /// anything is sent.
        /// </summary>
        public static class AppsFlyerAutoCapture
        {
            /// <summary>
            /// Activates AppsFlyer auto-capture. Call once, any time - typically next to your
            /// <c>AppsFlyer.initSDK</c> call; if AppsFlyer is not initialized yet, the SDK
            /// watches for it briefly and attaches when it appears. Safe to call
            /// unconditionally: without the AppsFlyer plugin and the
            /// <c>Almedia.AppsFlyer</c> assembly compiled in, this is a logged no-op and
            /// nothing throws.
            /// </summary>
            public static void Activate()
            {
                MmpAutoCapture.ActivateAppsFlyer();
            }
        }

        /// <summary>
        /// Automatic capture of the host's Adjust events as Almedia events. Off unless
        /// activated: the SDK never reads another vendor's events without this deliberate call,
        /// and the server-side progress-events flag additionally gates whether anything is sent.
        /// Nothing throws.
        /// </summary>
        public static class AdjustAutoCapture
        {
            /// <summary>
            /// Records every <c>Adjust.TrackEvent</c> call with its token, revenue, currency and
            /// parameters, captured inside the native Adjust SDK. Call once, any time, before or
            /// after <see cref="Initialize"/> and <c>Adjust.InitSdk</c>. Needs no define or extra
            /// assembly. Device builds only: the Editor captures nothing.
            /// </summary>
            public static void Activate()
            {
                MmpAutoCapture.ActivateAdjustNative();
            }
        }

        // Kept until Initialize when it comes first: native capture needs the bridge.
        internal static void ActivateNativeAdjustCapture()
        {
            _adjustNativeCaptureRequested = true;
            if (_bridge == null)
            {
                AlmediaLog.Info("Adjust auto-capture: native capture starts with Initialize.");
                return;
            }
            ActivateAdjustOnBridge();
        }

        private static void ActivateAdjustOnBridge()
        {
            try
            {
                _bridge.ActivateAdjustAutoCapture();
            }
            catch (Exception failure)
            {
                FailureReport.Bug("Adjust auto-capture: the native SDK did not take the activation", failure);
            }
        }

        public static void ClearGlobalEventParams()
        {
            if (!GuardInitialized()) return;
            CallGlobalParams(() => _bridge.ClearGlobalEventParams());
        }

        internal static void RecordEvent(AlmediaEvent e, string source, string mmpPluginVersion)
        {
            if (e == null)
            {
                AlmediaLog.Warning("Track ignored - the event is null.");
                return;
            }
            if (!GuardInitialized()) return;
            try
            {
                _bridge.Track(JsonUtility.ToJson(e.ToRequest(source, mmpPluginVersion)));
            }
            catch (Exception failure)
            {
                FailureReport.Bug("Dropping an event the native SDK did not take", failure);
            }
        }

        private static void SetGlobalEventParam(EventValue value)
        {
            if (!GuardInitialized() || value == null) return;
            CallGlobalParams(() => _bridge.SetGlobalEventParam(value.key, value.type, value.value));
        }

        private static void CallGlobalParams(Action call)
        {
            try
            {
                call();
            }
            catch (Exception failure)
            {
                FailureReport.Bug("Dropping a global param call the native SDK did not take", failure);
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        internal static void ResetOnDomainReload()
        {
            OnStatusChanged = null;
            OnLinkCompleted = null;
            OnNotificationsReceived = null;
            OnInGameRewardGrantRequested = null;
            OnProgressUpdated = null;
            OnTaskCompleted = null;
            OnBalanceChanged = null;
            OnButtonStateChanged = null;
            OnButtonNotificationsReceived = null;
            OnErrorOccurred = null;
            OnScreenPresented = null;
            OnScreenDismissed = null;
            AlmediaLog.ClearSubscribers();
            _adjustNativeCaptureRequested = false;
            try
            {
                AlmediaUIManager.Cleanup();
            }
            catch (Exception e)
            {
                FailureReport.Bug("The bundled UI failed to clean up", e);
            }
            _bridge = null;
            _status = new AlmediaStatus.NotInitialized();
            _progress = null;
            _buttonState = null;
            _linkRequestPopup = null;
            _linkRequestSource = AlmediaLinkSource.Notification;
            _activeConfig = null;
            _pendingAutoInit = false;
            _screenOpen = false;
            IsDevelopmentBuild = () => Debug.isDebugBuild;
        }

        private static void HandleStatusChanged(StatusChangedResponse response)
        {
            var status = AlmediaStatus.FromWire(response, out bool recognized);
            if (!recognized)
                AlmediaLog.Warning($"Unrecognized status '{response.status}' from native; treating as NotInitialized.");

            bool changed = !status.IsEquivalentTo(_status);
            _status = status;
            if (!changed) return;

            AlmediaLog.Info($"Status changed: {status}");
            EventDispatch.Raise(nameof(OnStatusChanged), OnStatusChanged, status);
        }

        private static void HandleLinkCompleted(LinkCompletedResponse response)
        {
            AlmediaLog.Info($"Link completed at {response.linkedAt}");
            EventDispatch.Raise(nameof(OnLinkCompleted), OnLinkCompleted, response.linkedAt);
        }

        private static void HandleNotificationsReceived(NotificationsReceivedResponse response)
        {
            if (response.notifications == null || response.notifications.Length == 0) return;
            AlmediaLog.Debug($"Received {response.notifications.Length} notification(s)");

            var list = new List<AlmediaNotification>(response.notifications.Length);

            foreach (var item in response.notifications)
            {
                try
                {
                    list.Add(AlmediaNotification.FromNotificationItem(item));
                }
                catch (Exception e)
                {
                    FailureReport.Bug($"Dropping notification '{item.id}'", e);
                }
            }
            if (list.Count == 0) return;

            EventDispatch.Raise(nameof(OnNotificationsReceived), OnNotificationsReceived, list);
        }

        private static void HandleInGameRewardGrantRequested(InGameRewardGrantResponse response)
        {
            if (string.IsNullOrEmpty(response.id))
            {
                AlmediaLog.Warning("Dropping in-game reward grant with no id.");
                return;
            }
            if (response.rewards == null || response.rewards.Length == 0)
            {
                AlmediaLog.Warning($"Dropping in-game reward grant '{response.id}' with no rewards.");
                return;
            }
            AlmediaLog.Info($"In-game reward grant received: {response.id} ({response.rewards.Length} reward(s))");
            var handlers = OnInGameRewardGrantRequested;
            EventDispatch.Raise(nameof(OnInGameRewardGrantRequested), handlers,
                AlmediaInGameRewardGrant.FromResponse(response));
            if (handlers != null) _bridge.TrackInGameRewardGrantDelivered(response.id);
        }

        // Native owns the snapshot and pushes every transition, including the clear, so every
        // arrival replaces it here. An unreadable payload is a wire fault the host cannot act on:
        // reported as a bug, never surfaced through OnErrorOccurred, never thrown back into
        // the callback dispatch, and the previous snapshot stands.
        private static void HandleProgressUpdated(ProgressUpdatedResponse response)
        {
            if (!response.hasProgress)
            {
                _progress = null;
                AlmediaLog.Debug("Progress cleared");
                EventDispatch.Raise(nameof(OnProgressUpdated), OnProgressUpdated, (AlmediaProgress)null);
                return;
            }

            var snapshot = response.progress;
            if (string.IsNullOrEmpty(snapshot.id))
            {
                AlmediaLog.Warning("Dropping progress snapshot with no id.");
                return;
            }

            AlmediaProgress progress;
            try
            {
                progress = AlmediaProgress.FromResponse(snapshot);
            }
            catch (Exception e)
            {
                FailureReport.Bug($"Dropping progress snapshot '{snapshot.id}'", e);
                return;
            }

            _progress = progress;
            AlmediaLog.Debug($"Progress updated: {progress.Id}");
            var handlers = OnProgressUpdated;
            EventDispatch.Raise(nameof(OnProgressUpdated), handlers, progress);
            if (handlers != null) _bridge.TrackProgressDelivered(progress.Id);
        }

        private static void HandleTaskCompleted(TaskCompletedResponse response)
        {
            if (string.IsNullOrEmpty(response.id))
            {
                AlmediaLog.Warning("Dropping task completion with no id.");
                return;
            }

            AlmediaTaskCompletion completion;
            try
            {
                completion = AlmediaTaskCompletion.FromResponse(response);
            }
            catch (Exception e)
            {
                FailureReport.Bug($"Dropping task completion '{response.id}'", e);
                return;
            }

            AlmediaLog.Info($"Task completed: {completion.Id} ({completion.Task.Task.Id})");
            var handlers = OnTaskCompleted;
            EventDispatch.Raise(nameof(OnTaskCompleted), handlers, completion);
            if (handlers != null) _bridge.TrackTaskCompletedDelivered(completion.Id);
        }

        private static void HandleBalanceChanged(BalanceChangedResponse response)
        {
            if (string.IsNullOrEmpty(response.id))
            {
                AlmediaLog.Warning("Dropping balance change with no id.");
                return;
            }

            AlmediaBalanceChange change;
            try
            {
                change = AlmediaBalanceChange.FromResponse(response);
            }
            catch (Exception e)
            {
                FailureReport.Bug($"Dropping balance change '{response.id}'", e);
                return;
            }

            AlmediaLog.Info($"Balance changed: {change.Id} ({change.Change.Coins} coins)");
            var handlers = OnBalanceChanged;
            EventDispatch.Raise(nameof(OnBalanceChanged), handlers, change);
            if (handlers != null) _bridge.TrackBalanceChangedDelivered(change.Id);
        }

        // Native owns the resolved state and pushes every change, including the clear. An unreadable payload
        // is a wire fault: reported as a bug, and the previous state stands.
        private static void HandleButtonStateChanged(ButtonStateChangedResponse response)
        {
            AlmediaButtonState state = null;
            if (response.hasState)
            {
                var item = response.state;
                if (string.IsNullOrEmpty(item.presentationId))
                {
                    AlmediaLog.Warning("Dropping button state with no presentation id.");
                    return;
                }
                try
                {
                    state = AlmediaButtonState.FromItem(item);
                }
                catch (Exception e)
                {
                    FailureReport.Bug($"Dropping button state '{item.presentationId}'", e);
                    return;
                }
            }

            if (state == _buttonState) return;
            _buttonState = state;
            AlmediaLog.Debug($"Button state: {(state == null ? "none" : state.ToString())}");
            EventDispatch.Raise(nameof(OnButtonStateChanged), OnButtonStateChanged, state);
        }

        private static void HandleButtonNotifications(ButtonNotificationsResponse response)
        {
            if (response.notifications == null || response.notifications.Length == 0) return;
            AlmediaLog.Debug($"Received {response.notifications.Length} button notification(s)");

            var list = new List<AlmediaButtonNotification>(response.notifications.Length);
            foreach (var item in response.notifications)
            {
                if (string.IsNullOrEmpty(item.id))
                {
                    AlmediaLog.Warning("Dropping button notification with no id.");
                    continue;
                }
                try
                {
                    list.Add(AlmediaButtonNotification.FromItem(item));
                }
                catch (Exception e)
                {
                    FailureReport.Bug($"Dropping button notification '{item.id}'", e);
                }
            }
            if (list.Count == 0) return;

            EventDispatch.Raise(nameof(OnButtonNotificationsReceived), OnButtonNotificationsReceived, list);
        }

        private static void HandleErrorOccurred(ErrorCallbackResponse response)
        {
            AlmediaLog.Error($"Error from native: {response.code} - {response.message}");
            EventDispatch.Raise(nameof(OnErrorOccurred), OnErrorOccurred, AlmediaError.FromCallback(response));
        }

        private static void HandleScreenPresented(AlmediaScreen screen)
        {
            _screenOpen = true;
            AlmediaLog.Info($"Screen presented: {screen}");
            EventDispatch.Raise(nameof(OnScreenPresented), OnScreenPresented, screen);
        }

        private static void HandleScreenDismissed(AlmediaScreen screen, ScreenDismissedResponse response)
        {
            var result = AlmediaInAppScreenResult.FromResponse(response);
            _screenOpen = false;
            AlmediaLog.Info($"Screen dismissed: {screen} ({result})");
            EventDispatch.Raise(nameof(OnScreenDismissed), OnScreenDismissed, screen, result);
        }

        private static bool GuardInitialized()
        {
            if (_bridge == null)
            {
                AlmediaLog.Warning("SDK not initialized. Call Initialize() first.");
                return false;
            }
            return true;
        }

        // Initialize is fire-and-forget: the bridge exists immediately, but the SDK is only
        // usable once the first status callback arrives. Operations whose effect depends on a
        // resolved status guard on this; native still enforces the status-specific rules.
        private static bool GuardReady()
        {
            if (!GuardInitialized()) return false;
            if (_status is AlmediaStatus.NotInitialized)
            {
                AlmediaLog.Warning("SDK not ready yet. Wait for the first OnStatusChanged before calling SDK methods.");
                return false;
            }
            return true;
        }

        private static void SubscribeToBridge()
        {
            UnsubscribeFromBridge();
            AlmediaLinkBridge.StatusChanged += HandleStatusChanged;
            AlmediaLinkBridge.LinkCompleted += HandleLinkCompleted;
            AlmediaLinkBridge.NotificationsReceived += HandleNotificationsReceived;
            AlmediaLinkBridge.InGameRewardGrantRequested += HandleInGameRewardGrantRequested;
            AlmediaLinkBridge.ProgressUpdated += HandleProgressUpdated;
            AlmediaLinkBridge.TaskCompleted += HandleTaskCompleted;
            AlmediaLinkBridge.BalanceChanged += HandleBalanceChanged;
            AlmediaLinkBridge.ButtonStateChanged += HandleButtonStateChanged;
            AlmediaLinkBridge.ButtonNotificationsReceived += HandleButtonNotifications;
            AlmediaLinkBridge.ErrorOccurred += HandleErrorOccurred;
            AlmediaLinkBridge.ScreenPresented += HandleScreenPresented;
            AlmediaLinkBridge.ScreenDismissed += HandleScreenDismissed;
            AlmediaLinkBridge.ShowLinkRequested += HandleShowLinkRequested;
        }

        private static void UnsubscribeFromBridge()
        {
            AlmediaLinkBridge.StatusChanged -= HandleStatusChanged;
            AlmediaLinkBridge.LinkCompleted -= HandleLinkCompleted;
            AlmediaLinkBridge.NotificationsReceived -= HandleNotificationsReceived;
            AlmediaLinkBridge.InGameRewardGrantRequested -= HandleInGameRewardGrantRequested;
            AlmediaLinkBridge.ProgressUpdated -= HandleProgressUpdated;
            AlmediaLinkBridge.TaskCompleted -= HandleTaskCompleted;
            AlmediaLinkBridge.BalanceChanged -= HandleBalanceChanged;
            AlmediaLinkBridge.ButtonStateChanged -= HandleButtonStateChanged;
            AlmediaLinkBridge.ButtonNotificationsReceived -= HandleButtonNotifications;
            AlmediaLinkBridge.ErrorOccurred -= HandleErrorOccurred;
            AlmediaLinkBridge.ScreenPresented -= HandleScreenPresented;
            AlmediaLinkBridge.ScreenDismissed -= HandleScreenDismissed;
            AlmediaLinkBridge.ShowLinkRequested -= HandleShowLinkRequested;
        }
    }
}
