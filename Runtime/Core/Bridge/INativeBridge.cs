
namespace AlmediaSDK.Bridge
{
    internal interface INativeBridge
    {
        void Initialize(string json);
        void StartLinking(AlmediaPlacementType placement);
        void ShowRewardHub();
        void ShowOffer();
        void ShowBoost(string network, double revenue, string currency, string reward);
        void FetchNotifications();
        void StartNotificationPolling();
        void StopNotificationPolling();
        void TrackPromoLoad(string promoJson);
        void TrackPopupShow(string popup);
        void TrackPopupDismiss(string popup);
        void TrackPopupCtaClick(string popup);
        void TrackNotificationsShow(string notificationIdsJson);
        void TrackNotificationClick(string notificationId);
        void PerformNotificationAction(string notificationId);
        void PerformButtonAction(string presentationId);
        void PerformButtonNotificationAction(string notificationId);
        void TrackButtonNotificationsShow(string notificationIdsJson);
        void Track(string json);
        void SetGlobalEventParam(string key, string type, string value);
        void RemoveGlobalEventParam(string key);
        void ClearGlobalEventParams();
        void ActivateAdjustAutoCapture();
        void TrackInGameRewardGrantDelivered(string grantId);
        void TrackProgressDelivered(string progressId);
        void TrackTaskCompletedDelivered(string completionId);
        void TrackBalanceChangedDelivered(string changeId);
        void NotifyPlayerQuitting();
        bool ReportFailure(string kind, string tag, string message, string errorClass, string detail);
    }
}
