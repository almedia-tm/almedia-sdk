using UnityEngine;

namespace AlmediaSDK.Bridge
{
    /// <summary>
    /// The bridge selected on devices below the OS support floor (see <see cref="SupportFloor"/>).
    /// The SDK is inert: nothing here touches native code
    /// </summary>
    internal class NoOpNativeBridge : INativeBridge
    {
        public void Initialize(string json)
        {
            AlmediaLog.Debug("No-op bridge: Initialize - reporting NotAvailable.");
            // Explicitly false: the DTO's fail-open defaults must not claim screens here.
            var status = JsonUtility.ToJson(new StatusChangedResponse
            {
                status = "notAvailable",
                canShowRewardHub = false,
                canShowOffer = false
            });
            NativeCallbacks.Enqueue("OnStatusChanged", status);
        }

        public void StartLinking(AlmediaPlacementType placement) { }
        public void ShowRewardHub() { }
        public void ShowOffer() { }
        public void ShowBoost(string network, double revenue, string currency, string reward) { }
        public void FetchNotifications() { }
        public void StartNotificationPolling() { }
        public void StopNotificationPolling() { }
        public void ContinueWithATT() { }
        public void SkipATT() { }
        public void TrackPromoLoad(string promoJson) { }
        public void TrackPopupShow(string popup) { }
        public void TrackPopupDismiss(string popup) { }
        public void TrackPopupCtaClick(string popup) { }
        public void TrackNotificationsShow(string notificationIdsJson) { }
        public void TrackNotificationClick(string notificationId) { }
        public void PerformNotificationAction(string notificationId) { }
        public void PerformButtonAction(string presentationId) { }
        public void PerformButtonNotificationAction(string notificationId) { }
        public void TrackButtonNotificationsShow(string notificationIdsJson) { }
        public void Track(string json) { }
        public void SetGlobalEventParam(string key, string type, string value) { }
        public void RemoveGlobalEventParam(string key) { }
        public void ClearGlobalEventParams() { }
        public void ActivateAdjustAutoCapture() { }
        public void TrackInGameRewardGrantDelivered(string grantId) { }
        public void TrackProgressDelivered(string progressId) { }
        public void TrackTaskCompletedDelivered(string completionId) { }
        public void TrackBalanceChangedDelivered(string changeId) { }
        public void NotifyPlayerQuitting() { }
        public bool ReportFailure(string kind, string tag, string message, string errorClass, string detail) => false;
        public void TrackATTPreliminaryShow() { }
    }
}
