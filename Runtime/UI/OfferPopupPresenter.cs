using System;
using UnityEngine;
using Object = UnityEngine.Object;

namespace AlmediaSDK.UI
{
    /// <summary>
    /// Presents the popup of the Offer Popup slot: one instance, kept across scenes and reused.
    /// </summary>
    internal static class OfferPopupPresenter
    {
        private static AlmediaOfferPopupController _popup;
        private static AlmediaOfferPopupController _prefab;
        private static bool _subscribed;
        private static bool _popupWithoutCanvasWarned;
        private static bool _missingPopupWarned;

        /// <summary>
        /// True when the popup is open after the call. False when the slot is empty or the popup failed
        /// to open.
        /// </summary>
        internal static bool Show()
        {
            var settings = AlmediaSettings.Load();
            var prefab = settings != null ? settings.OfferPopupPrefab : null;
            if (prefab == null)
            {
                WarnMissingPopupOnce();
                return false;
            }

            var live = Live();
            if (live != null && live.IsOpen)
            {
                AlmediaLog.Debug("The offer popup is already open.");
                return true;
            }

            if (live != null && _prefab != prefab)
            {
                Object.Destroy(live.gameObject);
                _popup = null;
            }
            if (_popup == null)
            {
                WarnIfNoCanvas(prefab);
                _popup = Object.Instantiate(prefab);
                Object.DontDestroyOnLoad(_popup.gameObject);
                _prefab = prefab;
            }

            Subscribe();
            try
            {
                AlmediaLog.Info("Showing the offer popup");
                _popup.Present();
                AlmediaUIManager.CloseLinkPopup();
                return true;
            }
            catch (Exception e)
            {
                var failed = _popup;
                _popup = null;
                _prefab = null;
                if (failed != null)
                {
                    failed.gameObject.SetActive(false);
                    Object.Destroy(failed.gameObject);
                }
                AlmediaLog.Error($"Offer popup '{prefab.name}' failed to open: {e.GetType().Name}: {e.Message}");
                AlmediaLog.Warning("ShowOffer: the offer popup did not open; the offer screen opens directly.");
                return false;
            }
        }

        internal static void Close() => Live()?.Close();

        internal static void Cleanup()
        {
            Almedia.OnStatusChanged -= HandleStatusChanged;
            Almedia.OnScreenPresented -= HandleScreenPresented;
            _subscribed = false;
            _popupWithoutCanvasWarned = false;
            _missingPopupWarned = false;

            if (_popup != null)
                Object.Destroy(_popup.gameObject);
            _popup = null;
            _prefab = null;
        }

        private static void WarnMissingPopupOnce()
        {
            if (_missingPopupWarned) return;
            _missingPopupWarned = true;
            AlmediaLog.Warning(
                "ShowOffer: no Offer Popup assigned in Almedia > Settings; the offer screen opens directly. " +
                "Assign the Offer Popup there to show the popup first.");
        }

        private static void Subscribe()
        {
            if (_subscribed) return;
            Almedia.OnStatusChanged += HandleStatusChanged;
            Almedia.OnScreenPresented += HandleScreenPresented;
            _subscribed = true;
        }

        private static void HandleStatusChanged(AlmediaStatus status) => Live()?.HandleStatusChanged(status);

        private static void HandleScreenPresented(AlmediaScreen screen) => Live()?.Close();

        // Null once the host has destroyed the instance.
        private static AlmediaOfferPopupController Live()
        {
            if (_popup == null)
            {
                _popup = null;
                _prefab = null;
            }
            return _popup;
        }

        private static void WarnIfNoCanvas(AlmediaOfferPopupController prefab)
        {
            if (_popupWithoutCanvasWarned || prefab.GetComponent<Canvas>() != null) return;
            _popupWithoutCanvasWarned = true;
            AlmediaLog.Warning($"Offer popup '{prefab.name}' has no Canvas on its root object, so it cannot render. Put a Canvas on the prefab's root.");
        }
    }
}
