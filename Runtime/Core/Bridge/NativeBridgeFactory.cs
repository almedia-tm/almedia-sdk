using UnityEngine;

namespace AlmediaSDK.Bridge
{
    internal static class NativeBridgeFactory
    {
        private static INativeBridge _instance;

#if UNITY_EDITOR
        internal static EditorMockBridge ActiveMock => _instance as EditorMockBridge;
#endif

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        internal static void ResetOnDomainReload()
        {
            _instance = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ListenForQuit()
        {
            Application.quitting -= NotifyPlayerQuitting;
            Application.quitting += NotifyPlayerQuitting;
        }

        internal static INativeBridge Create()
        {
            if (_instance != null)
                return _instance;

#if UNITY_EDITOR
            _instance = new EditorMockBridge();
#elif UNITY_IOS
            var systemVersion = UnityEngine.iOS.Device.systemVersion;
            if (SupportFloor.IsBelowIosFloor(systemVersion))
                _instance = CreateDisabledBridge(
                    "iOS " + systemVersion, "iOS " + SupportFloor.MinIosMajorVersion);
            else
                _instance = new iOSNativeBridge();
#elif UNITY_ANDROID
            var sdkInt = ReadAndroidSdkInt();
            if (SupportFloor.IsBelowAndroidFloor(sdkInt))
                _instance = CreateDisabledBridge(
                    "Android API " + sdkInt, "Android API " + SupportFloor.MinAndroidSdkInt);
            else
                _instance = new AndroidNativeBridge();
#else
            throw new System.PlatformNotSupportedException(
                "Almedia SDK only supports iOS and Android player builds.");
#endif
            return _instance;
        }

        // Subscribed to Application.quitting: must not throw.
        internal static void NotifyPlayerQuitting()
        {
            try
            {
                _instance?.NotifyPlayerQuitting();
            }
            catch (System.Exception e)
            {
                FailureReport.Bug("Could not notify native that the player is quitting", e);
            }
        }

        internal static bool TryReportFailure(string kind, string tag, string message, string errorClass, string detail)
        {
            var bridge = _instance;
            if (bridge == null) return false;
            try
            {
                return bridge.ReportFailure(kind, tag, message, errorClass, detail);
            }
            catch (System.Exception)
            {
                return false;
            }
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        private static int ReadAndroidSdkInt()
        {
            try
            {
                using var version = new AndroidJavaClass("android.os.Build$VERSION");
                return version.GetStatic<int>("SDK_INT");
            }
            catch (System.Exception e)
            {
                AlmediaLog.Warning(
                    $"Could not read Android SDK_INT ({e.GetType().Name}); assuming the OS is supported.");
                return int.MaxValue;
            }
        }
#endif

#if !UNITY_EDITOR && (UNITY_IOS || UNITY_ANDROID)
        private static INativeBridge CreateDisabledBridge(string deviceOs, string requiredOs)
        {
            AlmediaLog.Warning(
                $"Almedia SDK disabled: this device runs {deviceOs}, below the supported minimum of {requiredOs}. " +
                "Initialize() will report NotAvailable and every SDK call is inert; the app itself is unaffected.");
            return new NoOpNativeBridge();
        }
#endif
    }
}
