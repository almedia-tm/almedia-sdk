#if UNITY_ANDROID
using System;
using UnityEngine;

namespace AlmediaSDK.Bridge
{
    internal class AndroidNativeBridge : INativeBridge, IDisposable
    {
        private const string CallbackInterface = "co.almedia.sdk.bridge.UnityCallback";
        private const string CallbackMethod = "onEvent";

        // Native keeps calling this proxy for the life of the process.
        private static readonly CallbackProxy Callback = new CallbackProxy();

        private readonly AndroidJavaObject _plugin;

        public AndroidNativeBridge()
        {
            using var bridgeClass = new AndroidJavaClass("co.almedia.sdk.bridge.AlmediaBridge");
            _plugin = bridgeClass.GetStatic<AndroidJavaObject>("INSTANCE");
            _plugin.Call("setUnityCallback", Callback);
        }

        private sealed class CallbackProxy : AndroidJavaProxy
        {
            public CallbackProxy() : base(CallbackInterface) { }

            public override AndroidJavaObject Invoke(string methodName, object[] args)
            {
                if (methodName != CallbackMethod || args == null || args.Length != 2)
                    return base.Invoke(methodName, args);
                NativeCallbacks.Enqueue(args[0] as string, args[1] as string);
                return null;
            }
        }

        private static AndroidJavaObject GetActivity()
        {
            using var unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
            return unityPlayer.GetStatic<AndroidJavaObject>("currentActivity");
        }

        public void Initialize(string json)
        {
            using var activity = GetActivity();
            if (activity == null)
            {
                AlmediaLog.Error("Cannot initialize: Android Activity not available.");
                return;
            }
            _plugin.Call("initialize", activity, json);
        }

        public void StartLinking(AlmediaPlacementType placement)
        {
            using var activity = GetActivity();
            if (activity == null)
            {
                AlmediaLog.Error("Cannot start linking: Android Activity not available.");
                return;
            }
            _plugin.Call("startLinking", activity, placement.WireName);
        }

        public void ShowRewardHub()
        {
            using var activity = GetActivity();
            if (activity == null)
            {
                AlmediaLog.Error("Cannot show reward hub: Android Activity not available.");
                return;
            }
            _plugin.Call("showRewardHub", activity);
        }

        public void ShowOffer()
        {
            using var activity = GetActivity();
            if (activity == null)
            {
                AlmediaLog.Error("Cannot show offer: Android Activity not available.");
                return;
            }
            _plugin.Call("showOffer", activity);
        }

        public void ShowBoost(string network, double revenue, string currency, string reward)
        {
            using var activity = GetActivity();
            if (activity == null)
            {
                AlmediaLog.Error("Cannot show boost: Android Activity not available.");
                return;
            }
            _plugin.Call("showBoost", activity, network, revenue, currency, reward);
        }

        public void PerformNotificationAction(string notificationId)
        {
            using var activity = GetActivity();
            if (activity == null)
            {
                AlmediaLog.Error("Cannot perform the notification action: Android Activity not available.");
                return;
            }
            _plugin.Call("performNotificationAction", activity, notificationId);
        }

        public void PerformButtonAction(string presentationId)
        {
            using var activity = GetActivity();
            if (activity == null)
            {
                AlmediaLog.Error("Cannot perform the button action: Android Activity not available.");
                return;
            }
            _plugin.Call("performButtonAction", activity, presentationId);
        }

        public void PerformButtonNotificationAction(string notificationId)
        {
            using var activity = GetActivity();
            if (activity == null)
            {
                AlmediaLog.Error("Cannot perform the button notification action: Android Activity not available.");
                return;
            }
            _plugin.Call("performButtonNotificationAction", activity, notificationId);
        }

        public void FetchNotifications() => _plugin.Call("fetchNotifications");
        public void StartNotificationPolling() => _plugin.Call("startNotificationPolling");
        public void StopNotificationPolling() => _plugin.Call("stopNotificationPolling");

        public void TrackPromoLoad(string promoJson) => _plugin.Call("trackPromoLoad", promoJson);
        public void TrackPopupShow(string popup) { if (popup == PopupName.Offer) _plugin.Call("trackOfferPopupShow"); else _plugin.Call("trackPopupShow"); }
        public void TrackPopupDismiss(string popup) { if (popup == PopupName.Offer) _plugin.Call("trackOfferPopupDismiss"); else _plugin.Call("trackPopupDismiss"); }
        public void TrackPopupCtaClick(string popup) { if (popup == PopupName.Offer) _plugin.Call("trackOfferPopupCtaClick"); else _plugin.Call("trackPopupCtaClick"); }
        public void TrackNotificationsShow(string notificationIdsJson) => _plugin.Call("trackNotificationsShow", notificationIdsJson);
        public void TrackNotificationClick(string notificationId) => _plugin.Call("trackNotificationClick", notificationId);
        public void TrackButtonNotificationsShow(string notificationIdsJson) => _plugin.Call("trackButtonNotificationsShow", notificationIdsJson);
        public void Track(string json) => _plugin.Call("track", json);
        public void SetGlobalEventParam(string key, string type, string value) => _plugin.Call("setGlobalEventParam", key, type, value);
        public void RemoveGlobalEventParam(string key) => _plugin.Call("removeGlobalEventParam", key);
        public void ClearGlobalEventParams() => _plugin.Call("clearGlobalEventParams");
        public void ActivateAdjustAutoCapture() => _plugin.Call("activateAdjustAutoCapture");
        public void TrackInGameRewardGrantDelivered(string grantId) => _plugin.Call("trackInGameRewardGrantDelivered", grantId);
        public void TrackProgressDelivered(string progressId) => _plugin.Call("trackProgressDelivered", progressId);
        public void TrackTaskCompletedDelivered(string completionId) => _plugin.Call("trackTaskCompletedDelivered", completionId);
        public void TrackBalanceChangedDelivered(string changeId) => _plugin.Call("trackBalanceChangedDelivered", changeId);

        public void NotifyPlayerQuitting() => _plugin.CallStatic("notifyPlayerQuitting");

        public bool ReportFailure(string kind, string tag, string message, string errorClass, string detail)
        {
            _plugin.Call("reportFailure", kind, tag, message, errorClass, detail);
            return true;
        }

        public void Dispose()
        {
            _plugin?.Dispose();
        }
    }
}
#endif
