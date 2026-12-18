using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

namespace AlmediaSDK.Editor
{
    internal sealed class MigrationScan
    {
        public string Root;
        public IReadOnlyList<MigrationRules> Rules = MigrationRules.All;
        public readonly List<FileMigration> Files = new List<FileMigration>();
        public readonly List<string> LinkedFolders = new List<string>(); // not read
        public readonly List<string> Unreadable = new List<string>(); // folders and files that could not be opened
        public string LinkPopup;
        public bool AssetsPending; // scenes and prefabs are still to be read, which Apply does

        public IEnumerable<MigrationItem> Items => Files.SelectMany(f => f.Items);
        public List<MigrationItem> Automatic => Items.Where(i => i.Automatic).ToList();
        public List<MigrationItem> Manual => Items.Where(i => !i.Automatic).ToList();
    }

    [Serializable]
    internal sealed class MigrationResult
    {
        public string Time;
        public int Places;
        public string BackupFolder;
        public string Error;
        public List<string> Files = new List<string>();
        public List<MigrationItem> Manual = new List<MigrationItem>();
    }

    /// <summary>What the report window shows: a fresh scan, plus what the last migration left to do.</summary>
    internal sealed class MigrationReview
    {
        public MigrationScan Scan;
        public MigrationResult Last;
        public List<MigrationItem> Automatic;
        public List<MigrationItem> Manual;
        public List<MigrationRules> Rules; // the rule sets the items come from
        public int Left; // the places among them that only the last migration still lists
    }

    /// <summary>
    /// Migrates a project's own code when an SDK update asks for it. What is migrated is in the
    /// rule sets of <see cref="MigrationRules.All"/>. It never runs by itself: the developer starts
    /// it from the Almedia menu or from the command line.
    /// </summary>
    public static class AlmediaCodeMigration
    {
        internal const string GuideUrl = "https://github.com/almedia-tm/almedia-sdk/blob/main/Documentation~/migration-guide.md";
        internal const string BackupRoot = "Library/AlmediaMigration";
        private const string ResultFile = "result.json";
        internal const string ReportFile = "report.txt";

        private static readonly Regex OwnPackage = new Regex("\"name\"\\s*:\\s*\"com\\.almedia\\.(sdk|link)\"");

        /// <summary>
        /// Command-line entry. Close the editor, then run Unity with
        /// <c>-batchmode -ignoreCompilerErrors -executeMethod AlmediaSDK.Editor.AlmediaCodeMigration.Run -quit</c>.
        /// Running it is the consent: it migrates what it can and logs the rest.
        /// </summary>
        public static void Run()
        {
            var review = Review(ProjectRoot, true);
            var scan = review.Scan;
            string earlier = LeftEarlier(review);
            if (scan.Files.Count == 0)
            {
                Log(("[Almedia] Code migration: nothing to migrate. " + NotRead(scan)).TrimEnd());
                if (earlier != "") Log(earlier);
                return;
            }

            var result = Apply(scan);
            if (result.Error != null)
            {
                Debug.LogError("[Almedia] Code migration stopped and changed nothing. " + result.Error);
                if (Application.isBatchMode) EditorApplication.Exit(1);
                return;
            }
            Log(Describe(scan, result));
            if (earlier != "") Log(earlier);
        }

        /// <summary>
        /// A line for the log on what the last migration left and this run does not list: a file with no
        /// old name left is not read again, so a second run would look as if those places were done.
        /// Empty when there is none.
        /// </summary>
        internal static string LeftEarlier(MigrationReview review)
        {
            // A line that the scan lists too is counted there.
            int more = Places(review.Manual) - Places(review.Scan.Manual);
            return more == 0 ? "" :
                $"[Almedia] Code migration: {more} more {(more == 1 ? "place still needs" : "places still need")} " +
                $"manual changes from the migration of {review.Last.Time}. See {review.Last.BackupFolder}/{ReportFile}.";
        }

