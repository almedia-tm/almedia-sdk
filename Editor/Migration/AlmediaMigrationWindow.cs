using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace AlmediaSDK.Editor
{
    // Inside the namespace, so that it wins over the runtime's AlmediaSDK.UI namespace.
    using UI = AlmediaEditorUI;

    /// <summary>
    /// The report of the code migration: what it would change, line by line, and what it leaves
    /// to the developer. Nothing is written before the developer presses Migrate and confirms.
    /// </summary>
    internal sealed class AlmediaMigrationWindow : EditorWindow
    {
        // IMGUI lays out every row on every repaint. Past this many the window gets slow.
        private const int MaxRows = 300;

        // Unity saves a window's private fields across a recompile and gives them back changed:
        // a null string returns empty. These are rebuilt instead.
        [NonSerialized] private MigrationReview _review;
        [NonSerialized] private string _error;
        [NonSerialized] private Rect _view;
        [NonSerialized] private bool _lit;

        private Vector2 _scroll;
        private bool _showManual = true;
        private bool _showAutomatic = true;
        [SerializeField] private List<string> _folded = new List<string>(); // section key + path of each folded file

        [MenuItem("Almedia/Code Migration")]
        internal static void Open()
        {
            var window = GetWindow<AlmediaMigrationWindow>(true, "Almedia Code Migration");
            window.minSize = new Vector2(640, 460);
            window.Show();
        }

        // Also runs after the recompile that follows a migration.
        private void OnEnable()
        {
            wantsMouseMove = true;
            wantsMouseEnterLeaveWindow = true;
            Rescan();
        }

        private void ScanAgain()
        {
            _error = null;
            Rescan();
        }

        private void Rescan()
        {
            try
            {
                _review = AlmediaCodeMigration.Review(AlmediaCodeMigration.ProjectRoot);
                AlmediaUpgrade.Record(_review);
            }
            catch (Exception e)
            {
                _review = null;
                _error = "The scan did not finish: " + e.Message;
            }
        }

        private void OnGUI()
        {
            var eventType = Event.current.type;
            UI.BeginGUI();

            int automatic = 0, manual = 0, files = 0;
            if (_review != null)
            {
                automatic = AlmediaCodeMigration.Places(_review.Automatic);
                manual = AlmediaCodeMigration.Places(_review.Manual);
                files = _review.Scan.Files.Count(f => f.Items.Any(i => i.Automatic));
            }

            DrawHeader(automatic, manual, files);
            _scroll = UI.BeginScroll(_scroll, _view);
            using (new EditorGUILayout.VerticalScope(UI.Style.Body))
            {
                if (_review != null) DrawSections(automatic, manual);
            }
            UI.EndScroll(ref _view);

            UI.EndGUI(this, eventType, ref _lit);
        }

        private void DrawHeader(int automatic, int manual, int files)
        {
            var s = UI.Style;
            UI.BeginBand();
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Label("Code Migration", s.Title, GUILayout.Height(24));
                GUILayout.FlexibleSpace();
                using (new EditorGUILayout.VerticalScope())
                {
                    GUILayout.Space(4);
                    if (EditorGUILayout.LinkButton("Migration guide")) Application.OpenURL(AlmediaCodeMigration.GuideUrl);
                }
            }

            if (_review != null)
            {
                GUILayout.Space(2);
                foreach (var rules in _review.Rules) GUILayout.Label($"{rules.Name}: {rules.Reason}", s.Muted);
                GUILayout.Label(Status(automatic, manual, files), s.Strong);
                DrawLast();
            }
            if (_error != null) EditorGUILayout.HelpBox(_error, MessageType.Error);
            if (_review != null)
            {
                string notRead = AlmediaCodeMigration.NotRead(_review.Scan);
                if (notRead != "") EditorGUILayout.HelpBox(notRead, _review.Scan.Unreadable.Count > 0 ? MessageType.Warning : MessageType.Info);
            }

            UI.Divider();
            using (new EditorGUILayout.HorizontalScope())
            {
                // With nothing to rewrite yet, Migrate still reads the scenes and prefabs that the scan left out.
                using (new EditorGUI.DisabledScope(automatic == 0 && !(_review?.Scan.AssetsPending ?? false)))
                {
                    if (GUILayout.Button(automatic == 0 ? "Migrate" : $"Migrate {Places(automatic)}"))
                        Migrate(automatic, files);
                }
                if (GUILayout.Button("Scan again")) ScanAgain();
                GUILayout.FlexibleSpace();
                if (automatic + manual > 0)
                {
                    if (GUILayout.Button("Expand all")) _folded.Clear();
                    if (GUILayout.Button("Collapse all")) FoldAll();
                }
            }
            UI.EndBand();
        }

        private string Status(int automatic, int manual, int files)
        {
            if (automatic + manual == 0)
                return (_review.Last == null ? "Nothing to migrate." : "Nothing left to migrate.") +
                       " No code under Assets or in embedded packages needs a change.";
            if (automatic == 0)
                return $"Nothing left to migrate automatically. {Places(manual)} {(manual == 1 ? "needs" : "need")} a manual change.";
            return $"{Places(automatic)} in {(files == 1 ? "1 file" : files + " files")} can be migrated automatically." +
                   (manual == 0 ? "" : $" {Places(manual)} {(manual == 1 ? "needs" : "need")} a manual change.");
        }

        private void DrawLast()
        {
            var last = _review.Last;
            if (last == null) return;

            GUILayout.Label(
                $"Migrated {Places(last.Places)} in {(last.Files.Count == 1 ? "1 file" : last.Files.Count + " files")} on {last.Time}. " +
                $"The originals are in {last.BackupFolder}.", UI.Style.Text);
        }

        private void DrawSections(int automatic, int manual)
        {
            if (automatic + manual == 0)
            {
                UI.EmptyState("Nothing to migrate");
                return;
            }
            if (automatic > 0)
            {
                _showAutomatic = UI.Header(_showAutomatic, $"Can be migrated automatically ({automatic})");
                if (_showAutomatic) DrawFiles(_review.Automatic, true);
                GUILayout.Space(12);
            }
            if (manual > 0)
            {
                _showManual = UI.Header(_showManual, $"Needs a manual change ({manual})");
                if (_showManual)
                {
                    DrawFiles(_review.Manual, false);
                    DrawDone();
                }
            }
        }

        private void FoldAll()
        {
            _folded.Clear();
            if (_review == null) return;
            _folded.AddRange(_review.Automatic.Select(i => Key(true, i.Path)).Distinct());
            _folded.AddRange(_review.Manual.Select(i => Key(false, i.Path)).Distinct());
        }

        private static string Key(bool automatic, string path) => (automatic ? "a:" : "m:") + path;

        private void DrawFiles(List<MigrationItem> items, bool automatic)
        {
            int rows = 0, listed = 0, total = AlmediaCodeMigration.Places(items);
            var folded = new HashSet<string>(_folded);
            GUILayout.Space(4);
            foreach (var file in items.GroupBy(i => i.Path))
            {
                if (rows >= MaxRows) break;
                // In the order of the file: the scan finds a using it adds last.
                var lines = file.GroupBy(i => i.Line).OrderBy(line => line.Key).ToList();
                string key = Key(automatic, file.Key);
                bool open = !folded.Contains(key);
                // One migration is named in the header. With several, each file says whose it is.
                string owner = _review.Rules.Count > 1 ? file.First().Migration : null;

                bool nowOpen = UI.FileRow(open, file.Key, owner, out bool openFile);
                if (openFile) OpenAt(file.Key, lines[0].Key);
                if (nowOpen != open)
                {
                    if (nowOpen) _folded.Remove(key);
                    else _folded.Add(key);
                }
                if (nowOpen)
                {
                    UI.BeginIndent();
                    listed += automatic ? DrawAutomatic(lines, ref rows) : DrawManual(lines, ref rows);
                    UI.EndIndent();
                }
                else
                {
                    rows++;
                    listed += lines.Count;
                }
            }
            if (total > listed)
            {
                GUILayout.Space(8);
                UI.Description($"{total - listed} more are not shown here. The report written by the migration lists all of them.");
            }
        }

        // Returns how many lines it drew.
        private static int DrawAutomatic(List<IGrouping<int, MigrationItem>> lines, ref int rows)
        {
            int drawn = 0, previous = 0;
            var shown = new HashSet<(char, string)>();
            UI.BeginCode();
            foreach (var line in lines)
            {
                if (rows++ >= MaxRows) break;
                drawn++;
                if (previous > 0 && line.Key > previous + 1) UI.Fold();
                previous = line.Key;
                // The changes of one line share its code. A using added at it has its own, on its own line.
                shown.Clear();
                foreach (var item in line.OrderBy(i => i.LineAfter))
                {
                    if (!string.IsNullOrEmpty(item.Code) && shown.Add(('-', item.Code)) &&
                        UI.DiffRow(item.Line, '-', item.Code, UI.Row.Removed))
                        OpenAt(item.Path, item.Line);
                    if (!string.IsNullOrEmpty(item.CodeAfter) && shown.Add(('+', item.CodeAfter)) &&
                        UI.DiffRow(item.LineAfter > 0 ? item.LineAfter : item.Line, '+', item.CodeAfter, UI.Row.Added))
                        OpenAt(item.Path, item.Line);
                }
            }
            UI.EndCode();
            return drawn;
        }

        private static int DrawManual(List<IGrouping<int, MigrationItem>> lines, ref int rows)
        {
            int drawn = 0;
            foreach (var line in lines)
            {
                if (rows++ >= MaxRows) break;
                if (drawn++ > 0) GUILayout.Space(12);
                var first = line.First();
                if (!string.IsNullOrEmpty(first.Code))
                {
                    UI.BeginCode();
                    if (UI.DiffRow(first.Line, '!', first.Code, UI.Row.Flagged)) OpenAt(first.Path, first.Line);
                    UI.EndCode();
                    GUILayout.Space(4);
                }
                foreach (var item in line) DrawManualItem(item);
            }
            return drawn;
        }

        private static void DrawManualItem(MigrationItem item)
        {
            bool suggestion = !string.IsNullOrEmpty(item.Suggestion), guide = !string.IsNullOrEmpty(item.Guide);
            EditorGUILayout.HelpBox(item.Summary, MessageType.Warning);
            if (suggestion)
            {
                GUILayout.Space(4);
                UI.BeginCode();
                foreach (string code in item.Suggestion.Split('\n')) UI.DiffRow(0, '+', code, UI.Row.Added);
                UI.EndCode();
            }
            if (suggestion || guide)
            {
                GUILayout.Space(4);
                using (new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.FlexibleSpace();
                    if (suggestion && GUILayout.Button(new GUIContent("Copy", "Copy the suggested code")))
                        EditorGUIUtility.systemCopyBuffer = item.Suggestion;
                    if (guide && GUILayout.Button(new GUIContent("Guide", "Open this part of the migration guide")))
                        Application.OpenURL(AlmediaCodeMigration.GuideUrl + "#" + item.Guide);
                }
            }
        }

        private void DrawDone()
        {
            if (_review.Left == 0) return;

            GUILayout.Space(10);
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.FlexibleSpace();
                const string tooltip = "Takes what the last migration left for you off this list. Your code is not changed. " +
                                       "Code that still needs a change is listed again by the next scan.";
                if (!GUILayout.Button(new GUIContent("Mark all as done", tooltip))) return;
            }

            bool confirmed = EditorUtility.DisplayDialog("Mark all as done",
                $"This takes {Places(_review.Left)} off the list. Your code is not changed.\n\n" +
                $"The full list stays in {_review.Last.BackupFolder}/{AlmediaCodeMigration.ReportFile}. " +
                "Code that still needs a change is listed again by the next scan.",
                "Mark as done", "Cancel");
            if (confirmed)
            {
                try
                {
                    AlmediaCodeMigration.MarkDone(AlmediaCodeMigration.ProjectRoot, _review.Last);
                    _error = null;
                }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
                {
                    _error = e.Message;
                }
                Rescan();
            }
            ExitAfterDialog();
        }

        // The layout this pass built does not outlive a dialog, whatever the answer was. Going on
        // with it can log layout errors in the project's Console.
        private static void ExitAfterDialog() => GUIUtility.ExitGUI();

        private void Migrate(int places, int files)
        {
            // A native alert is narrow: every sentence makes it taller.
            string reads = _review.Scan.AssetsPending
                ? "It first reads your scenes and prefabs to check your link popup. That can take a while.\n\n"
                : "";
            bool confirmed = EditorUtility.DisplayDialog("Migrate code",
                $"This rewrites {Places(places)} in {(files == 1 ? "1 file" : files + " files")}.\n\n" + reads +
                "Commit or shelve your work first: version control undoes it. " +
                $"Originals are copied to {AlmediaCodeMigration.BackupRoot}.",
                "Migrate", "Cancel");
            if (confirmed)
            {
                var result = AlmediaCodeMigration.Apply(_review.Scan);
                _error = result.Error == null ? null : "Nothing was changed. " + result.Error;
                Rescan();
            }
            ExitAfterDialog();
        }

        private static void OpenAt(string path, int line)
        {
            var asset = AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(path);
            if (asset != null) AssetDatabase.OpenAsset(asset, line);
            else EditorUtility.RevealInFinder(Path.GetFullPath(path));
        }

        private static string Places(int count) => count == 1 ? "1 place" : count + " places";
    }
}
