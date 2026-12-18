using System;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace AlmediaSDK.Editor
{
    /// <summary>
    /// Tells the developer that the project's code has a migration waiting, and leaves the decision
    /// to them. It reads files and changes none: the migration starts from the report window.
    /// </summary>
    [InitializeOnLoad]
    internal static class AlmediaUpgrade
    {
        private const string ScannedKey = "Almedia.Migration.ScannedState";
        private const string AutomaticKey = "Almedia.Migration.Automatic";
        private const string ManualKey = "Almedia.Migration.Manual";
        private const string ReasonsKey = "Almedia.Migration.Reasons";
        private const string WarnedKey = "Almedia.Migration.Warned";

        static AlmediaUpgrade()
        {
            if (Application.isBatchMode) return;
            EditorApplication.delayCall += Check;
        }

        private static int Automatic => SessionState.GetInt(AutomaticKey, 0);
        private static int Manual => SessionState.GetInt(ManualKey, 0);

        // EditorPrefs are shared by every project on the machine.
        private static string ProjectKey(string name)
            => "com.almedialink.migration." + Hash128.Compute(Application.dataPath) + "." + name;

        /// <summary>True while Almedia &gt; Settings shows the migration section.</summary>
        internal static bool Pending
            => IsPending(Automatic + Manual, EditorPrefs.GetString(ProjectKey("dismissed"), ""), Almedia.Version);

        /// <param name="dismissed">The SDK version the developer last answered Not now for, or empty.</param>
        internal static bool IsPending(int places, string dismissed, string version) => places > 0 && dismissed != version;

        /// <summary>Whether Almedia &gt; Settings opens by itself. After the first time the Console line is the reminder.</summary>
        /// <param name="prompted">The SDK version it last opened for, or empty.</param>
        internal static bool ShouldOpen(bool pending, string prompted, string version) => pending && prompted != version;

        internal static void Record(MigrationReview review)
        {
            int automatic = AlmediaCodeMigration.Places(review.Automatic), manual = AlmediaCodeMigration.Places(review.Manual);
            SessionState.SetInt(AutomaticKey, automatic);
            SessionState.SetInt(ManualKey, manual);
            SessionState.SetString(ReasonsKey, string.Join(" ", review.Rules.Select(r => r.Reason)));

            bool clean = automatic + manual == 0 && review.Scan.Unreadable.Count == 0 && !EditorUtility.scriptCompilationFailed;
            string key = ProjectKey("clean"), value = clean ? Almedia.Version : "";
            if (EditorPrefs.GetString(key, "") != value) EditorPrefs.SetString(key, value);
        }

        /// <summary>
        /// Whether to read the project's code now. Code on a removed API cannot compile, so a project
        /// with compile errors is scanned once per editor session. One that compiles can still hold
        /// old code in an inactive #if branch: it is scanned once per SDK version, and once per
        /// session while the last scan found something. A new compile state means the code changed.
        /// </summary>
        /// <param name="scanned">The compile state at this session's last scan, or empty.</param>
        /// <param name="clean">The last scan of this SDK version found nothing in a project that compiled.</param>
        internal static bool ShouldScan(bool compiles, string scanned, bool clean)
            => scanned != State(compiles) && !(compiles && clean);

        private static string State(bool compiles) => compiles ? "compiles" : "failed";

        private static void Check()
        {
            try
            {
                bool compiles = !EditorUtility.scriptCompilationFailed;
                bool clean = EditorPrefs.GetString(ProjectKey("clean"), "") == Almedia.Version;
                if (ShouldScan(compiles, SessionState.GetString(ScannedKey, ""), clean))
                {
                    SessionState.SetString(ScannedKey, State(compiles));
                    Record(AlmediaCodeMigration.Review(AlmediaCodeMigration.ProjectRoot));
                }
                Prompt();
            }
            catch (Exception e)
            {
                // This check is a courtesy. It must not add an error to a project that has its own to fix.
                Debug.LogWarning("[Almedia] The code migration check did not finish: " + e.Message);
            }
        }

        private static void Prompt()
        {
            bool pending = Pending;
            if (pending && !SessionState.GetBool(WarnedKey, false))
            {
                SessionState.SetBool(WarnedKey, true);
                Debug.LogWarning($"[Almedia] {Summary()} Open Almedia > Settings to review.{Consent()}");
            }

            string prompted = ProjectKey("prompted");
            if (!ShouldOpen(pending, EditorPrefs.GetString(prompted, ""), Almedia.Version)) return;
            EditorPrefs.SetString(prompted, Almedia.Version);
            AlmediaSettingsEditor.ShowWindow();
        }

        private static string Summary()
        {
            if (Automatic == 0)
                return $"{Places(Manual)} in this project's code still {(Manual == 1 ? "needs" : "need")} a manual change " +
                       "to finish the migration.";
            string manual = Manual == 0 ? "" : $", and {Places(Manual)} {(Manual == 1 ? "needs" : "need")} a manual change";
            // What the rule sets that found something say, for example "Almedia SDK 2.0 removed the AlmediaLink API."
            string reasons = SessionState.GetString(ReasonsKey, "");
            return $"{reasons} {Places(Automatic)} in this project's code can be migrated automatically{manual}.".TrimStart();
        }

        // Only said while there is something the tool would change.
        private static string Consent() => Automatic == 0 ? "" : " Nothing changes until you choose to migrate.";

        private static string Places(int count) => count == 1 ? "1 place" : count + " places";

        /// <summary>The section at the top of Almedia &gt; Settings. Draws nothing unless a migration is pending.</summary>
        internal static void DrawSection()
        {
            if (!Pending) return;

            AlmediaEditorUI.Header(true, "Code Migration", false);
            GUILayout.Space(6);
            EditorGUILayout.HelpBox(Summary() + Consent(), MessageType.Warning);
            GUILayout.Space(4);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Review...", GUILayout.Width(90))) AlmediaMigrationWindow.Open();
                var notNow = new GUIContent("Not now",
                    "Hides this section until the next SDK version. Almedia > Code Migration still opens the report.");
                if (GUILayout.Button(notNow, GUILayout.Width(90)))
                    EditorPrefs.SetString(ProjectKey("dismissed"), Almedia.Version);
                GUILayout.FlexibleSpace();
                if (EditorGUILayout.LinkButton("Migration guide")) Application.OpenURL(AlmediaCodeMigration.GuideUrl);
            }
            GUILayout.Space(12);
        }
    }
}