        /// <summary>How many places a list of items covers. Several items on one line are one place.</summary>
        internal static int Places(IEnumerable<MigrationItem> items)
            => items.Select(i => i.Path + ":" + i.Line).Distinct().Count();

        internal static string ProjectRoot => Directory.GetCurrentDirectory();

        internal static MigrationScan Scan() => Scan(ProjectRoot);

        /// <summary>The rule sets that items come from, in the order of the list.</summary>
        internal static List<MigrationRules> RulesOf(IEnumerable<MigrationItem> items, IReadOnlyList<MigrationRules> rules)
        {
            var names = new HashSet<string>(items.Select(i => i.Migration));
            return rules.Where(r => names.Contains(r.Name)).ToList();
        }

        internal static MigrationReview Review(string root, bool scenesAndPrefabs = false)
            => Review(root, MigrationRules.All, scenesAndPrefabs);

        /// <summary>
        /// Scans, and adds the manual items of the last migration that a scan no longer finds: once a
        /// file has no old name left, what remains in it looks like any other code.
        /// </summary>
        internal static MigrationReview Review(string root, IReadOnlyList<MigrationRules> rules, bool scenesAndPrefabs = false)
        {
            var scan = Scan(root, rules, scenesAndPrefabs);
            var review = new MigrationReview
            {
                Scan = scan, Last = LastResult(root), Automatic = scan.Automatic, Manual = scan.Manual,
            };
            if (review.Last != null)
            {
                var known = new HashSet<string>(review.Manual.Select(Key));
                var left = Remaining(root, review.Last).Where(item => known.Add(Key(item))).ToList();
                review.Manual.AddRange(left);
                review.Left = Places(left);
            }
            // OrderBy keeps the items of one line in the order the scan found them. List.Sort does not.
            review.Manual = review.Manual.OrderBy(i => i.Path, StringComparer.Ordinal).ThenBy(i => i.Line).ToList();
            review.Rules = RulesOf(review.Automatic.Concat(review.Manual), rules);
            return review;
        }

        private static string Key(MigrationItem item) => item.Path + ":" + item.Line + ":" + item.Summary;

        internal static MigrationScan Scan(string root, bool scenesAndPrefabs = false) => Scan(root, MigrationRules.All, scenesAndPrefabs);

