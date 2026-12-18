using System;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace AlmediaSDK.Editor
{
    /// <summary>
    /// While the upgrade bridge declares the removed AlmediaLink API for host code, the project compiles
    /// but cannot work. Play mode, player builds and command-line test runs stay blocked, as the compile
    /// errors blocked them, until the code is migrated.
    /// </summary>
    [InitializeOnLoad]
    internal sealed class UpgradeBridgeGuard : IPreprocessBuildWithReport
    {
        internal const string Message = "[Almedia] This project still uses the AlmediaLink API, which Almedia SDK 2.0 removed. " +
                                        "It compiles only so that the code migration can run: open Almedia > Code Migration.";

        static UpgradeBridgeGuard()
        {
            EditorApplication.playModeStateChanged += OnPlayMode;
            // A CI test run would otherwise pass on code that cannot work. The command-line migration does not run tests.
            if (IsCommandLineTestRun(Environment.GetCommandLineArgs()) && Active)
            {
                Debug.LogError(Message);
                EditorApplication.Exit(1);
            }
        }

        internal static bool IsCommandLineTestRun(string[] args) =>
            args.Any(a => a.Equals("-runTests", StringComparison.OrdinalIgnoreCase) || a.Equals("-runEditorTests", StringComparison.OrdinalIgnoreCase));

        /// <summary>True while a loaded assembly was compiled with the bridge's declarations.</summary>
        internal static bool Active => AppDomain.CurrentDomain.GetAssemblies().Any(a => !a.IsDynamic &&
            (a.GetType("AlmediaLink.__UpgradeBridge", false) != null || a.GetType("AlmediaLink.Editor.__UpgradeBridgeEditor", false) != null));

        public int callbackOrder => int.MinValue;

        public void OnPreprocessBuild(BuildReport report)
        {
            if (Active) throw new BuildFailedException(Message);
        }

        private static void OnPlayMode(PlayModeStateChange change)
        {
            if (change != PlayModeStateChange.ExitingEditMode || !Active) return;
            EditorApplication.isPlaying = false;
            Debug.LogError(Message);
        }
    }
}
