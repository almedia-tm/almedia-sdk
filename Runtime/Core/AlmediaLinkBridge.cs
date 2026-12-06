using System;
using UnityEngine;

namespace AlmediaSDK
{
    internal static class AlmediaLinkBridge
    {
        internal static event Action<StatusChangedResponse> StatusChanged;
        internal static event Action<LinkCompletedResponse> LinkCompleted;
        internal static event Action<NotificationsReceivedResponse> NotificationsReceived;
        internal static event Action<InGameRewardGrantResponse> InGameRewardGrantRequested;
        internal static event Action<ProgressUpdatedResponse> ProgressUpdated;
        internal static event Action<ButtonStateChangedResponse> ButtonStateChanged;
        internal static event Action<TaskCompletedResponse> TaskCompleted;
        internal static event Action<BalanceChangedResponse> BalanceChanged;
        internal static event Action<ButtonNotificationsResponse> ButtonNotificationsReceived;
        internal static event Action<ErrorCallbackResponse> ErrorOccurred;
        internal static event Action<AlmediaScreen> ScreenPresented;
        internal static event Action<AlmediaScreen, ScreenDismissedResponse> ScreenDismissed;
        internal static event Action<NativeLogResponse> NativeLogReceived;
        internal static event Action ShowLinkRequested;

        // The case labels are the native contract: the iOS and Android bridges send these names.
        internal static void Dispatch(string method, string json)
        {
            switch (method)
            {
                case "OnStatusChanged": OnStatusChanged(json); break;
                case "OnLinkCompleted": OnLinkCompleted(json); break;
                case "OnNotifications": OnNotifications(json); break;
                case "OnInGameRewardGrantRequested": OnInGameRewardGrantRequested(json); break;
                case "OnProgressUpdated": OnProgressUpdated(json); break;
                case "OnButtonStateChanged": OnButtonStateChanged(json); break;
                case "OnTaskCompleted": OnTaskCompleted(json); break;
                case "OnBalanceChanged": OnBalanceChanged(json); break;
                case "OnButtonNotifications": OnButtonNotifications(json); break;
                case "OnError": OnError(json); break;
                case "OnScreenPresented": OnScreenPresented(json); break;
                case "OnScreenDismissed": OnScreenDismissed(json); break;
                case "OnNativeLog": OnNativeLog(json); break;
                case "OnShowLinkRequested": EventDispatch.Raise(nameof(ShowLinkRequested), ShowLinkRequested); break;
                default:
                    AlmediaLog.Warning($"Unknown native callback '{method}'; dropping it.");
                    break;
            }
        }

        private static void OnStatusChanged(string json)
        {
            if (!TryParse<StatusChangedResponse>(json, nameof(OnStatusChanged), out var response)) return;
            EventDispatch.Raise(nameof(StatusChanged), StatusChanged, response);
        }

        private static void OnLinkCompleted(string json)
        {
            if (!TryParse<LinkCompletedResponse>(json, nameof(OnLinkCompleted), out var response)) return;
            EventDispatch.Raise(nameof(LinkCompleted), LinkCompleted, response);
        }

        private static void OnNotifications(string json)
        {
            if (!TryParse<NotificationsReceivedResponse>(json, nameof(OnNotifications), out var response)) return;
            EventDispatch.Raise(nameof(NotificationsReceived), NotificationsReceived, response);
        }

        private static void OnInGameRewardGrantRequested(string json)
        {
            if (!TryParse<InGameRewardGrantResponse>(json, nameof(OnInGameRewardGrantRequested), out var response)) return;
            EventDispatch.Raise(nameof(InGameRewardGrantRequested), InGameRewardGrantRequested, response);
        }

        private static void OnProgressUpdated(string json)
        {
            if (!TryParse<ProgressUpdatedResponse>(json, nameof(OnProgressUpdated), out var response)) return;
            EventDispatch.Raise(nameof(ProgressUpdated), ProgressUpdated, response);
        }

