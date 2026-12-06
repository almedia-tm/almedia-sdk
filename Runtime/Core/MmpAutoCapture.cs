using System;

namespace AlmediaSDK
{
    /// <summary>
    /// The seam the optional MMP assemblies plug into. The main assembly has no compile-time
    /// dependency on any MMP SDK, so the AppsFlyer hook stays null unless the optional
    /// Almedia.AppsFlyer assembly is compiled in - and an Activate call without it is a logged
    /// no-op rather than a missing-type error.
    /// </summary>
    internal static class MmpAutoCapture
    {
        /// <summary>
        /// Set by the optional Almedia.AppsFlyer assembly's bootstrap (via
        /// RuntimeInitializeOnLoadMethod). Installs the bridge decorator when invoked.
        /// </summary>
        internal static Action AppsFlyerInstallHook;

        // Seam for tests.
        internal static Action AdjustNativeActivate = Almedia.ActivateNativeAdjustCapture;

        internal static void ActivateAppsFlyer()
        {
            if (AppsFlyerInstallHook == null)
            {
                AlmediaLog.Info(
                    "AppsFlyer auto-capture requested but support is not compiled in - skipping. " +
                    "See the docs to enable the Almedia.AppsFlyer assembly.");
                return;
            }
            try
            {
                AppsFlyerInstallHook.Invoke();
            }
            catch (Exception failure)
            {
                FailureReport.Bug("AppsFlyer auto-capture: activation failed", failure);
            }
        }

        internal static void ActivateAdjustNative() => AdjustNativeActivate();
    }
}
