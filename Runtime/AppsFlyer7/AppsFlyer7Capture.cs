using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using AppsFlyerSDK;
using UnityEngine;
using UnityEngine.Scripting;

namespace AlmediaSDK.AppsFlyer7Integration
{
    // AppsFlyer 7: subscribes to the hook the build-time weaver adds to AppsFlyer.logEvent, logAdRevenue, stop and validateAndLogInAppPurchase.
    internal static class AppsFlyer7Capture
    {
        internal const string HookFieldName = "AlmediaCaptureHook";

        private static readonly Action<string, object, object> Handler = OnCall;
        private static FieldInfo _hook;
        private static bool _stopped;
        private static bool _capturing;

        // Seam for tests.
        internal static Action<AlmediaEvent> Record = DefaultRecord;

        internal static bool IsInstalled => _capturing && _hook != null && Contains(_hook.GetValue(null) as Action<string, object, object>);

        [Preserve]
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterAssembliesLoaded)]
        private static void Register()
        {
            // AppsFlyer 6.x is captured through its bridge by the AlmediaSDK.AppsFlyer assembly.
            if (MajorVersion(AppsFlyer.kAppsFlyerPluginVersion) != 7) return;
            MmpAutoCapture.AppsFlyerInstallHook = Install;
            Observe();
        }

        // Attached before any host code runs, so a stop(true) made before Activate is seen; nothing is recorded until Install.
        internal static void Observe()
        {
            _stopped = false;
            _capturing = false;
            Attach();
        }

        internal static void Install()
        {
            if (!Attach())
            {
                AlmediaLog.Warning("AppsFlyer auto-capture disabled - the build did not add Almedia's hook to AppsFlyer " +
                                   "(see the 'Almedia AppsFlyer capture' warning in the build log).");
                return;
            }
            _capturing = true;
            AlmediaLog.Info("AppsFlyer auto-capture installed.");
        }

        private static bool Attach()
        {
            var hook = _hook ?? FindHook();
            if (hook == null) return false;
            var current = hook.GetValue(null) as Action<string, object, object>;
            if (!Contains(current)) hook.SetValue(null, current + Handler);
            _hook = hook;
            return true;
        }

        internal static void Uninstall()
        {
            if (_hook != null) _hook.SetValue(null, (_hook.GetValue(null) as Action<string, object, object>) - Handler);
            _hook = null;
            _stopped = false;
            _capturing = false;
        }

        internal static FieldInfo FindHook()
        {
            var field = typeof(AppsFlyer).GetField(HookFieldName, BindingFlags.Public | BindingFlags.Static);
            return field?.FieldType == typeof(Action<string, object, object>) ? field : null;
        }

        // Runs inside the host's AppsFlyer call, before AppsFlyer's own body: it must never throw.
        private static void OnCall(string method, object first, object second)
        {
            try
            {
                switch (method)
                {
                    // stop(true) is AppsFlyer's opt-out. Calls made this session are seen, before or after Activate.
                    case "stop":
                        _stopped = first is bool stop && stop;
                        return;
                    case "logEvent" when _capturing && !_stopped:
                        Record(AppsFlyerEventMapping.ToEvent(first as string, second as Dictionary<string, string>));
                        return;
                    case "logAdRevenue" when _capturing && !_stopped && first is AFAdRevenueData data:
                        Record(AppsFlyerEventMapping.ToAdImpression(data.monetizationNetwork, data.mediationNetwork.ToString(),
                            data.currencyIso4217Code, data.eventRevenue, second as Dictionary<string, string>));
                        return;
                    case "validateAndLogInAppPurchase" when _capturing && !_stopped:
                        var purchase = ToValidatedPurchase(first, second as Dictionary<string, string>);
                        if (purchase != null) Record(purchase);
                        return;
                }
            }
            catch
            {
                // Swallowed so the host's AppsFlyer call always proceeds.
            }
        }

        // A host's own IAFPurchaseDetails has nothing readable, so it is not reported.
        private static AlmediaEvent ToValidatedPurchase(object details, Dictionary<string, string> additionalParameters)
        {
            switch (details)
            {
                case AFSDKPurchaseDetailsIOS ios:
                    return AppsFlyerEventMapping.ToValidatedPurchase(ios.productId, ios.transactionId, null,
                        ios.purchaseType == AFSDKPurchaseType.Subscription, additionalParameters);
                case AFPurchaseDetailsAndroid android:
                    return AppsFlyerEventMapping.ToValidatedPurchase(android.productId, null, android.purchaseToken,
                        android.purchaseType == AFPurchaseType.Subscription, additionalParameters);
                default:
                    return null;
            }
        }

        private static void DefaultRecord(AlmediaEvent e)
            => Almedia.RecordEvent(e, AppsFlyerEventMapping.Source, AppsFlyer.kAppsFlyerPluginVersion);

        private static bool Contains(Action<string, object, object> current)
            => current != null && Array.IndexOf(current.GetInvocationList(), (Delegate)Handler) >= 0;

        internal static int MajorVersion(string version)
            => int.TryParse((version ?? "").Split('.')[0], NumberStyles.None, CultureInfo.InvariantCulture, out var major) ? major : -1;
    }
}
