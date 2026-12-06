using System.Collections;
using System.Globalization;
using AppsFlyerSDK;
using UnityEngine;
using UnityEngine.Scripting;

namespace AlmediaSDK.AppsFlyerIntegration
{
    /// <summary>
    /// Registers the AppsFlyer auto-capture installer with the main assembly's
    /// <see cref="MmpAutoCapture"/> seam. Compiled in only when the AppsFlyer plugin is present
    /// and the ALMEDIA_APPSFLYER_AUTOCAPTURE opt-in define is set (see the asmdef), so the main
    /// package still compiles for hosts without AppsFlyer.
    ///
    /// Note: AppsFlyer.instance is public in the plugin source but absent from AppsFlyer's API
    /// reference - an undocumented seam with no compatibility promise. The version pin here and
    /// the QA app carrying the real plugin are the guard; server-side postbacks remain the
    /// production-grade route (see the design doc).
    /// </summary>
    internal static class AppsFlyerAutoCaptureBootstrap
    {
        private const int PollSeconds = 30;

        [Preserve]
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterAssembliesLoaded)]
        private static void Register()
        {
            MmpAutoCapture.AppsFlyerInstallHook = Install;
        }

        private static void Install()
        {
            if (!IsSupportedVersion(AppsFlyer.kAppsFlyerPluginVersion))
            {
                AlmediaLog.Info(
                    $"AppsFlyer auto-capture disabled - plugin version {AppsFlyer.kAppsFlyerPluginVersion} " +
                    $"is outside the tested {OldestTested}-{NewestTested} range.");
                return;
            }

            if (TryWrap()) return;

            // The host may not have called AppsFlyer.initSDK yet; poll briefly for the bridge.
            var host = new GameObject("AlmediaAppsFlyerAutoCapture");
            host.hideFlags = HideFlags.HideAndDontSave;
            Object.DontDestroyOnLoad(host);
            host.AddComponent<Poller>().Begin(host);
        }

        /// <summary>Wraps the live bridge; returns true once wrapped or already ours.</summary>
        internal static bool TryWrap()
        {
            var current = AppsFlyer.instance;
            if (current == null) return false;
            if (current is AlmediaAppsFlyerBridgeDecorator) return true;
            // A bridge AppsFlyer set up before initSDK (setIsDebug etc.) is replaced by initSDK; wait for that one.
            if (!current.isInit) return false;

            // Chain-safe: we forward through whatever is there, including another SDK's wrapper.
            AppsFlyer.instance = AlmediaAppsFlyerBridgeDecorator.Wrap(current, AppsFlyer.kAppsFlyerPluginVersion);
            AlmediaLog.Info("AppsFlyer auto-capture installed.");
            return true;
        }

        // Keep in step with the asmdef's versionDefines: a newer plugin may change the bridge interface.
        internal const string OldestTested = "6.15.1";
        internal const string NewestTested = "6.18.3";

        internal static bool IsSupportedVersion(string version)
        {
            var parsed = ParseVersion(version);
            return parsed != null && parsed >= ParseVersion(OldestTested) && parsed <= ParseVersion(NewestTested);
        }

        private static System.Version ParseVersion(string version)
        {
            var parts = (version ?? "").Split('.');
            if (parts.Length < 2) return null;
            var numbers = new int[3];
            for (var i = 0; i < 3 && i < parts.Length; i++)
                if (!int.TryParse(parts[i], NumberStyles.None, CultureInfo.InvariantCulture, out numbers[i])) return null;
            return new System.Version(numbers[0], numbers[1], numbers[2]);
        }

        private sealed class Poller : MonoBehaviour
        {
            private GameObject _host;

            internal void Begin(GameObject host)
            {
                _host = host;
                StartCoroutine(Poll());
            }

            private IEnumerator Poll()
            {
                for (var elapsed = 0; elapsed < PollSeconds; elapsed++)
                {
                    bool wrapped;
                    try
                    {
                        wrapped = TryWrap();
                    }
                    catch (System.Exception failure)
                    {
                        FailureReport.Bug("AppsFlyer auto-capture: attaching to AppsFlyer failed", failure);
                        wrapped = true;
                    }
                    if (wrapped)
                    {
                        Destroy(_host);
                        yield break;
                    }
                    yield return new WaitForSecondsRealtime(1f);
                }
                AlmediaLog.Info("AppsFlyer auto-capture gave up - AppsFlyer.instance never appeared.");
                Destroy(_host);
            }
        }
    }
}
