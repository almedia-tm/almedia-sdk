#if UNITY_IOS
using System.Runtime.InteropServices;

namespace AlmediaSDK.Bridge
{
    internal class iOSNativeBridge : INativeBridge
    {
        private delegate void UnityCallback(string method, string json);

        // Native keeps calling this delegate for the life of the process.
        private static readonly UnityCallback Callback = OnNativeCallback;

        public iOSNativeBridge()
        {
            Almedia_SetUnityCallback(Callback);
        }

        // Nothing may throw out of this method: it returns into native code.
        [AOT.MonoPInvokeCallback(typeof(UnityCallback))]
        private static void OnNativeCallback(string method, string json)
        {
            try
            {
                NativeCallbacks.Enqueue(method, json);
            }
            catch
            {
                // ignored
            }
        }

        [DllImport("__Internal")]
        private static extern void Almedia_SetUnityCallback(UnityCallback callback);

        [DllImport("__Internal")]
        private static extern void Almedia_Initialize(string json);

        [DllImport("__Internal")]
        private static extern void Almedia_StartLinking(string placementType);

        [DllImport("__Internal")]
        private static extern void Almedia_ShowRewardHub();

        [DllImport("__Internal")]
        private static extern void Almedia_ShowOffer();

        [DllImport("__Internal")]
        private static extern void Almedia_ShowBoost(string network, double revenue, string currency, string reward);

        [DllImport("__Internal")]
        private static extern void Almedia_FetchNotifications();

        [DllImport("__Internal")]
        private static extern void Almedia_StartNotificationPolling();

        [DllImport("__Internal")]
        private static extern void Almedia_StopNotificationPolling();

        [DllImport("__Internal")]
        private static extern void Almedia_TrackPromoLoad(string json);

        [DllImport("__Internal")]
        private static extern void Almedia_TrackPopupShow();

        [DllImport("__Internal")]
        private static extern void Almedia_TrackPopupDismiss();

        [DllImport("__Internal")]
        private static extern void Almedia_TrackPopupCtaClick();

        [DllImport("__Internal")]
        private static extern void Almedia_TrackOfferPopupShow();

        [DllImport("__Internal")]
        private static extern void Almedia_TrackOfferPopupDismiss();

        [DllImport("__Internal")]
        private static extern void Almedia_TrackOfferPopupCtaClick();

        [DllImport("__Internal")]
        private static extern void Almedia_TrackNotificationsShow(string json);

        [DllImport("__Internal")]
        private static extern void Almedia_TrackNotificationClick(string notificationId);

        [DllImport("__Internal")]
        private static extern void Almedia_PerformNotificationAction(string notificationId);

        [DllImport("__Internal")]
        private static extern void Almedia_PerformButtonAction(string presentationId);

        [DllImport("__Internal")]
        private static extern void Almedia_PerformButtonNotificationAction(string notificationId);

        [DllImport("__Internal")]
        private static extern void Almedia_TrackButtonNotificationsShow(string json);

        [DllImport("__Internal")]
        private static extern void Almedia_TrackInGameRewardGrantDelivered(string grantId);

        [DllImport("__Internal")]
        private static extern void Almedia_TrackProgressDelivered(string progressId);

        [DllImport("__Internal")]
        private static extern void Almedia_TrackTaskCompletedDelivered(string completionId);

        [DllImport("__Internal")]
        private static extern void Almedia_TrackBalanceChangedDelivered(string changeId);

        [DllImport("__Internal")]
        private static extern void Almedia_NotifyPlayerQuitting();

        [DllImport("__Internal")]
        private static extern void Almedia_Track(string json);

        [DllImport("__Internal")]
        private static extern void Almedia_SetGlobalEventParam(string key, string type, string value);

        [DllImport("__Internal")]
        private static extern void Almedia_RemoveGlobalEventParam(string key);

        [DllImport("__Internal")]
        private static extern void Almedia_ClearGlobalEventParams();

        [DllImport("__Internal")]
        private static extern void Almedia_ActivateAdjustAutoCapture();

        [DllImport("__Internal")]
        private static extern void Almedia_ReportFailure(string kind, string tag, string message, string errorClass, string detail);

        public void Initialize(string json) => Almedia_Initialize(json);
        public void StartLinking(AlmediaPlacementType placement) => Almedia_StartLinking(placement.WireName);
        public void ShowRewardHub() => Almedia_ShowRewardHub();
        public void ShowOffer() => Almedia_ShowOffer();
        public void ShowBoost(string network, double revenue, string currency, string reward) => Almedia_ShowBoost(network, revenue, currency, reward);
        public void FetchNotifications() => Almedia_FetchNotifications();
        public void StartNotificationPolling() => Almedia_StartNotificationPolling();
        public void StopNotificationPolling() => Almedia_StopNotificationPolling();
        public void TrackPromoLoad(string promoJson) => Almedia_TrackPromoLoad(promoJson);
        public void TrackPopupShow(string popup) { if (popup == PopupName.Offer) Almedia_TrackOfferPopupShow(); else Almedia_TrackPopupShow(); }
        public void TrackPopupDismiss(string popup) { if (popup == PopupName.Offer) Almedia_TrackOfferPopupDismiss(); else Almedia_TrackPopupDismiss(); }
        public void TrackPopupCtaClick(string popup) { if (popup == PopupName.Offer) Almedia_TrackOfferPopupCtaClick(); else Almedia_TrackPopupCtaClick(); }
        public void TrackNotificationsShow(string notificationIdsJson) => Almedia_TrackNotificationsShow(notificationIdsJson);
        public void TrackNotificationClick(string notificationId) => Almedia_TrackNotificationClick(notificationId);
        public void PerformNotificationAction(string notificationId) => Almedia_PerformNotificationAction(notificationId);
        public void PerformButtonAction(string presentationId) => Almedia_PerformButtonAction(presentationId);
        public void PerformButtonNotificationAction(string notificationId) => Almedia_PerformButtonNotificationAction(notificationId);
        public void TrackButtonNotificationsShow(string notificationIdsJson) => Almedia_TrackButtonNotificationsShow(notificationIdsJson);
        public void TrackInGameRewardGrantDelivered(string grantId) => Almedia_TrackInGameRewardGrantDelivered(grantId);
        public void TrackProgressDelivered(string progressId) => Almedia_TrackProgressDelivered(progressId);
        public void TrackTaskCompletedDelivered(string completionId) => Almedia_TrackTaskCompletedDelivered(completionId);
        public void TrackBalanceChangedDelivered(string changeId) => Almedia_TrackBalanceChangedDelivered(changeId);
        public void NotifyPlayerQuitting() => Almedia_NotifyPlayerQuitting();
        public void Track(string json) => Almedia_Track(json);
        public void SetGlobalEventParam(string key, string type, string value) => Almedia_SetGlobalEventParam(key, type, value);
        public void RemoveGlobalEventParam(string key) => Almedia_RemoveGlobalEventParam(key);
        public void ClearGlobalEventParams() => Almedia_ClearGlobalEventParams();
        public void ActivateAdjustAutoCapture() => Almedia_ActivateAdjustAutoCapture();

        public bool ReportFailure(string kind, string tag, string message, string errorClass, string detail)
        {
            Almedia_ReportFailure(kind, tag, message, errorClass, detail);
            return true;
        }
    }
}
#endif