        private static void OnButtonStateChanged(string json)
        {
            if (!TryParse<ButtonStateChangedResponse>(json, nameof(OnButtonStateChanged), out var response)) return;
            EventDispatch.Raise(nameof(ButtonStateChanged), ButtonStateChanged, response);
        }

        private static void OnTaskCompleted(string json)
        {
            if (!TryParse<TaskCompletedResponse>(json, nameof(OnTaskCompleted), out var response)) return;
            EventDispatch.Raise(nameof(TaskCompleted), TaskCompleted, response);
        }

        private static void OnBalanceChanged(string json)
        {
            if (!TryParse<BalanceChangedResponse>(json, nameof(OnBalanceChanged), out var response)) return;
            EventDispatch.Raise(nameof(BalanceChanged), BalanceChanged, response);
        }

        private static void OnButtonNotifications(string json)
        {
            if (!TryParse<ButtonNotificationsResponse>(json, nameof(OnButtonNotifications), out var response)) return;
            EventDispatch.Raise(nameof(ButtonNotificationsReceived), ButtonNotificationsReceived, response);
        }

        private static void OnError(string json)
        {
            if (!TryParse<ErrorCallbackResponse>(json, nameof(OnError), out var response)) return;
            EventDispatch.Raise(nameof(ErrorOccurred), ErrorOccurred, response);
        }

        private static void OnScreenPresented(string json)
        {
            if (!TryParse<ScreenPresentedResponse>(json, nameof(OnScreenPresented), out var response)) return;
            if (!TryParseScreen(response.screen, nameof(OnScreenPresented), out var screen)) return;
            EventDispatch.Raise(nameof(ScreenPresented), ScreenPresented, screen);
        }

        private static void OnScreenDismissed(string json)
        {
            if (!TryParse<ScreenDismissedResponse>(json, nameof(OnScreenDismissed), out var response)) return;
            if (!TryParseScreen(response.screen, nameof(OnScreenDismissed), out var screen)) return;
            EventDispatch.Raise(nameof(ScreenDismissed), ScreenDismissed, screen, response);
        }

        private static void OnNativeLog(string json)
        {
            if (!TryParse<NativeLogResponse>(json, nameof(OnNativeLog), out var log)) return;
            AlmediaLog.LogNative(log);
            EventDispatch.Raise(nameof(NativeLogReceived), NativeLogReceived, log);
        }

        private static bool TryParse<T>(string json, string methodName, out T response) where T : class
        {
            try
            {
                response = JsonUtility.FromJson<T>(json);
            }
            catch (Exception e)
            {
                var message = $"Malformed JSON in {methodName}";
                var detail = $"{e.Message} | payload: {json}";
                if (methodName == nameof(OnNativeLog))
                    AlmediaLog.Error($"{message}: {detail}");
                else
                    FailureReport.Bug(message, e.GetType().FullName, detail);
                response = null;
                return false;
            }
            if (response == null)
            {
                AlmediaLog.Error($"Empty payload in {methodName} | payload: {json}");
                return false;
            }
            return true;
        }

        // An unknown or missing screen string is dropped with a warning - a lifecycle event
        // must never reach subscribers with a garbage AlmediaScreen value.
        private static bool TryParseScreen(string value, string methodName, out AlmediaScreen screen)
        {
            if (AlmediaScreen.TryFromWire(value, out screen)) return true;
            AlmediaLog.Warning($"Unrecognized screen '{value}' in {methodName}; dropping the callback.");
            return false;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        internal static void ResetAllEvents()
        {
            StatusChanged = null;
            LinkCompleted = null;
            NotificationsReceived = null;
            InGameRewardGrantRequested = null;
            ProgressUpdated = null;
            ButtonStateChanged = null;
            TaskCompleted = null;
            BalanceChanged = null;
            ButtonNotificationsReceived = null;
            ErrorOccurred = null;
            ScreenPresented = null;
            ScreenDismissed = null;
            NativeLogReceived = null;
            ShowLinkRequested = null;
        }
    }
}