        /// <summary>
        /// Reads the host's code under <paramref name="root"/> and changes nothing. It reads the project's scenes and
        /// prefabs only with <paramref name="scenesAndPrefabs"/>: that is for the moment the developer migrates.
        /// </summary>
        internal static MigrationScan Scan(string root, IReadOnlyList<MigrationRules> rules, bool scenesAndPrefabs = false)
        {
            var scan = new MigrationScan { Root = root, Rules = rules };
            var host = new HostDeclarations();
            var sources = new List<(FileMigration File, List<MigrationRules> Rules)>();
            var unmentioned = new List<string>();

            foreach (string path in HostFiles(scan, host))
            {
                byte[] bytes;
                try { bytes = File.ReadAllBytes(Path.Combine(root, path)); }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
                {
                    scan.Unreadable.Add(path);
                    continue;
                }

                byte[] searchable = Searchable(bytes);
                int[] mentions = rules.Select(r => r.Mentions(searchable)).ToArray();
                if (mentions.All(m => m == 0))
                {
                    if (path.EndsWith(".cs")) unmentioned.Add(path);
                    continue;
                }

                var source = new FileMigration { Path = path, OriginalBytes = bytes };
                if (TryDecode(bytes, out source.Original, out source.Encoding) && path.EndsWith(".cs"))
                {
                    for (int i = 0; i < rules.Count; i++)
                    {
                        if (mentions[i] == 0) continue;
                        try { rules[i].Declarations(path, source.Original, host); }
                        catch (Exception) { /* Migrate reports the file */ }
                    }
                }
                var concerned = rules.Where((r, i) => mentions[i] == 2).ToList();
                if (concerned.Count > 0) sources.Add((source, concerned));
            }

            foreach (var rule in rules) rule.ReadAssets(root, host, scenesAndPrefabs);
            scan.AssetsPending = host.PopupFieldsUnread;
            var followed = rules.Select(r => r.FollowedWords(host).ToList()).ToList();
            foreach (string path in followed.Any(w => w.Count > 0) ? unmentioned : new List<string>())
            {
                var source = new FileMigration { Path = path };
                try { source.OriginalBytes = File.ReadAllBytes(Path.Combine(root, path)); }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { continue; }
                if (!TryDecode(source.OriginalBytes, out source.Original, out source.Encoding)) continue;
                var following = rules.Where((r, i) => followed[i].Any(source.Original.Contains)).ToList();
                if (following.Count > 0) sources.Add((source, following));
            }

            foreach (var (source, concerned) in sources)
            {
                var file = Migrate(source, concerned, host);
                if (file == null) continue;
                if (file.Changed && IsLink(Path.Combine(root, file.Path)))
                    file = Untouched(source, file.Items[0].Migration,
                        "The file is a link and can belong to another project, so it was left alone. Migrate it where it lives.");
                scan.Files.Add(file);
            }
            string popup = host.LinkPopupOverride ?? scan.Files.Select(f => f.LinkPopupPrefab).FirstOrDefault(p => p != null);
            if (popup != null && scan.Files.Count > 0)
            {
                // The settings change through the editor, not as text. The item shows the slot before and after,
                // so the change is listed like the ones in code.
                scan.LinkPopup = popup;
                string settings = PopupPrefabs.SettingsAsset, name = PopupPrefabs.Name(root, popup);
                var (line, slot) = PopupPrefabs.Slot(root);
                var moved = new FileMigration { Path = settings };
                moved.Items.Add(new MigrationItem
                {
                    Path = settings, Line = line, LineAfter = line, Automatic = true, Migration = rules.First().Name,
                    Code = "Link Popup: " + slot, CodeAfter = "Link Popup: " + name,
                    Summary = host.LinkPopupOverride != null
                        ? $"Link Popup Override → Link Popup ({name}), the popup Almedia.ShowLink() opens. 2.0 opens the override only while that slot is empty."
                        : $"Link Popup → {name}, the popup your code showed. Almedia.ShowLink() opens it now.",
                });
                scan.Files.Add(moved);
            }
            scan.Files.Sort((a, b) => string.CompareOrdinal(a.Path, b.Path));
            scan.LinkedFolders.Sort(StringComparer.Ordinal);
            scan.Unreadable.Sort(StringComparer.Ordinal);
            return scan;
        }

        private static MigrationScan WithScenesAndPrefabs(MigrationScan scan)
        {
            bool bar = !Application.isBatchMode && IsProject(scan.Root);
            if (bar) EditorUtility.DisplayProgressBar("Almedia Code Migration", "Reading scenes and prefabs…", 0.5f);
            try
            {
                return Scan(scan.Root, scan.Rules, true);
            }
            finally
            {
                if (bar) EditorUtility.ClearProgressBar();
            }
        }

