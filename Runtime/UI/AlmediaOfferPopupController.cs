using System;
using UnityEngine;

namespace AlmediaSDK
{
    /// <summary>
    /// The component that shows the offer popup. <see cref="Almedia.ShowOffer"/> instantiates the prefab
    /// assigned in Almedia > Settings once, as a root object kept across scenes, and opens it on every
    /// call. Derive from it for your own popup: implement <see cref="ShowPopup"/> and <see cref="HidePopup"/>
    /// with your visuals, and wire your buttons to <see cref="StartOffer"/> and <see cref="Dismiss"/>.
    /// </summary>
    public abstract class AlmediaOfferPopupController : MonoBehaviour
    {
        private bool _isOpen;

        /// <summary>Shows the visuals. Called when the popup opens.</summary>
        protected abstract void ShowPopup();

        /// <summary>
        /// Hides the visuals. Called when the popup closes: on <see cref="Dismiss"/>, when an SDK screen
        /// opens, and when the offer screen is no longer available.
        /// </summary>
        protected abstract void HidePopup();

        /// <summary>
        /// Call when the player taps the popup's button. Records the tap and opens the offer screen. The
        /// popup closes when the screen opens. Does nothing while the popup is not open.
        /// </summary>
        protected void StartOffer()
        {
            if (!_isOpen) return;
            Almedia.TrackPopupCtaClick(PopupName.Offer);
            Almedia.StartOffer();
        }

        /// <summary>
        /// Call when the player closes the popup. Records the dismiss and hides the popup. Does nothing
        /// while the popup is not open.
        /// </summary>
        protected void Dismiss()
        {
            if (!_isOpen) return;
            Almedia.TrackPopupDismiss(PopupName.Offer);
            Close();
        }

        internal bool IsOpen => _isOpen && gameObject.activeInHierarchy;

        internal void Present()
        {
            _isOpen = true;
            ShowPopup();
            Almedia.TrackPopupShow(PopupName.Offer);
        }

        internal void Close()
        {
            if (!_isOpen) return;
            _isOpen = false;
            try
            {
                HidePopup();
            }
            catch (Exception e)
            {
                AlmediaLog.Error($"{GetType().Name}.HidePopup failed: {e.GetType().Name}: {e.Message}");
            }
        }

        internal void HandleStatusChanged(AlmediaStatus status)
        {
            if (status is AlmediaStatus.NotInitialized || status.CanShowOffer) return;
            Close();
        }
    }
}