        /// <summary>
        /// Writes the automatic changes of a scan. All files or none: it stops before the first
        /// write when a file changed since the scan or cannot be made editable, and puts every
        /// file back when a write fails. The originals go to a folder under Library.
        /// </summary>
        internal static MigrationResult Apply(MigrationScan scan)
        {
            // The scan behind the window read no scene or prefab. The developer has started the migration: now it does.
            if (scan.AssetsPending) scan = WithScenesAndPrefabs(scan);

            var result = new MigrationResult { Time = DateTime.Now.ToString("yyyy-MM-dd HH:mm") };
            var changed = scan.Files.Where(f => f.Changed).ToList();
            bool inProject = IsProject(scan.Root), popup = scan.LinkPopup != null && inProject;
            if (changed.Count == 0 && !popup)
            {
                result.Manual = scan.Manual;
                return result;
            }

            try
            {
                foreach (var file in changed)
                {
                    if (File.ReadAllBytes(Path.Combine(scan.Root, file.Path)).SequenceEqual(file.OriginalBytes)) continue;
                    result.Error = $"{file.Path} changed since the scan. Scan again.";
                    return result;
                }
                var paths = changed.Select(f => f.Path).ToList();
                if (popup) paths.Add(PopupPrefabs.SettingsAsset);
                result.Error = MakeEditable(scan.Root, paths, inProject);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                // A file that was deleted or locked since the scan.
                result.Error = e.Message + " Scan again.";
            }
            if (result.Error != null) return result;

            string backup = BackupRoot + "/" + DateTime.Now.ToString("yyyyMMdd-HHmmss");
            var written = new List<FileMigration>();
            byte[] settings = null;
            try
            {
                foreach (var file in changed)
                    WriteFile(Path.Combine(scan.Root, backup, file.Path), file.OriginalBytes);
                foreach (var file in changed)
                {
                    written.Add(file);
                    File.WriteAllBytes(Path.Combine(scan.Root, file.Path), Encode(file));
                }
                if (popup)
                {
                    settings = File.ReadAllBytes(Path.Combine(scan.Root, AlmediaBootstrap.SettingsAssetPath()));
                    WriteFile(Path.Combine(scan.Root, backup, AlmediaBootstrap.SettingsAssetPath()), settings);
                    AssetDatabase.Refresh();
                    if (!PopupPrefabs.Assign(scan.LinkPopup))
                        throw new IOException("The Link Popup in Almedia > Settings could not be set.");
                }

                // From here the manual items describe the files as written.
                result.Manual = scan.Manual;
                foreach (var item in result.Manual)
                {
                    if (item.LineAfter > 0) item.Line = item.LineAfter;
                    if (item.CodeAfter != null) item.Code = item.CodeAfter;
                }
                var migrated = changed.SelectMany(f => f.Items).Where(i => i.Automatic).ToList();
                result.Files = changed.Select(f => f.Path).ToList();
                if (popup)
                {
                    migrated.AddRange(scan.Automatic.Where(i => i.Path == PopupPrefabs.SettingsAsset));
                    result.Files.Add(PopupPrefabs.SettingsAsset);
                }
                result.Places = Places(migrated);
                result.BackupFolder = backup;

                // Inside the try: a migration that cannot leave its record is put back as well.
                File.WriteAllText(Path.Combine(scan.Root, backup, ReportFile), Describe(scan, result));
                File.WriteAllText(Path.Combine(scan.Root, backup, ResultFile), JsonUtility.ToJson(result, true));
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                var failed = new MigrationResult { Time = result.Time, Error = e.Message };
                foreach (var file in written)
                {
                    try { File.WriteAllBytes(Path.Combine(scan.Root, file.Path), file.OriginalBytes); }
                    catch (Exception) { failed.Error = $"{e.Message} {file.Path} could not be put back: its original is in {backup}."; }
                }
                if (settings != null)
                {
                    try { File.WriteAllBytes(Path.Combine(scan.Root, AlmediaBootstrap.SettingsAssetPath()), settings); }
                    catch (Exception) { failed.Error = $"{e.Message} The settings asset could not be put back: its original is in {backup}."; }
                }
                if (inProject) AssetDatabase.Refresh();
                return failed;
            }

            if (inProject) AssetDatabase.Refresh();
            return result;
        }

        /// <summary>The latest migration of the project, or null.</summary>
        internal static MigrationResult LastResult(string root)
        {
            string folder = Path.Combine(root, BackupRoot);
            if (!Directory.Exists(folder)) return null;

            foreach (string backup in Directory.GetDirectories(folder).OrderByDescending(d => d, StringComparer.Ordinal))
            {
                string json = Path.Combine(backup, ResultFile);
                if (!File.Exists(json)) continue;
                try
                {
                    var result = JsonUtility.FromJson<MigrationResult>(File.ReadAllText(json));
                    if (result != null && result.Files != null && result.Manual != null) return result;
                }
                catch (Exception e) when (e is ArgumentException || e is IOException) { }
            }
            return null;
        }

        /// <summary>
        /// The manual items of a migration whose line of code is still in the file. An item the
        /// developer has dealt with drops out; one that moved gets its new line.
        /// </summary>
        internal static List<MigrationItem> Remaining(string root, MigrationResult result)
        {
            var files = new Dictionary<string, string[]>();
            var remaining = new List<MigrationItem>();
            foreach (var item in result.Manual)
            {
                if (!files.TryGetValue(item.Path, out var lines))
                {
                    string full = Path.Combine(root, item.Path);
                    try { lines = File.Exists(full) ? File.ReadAllLines(full) : null; }
                    catch (IOException) { lines = null; }
                    files[item.Path] = lines;
                }
                if (lines == null) continue;
                if (string.IsNullOrEmpty(item.Code))
                {
                    remaining.Add(item);
                    continue;
                }

                int nearest = -1;
                for (int k = 0; k < lines.Length; k++)
                {
                    if (lines[k].Trim() != item.Code) continue;
                    if (nearest < 0 || Math.Abs(k + 1 - item.Line) < Math.Abs(nearest + 1 - item.Line)) nearest = k;
                }
                if (nearest < 0) continue;
                item.Line = nearest + 1;
                remaining.Add(item);
            }
            return remaining;
        }

        /// <summary>
        /// Takes what a migration left for the developer off the report. A line that needs no change
        /// after a look would stay listed for good otherwise. The files and the backup stay as they are.
        /// </summary>
        internal static void MarkDone(string root, MigrationResult result)
        {
            result.Manual.Clear();
            File.WriteAllText(Path.Combine(root, result.BackupFolder, ResultFile), JsonUtility.ToJson(result, true));
        }

        internal static string Describe(MigrationScan scan, MigrationResult result)
        {
            var text = new StringBuilder();
            text.AppendLine($"[Almedia] Code migration: {result.Places} places migrated in {result.Files.Count} files, " +
                            $"{Places(result.Manual)} need manual changes.");
            foreach (var rules in RulesOf(scan.Items, scan.Rules)) text.AppendLine($"{rules.Name}: {rules.Reason}");
            if (result.BackupFolder != null) text.AppendLine($"The original files are in {result.BackupFolder}.");
            if (NotRead(scan) != "") text.AppendLine(NotRead(scan));

            if (result.Manual.Count > 0)
            {
                text.AppendLine().AppendLine("Needs manual changes:");
                foreach (var item in result.Manual)
                {
                    text.AppendLine($"  {item.Path}:{item.Line}  {item.Summary}");
                    if (!string.IsNullOrEmpty(item.Code)) text.AppendLine("      Code: " + item.Code);
                    if (!string.IsNullOrEmpty(item.Suggestion))
                        text.AppendLine("      Suggested: " + item.Suggestion.Replace("\n", "\n                 "));
                    if (!string.IsNullOrEmpty(item.Guide)) text.AppendLine($"      Guide: {GuideUrl}#{item.Guide}");
                }
            }

            var migrated = scan.Files.Where(f => result.Files.Contains(f.Path)).SelectMany(f => f.Items).Where(i => i.Automatic).ToList();
            if (migrated.Count > 0)
            {
                text.AppendLine().AppendLine("Migrated:");
                foreach (var item in migrated)
                    text.AppendLine($"  {item.Path}:{item.Line}  {item.Summary}");
            }
            return text.ToString();
        }

        /// <summary>What a scan did not read, in sentences for the developer. Empty when it read everything.</summary>
        internal static string NotRead(MigrationScan scan)
        {
            var text = new List<string>();
            if (scan.LinkedFolders.Count > 0)
                text.Add("Not read, because a link can lead outside the project: " + string.Join(", ", scan.LinkedFolders) +
                         ". Migrate the code in there where it lives.");
            if (scan.Unreadable.Count > 0)
                text.Add("Not read, because it could not be opened: " + string.Join(", ", scan.Unreadable) +
                         ". Scan again once it can be.");
            return string.Join(" ", text);
        }

        #region Files

        // Assets and the packages embedded in the project. Never the package cache, never this
        // package, and never through a link: what is behind one can belong to another project.
        private static IEnumerable<string> HostFiles(MigrationScan scan, HostDeclarations host)
        {
            string root = scan.Root;
            var pending = new Stack<string>();

            // One folder that cannot be opened, for its permissions or a path too long, must not end the scan.
            bool Try(string folder, Action step)
            {
                try
                {
                    step();
                    return true;
                }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
                {
                    scan.Unreadable.Add(folder);
                    return false;
                }
            }

            void Add(string folder) => Try(folder, () =>
            {
                if (IsLink(Path.Combine(root, folder))) scan.LinkedFolders.Add(folder);
                else pending.Push(folder);
            });

            if (Directory.Exists(Path.Combine(root, "Assets"))) Add("Assets");
            string packages = Path.Combine(root, "Packages");
            if (Directory.Exists(packages))
                Try("Packages", () =>
                {
                    if (IsLink(packages))
                    {
                        scan.LinkedFolders.Add("Packages");
                        return;
                    }
                    foreach (string folder in Directory.GetDirectories(packages))
                    {
                        string name = "Packages/" + Path.GetFileName(folder), manifest = Path.Combine(folder, "package.json");
                        Try(name, () =>
                        {
                            if (File.Exists(manifest) && !OwnPackage.IsMatch(File.ReadAllText(manifest))) Add(name);
                        });
                    }
                });

            while (pending.Count > 0)
            {
                string folder = pending.Pop(), full = Path.Combine(root, folder);
                string[] files = null, folders = null;
                if (!Try(folder, () =>
                    {
                        files = Directory.GetFiles(full);
                        folders = Directory.GetDirectories(full);
                    })) continue;

                foreach (string file in files)
                {
                    string name = Path.GetFileName(file);
                    if (name.EndsWith(".asmdef") || name.EndsWith(".asmref")) host.AssemblyFolders.Add(folder);
                    if (name.EndsWith(".cs") || name.EndsWith(".asmdef") || name == "link.xml")
                        yield return folder + "/" + name;
                }
                foreach (string sub in folders)
                {
                    string name = Path.GetFileName(sub);
                    if (name.StartsWith(".") || name.EndsWith("~")) continue; // Unity ignores these folders
                    Add(folder + "/" + name);
                }
            }
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct FindData // WIN32_FIND_DATAW
        {
            public uint Attributes;
            public System.Runtime.InteropServices.ComTypes.FILETIME Created, Accessed, Written;
            public uint SizeHigh, SizeLow, ReparseTag, Reserved;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string Name;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 14)] public string ShortName;
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr FindFirstFileW(string path, out FindData data);

        [DllImport("kernel32.dll")]
        private static extern bool FindClose(IntPtr handle);

        // A symlink or a junction. Windows marks other folders as reparse points too, such as the
        // ones OneDrive syncs. Those are the project's own, and only the tag tells them apart.
        private static bool IsLink(string path)
        {
            if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) == 0) return false;
            if (Application.platform != RuntimePlatform.WindowsEditor) return true;

            const uint nameSurrogate = 0x20000000; // set in the tag of every reparse point that stands for another path
            IntPtr handle = FindFirstFileW(path, out var data);
            if (handle == new IntPtr(-1)) return true;
            FindClose(handle);
            return (data.ReparseTag & nameSurrogate) != 0;
        }

        // The rule sets look for ASCII words in the bytes. UTF-16 text is searched as UTF-8.
        private static byte[] Searchable(byte[] bytes)
        {
            bool utf16 = bytes.Length >= 2 && (bytes[0] == 0xFF && bytes[1] == 0xFE || bytes[0] == 0xFE && bytes[1] == 0xFF);
            return utf16 && TryDecode(bytes, out string text, out _) ? Encoding.UTF8.GetBytes(text) : bytes;
        }

        // The file goes to the first rule set that has something to say about it. Null: none has.
        private static FileMigration Migrate(FileMigration source, List<MigrationRules> concerned, HostDeclarations host)
        {
            if (source.Original == null)
                return Untouched(source, concerned[0].Name, "The file is not UTF-8 or UTF-16 and was left alone. Migrate it by hand.");

            foreach (var rules in concerned)
            {
                FileMigration file;
                try
                {
                    file = rules.Migrate(source.Path, source.Original, host);
                }
                catch (Exception)
                {
                    // Whatever the rules tripped over, the file stays as it is and the developer hears about it.
                    return Untouched(source, rules.Name, "The file could not be read safely and was left alone. Migrate it by hand.");
                }
                if (file == null || file.Items.Count == 0) continue;

                file.OriginalBytes = source.OriginalBytes;
                file.Encoding = source.Encoding;
                foreach (var item in file.Items) item.Migration = rules.Name;
                return file;
            }
            return null;
        }

        private static FileMigration Untouched(FileMigration source, string migration, string summary)
        {
            string text = source.Original ?? "";
            var file = new FileMigration
            {
                Path = source.Path, Original = text, Migrated = text, OriginalBytes = source.OriginalBytes, Encoding = source.Encoding,
            };
            file.Items.Add(new MigrationItem
            {
                Path = source.Path, Line = 1, LineAfter = 1, Summary = summary, Guide = "migrate-the-code", Migration = migration,
            });
            return file;
        }

        private static bool TryDecode(byte[] bytes, out string text, out Encoding encoding)
        {
            int skip = 0;
            if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF)
            {
                encoding = new UTF8Encoding(true, true);
                skip = 3;
            }
            else if (bytes.Length >= 2 && bytes[0] == 0xFF && bytes[1] == 0xFE)
            {
                encoding = new UnicodeEncoding(false, true, true);
                skip = 2;
            }
            else if (bytes.Length >= 2 && bytes[0] == 0xFE && bytes[1] == 0xFF)
            {
                encoding = new UnicodeEncoding(true, true, true);
                skip = 2;
            }
            else encoding = new UTF8Encoding(false, true);

            try
            {
                text = encoding.GetString(bytes, skip, bytes.Length - skip);
                return true;
            }
            catch (ArgumentException) // a byte sequence the encoding does not have
            {
                text = null;
                return false;
            }
        }

        private static byte[] Encode(FileMigration file)
        {
            byte[] preamble = file.Encoding.GetPreamble();
            byte[] body = file.Encoding.GetBytes(file.Migrated);
            var bytes = new byte[preamble.Length + body.Length];
            preamble.CopyTo(bytes, 0);
            body.CopyTo(bytes, preamble.Length);
            return bytes;
        }

        private static void WriteFile(string path, byte[] bytes)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllBytes(path, bytes);
        }

        private static bool IsProject(string root)
            => Path.GetFullPath(root).TrimEnd('/', '\\') == Path.GetFullPath(ProjectRoot).TrimEnd('/', '\\');

        // Returns an error, or null.
        private static string MakeEditable(string root, List<string> paths, bool inProject)
        {
            var locked = new List<string>();
            if (inProject && paths.Count > 0 && !AssetDatabase.MakeEditable(paths.ToArray(), null, locked))
                return "Version control did not make these files editable: " + string.Join(", ", locked);

            var readOnly = paths.Where(p => (File.GetAttributes(Path.Combine(root, p)) & FileAttributes.ReadOnly) != 0).ToList();
            return readOnly.Count > 0 ? "These files are read-only: " + string.Join(", ", readOnly) : null;
        }

        private static void Log(string message)
            => Debug.LogFormat(LogType.Log, LogOption.NoStacktrace, null, "{0}", message);

        #endregion
    }
}
