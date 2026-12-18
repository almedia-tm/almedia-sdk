using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using AlmediaSDK.UI;

namespace AlmediaSDK.Editor
{
    internal static class PopupPrefabs
    {
        internal const string BundledPopup = "81608c9266bd316458e505fd550024e9";
        internal const string SettingsAsset = "Assets/Almedia/Resources/AlmediaSettings.asset";
        private const string LegacySettingsAsset = "Assets/AlmediaLink/Resources/AlmediaLinkSettings.asset";
        private const string Overridden = "overridden";

        private static readonly Regex GuidLine = new Regex(@"^guid: ([0-9a-f]{32})", RegexOptions.Multiline);
        private static readonly Regex Script = new Regex(@"m_Script: \{fileID: 11500000, guid: ([0-9a-f]{32})");
        private static readonly Regex SourcePrefab = new Regex(@"m_SourcePrefab: \{fileID: 100100000, guid: ([0-9a-f]{32})");

        public static void Resolve(string root, HostDeclarations host, bool scenesAndPrefabs)
        {
            string settings = Read(SettingsPath(root));
            string slot = Reference(settings, "_linkPopupPrefab"), legacy = Reference(settings, "_linkPopupOverride");
            if (slot != null && slot != BundledPopup) return;
            if (legacy != null && slot == BundledPopup) host.LinkPopupOverride = legacy;
            if (host.PopupFields.Count == 0) return;

            // Reading every scene and prefab takes seconds in a large project. The editor that starts and the window
            // that opens must not cost that: it waits until the developer migrates.
            if (!scenesAndPrefabs)
            {
                host.PopupFieldsUnread = true;
                return;
            }

            var fieldsOfScript = new Dictionary<string, List<string>>();
            foreach (var field in host.PopupFields)
                if (MetaGuid(Path.Combine(root, field.Value + ".meta")) is string script)
                {
                    if (!fieldsOfScript.TryGetValue(script, out var fields)) fieldsOfScript[script] = fields = new List<string>();
                    fields.Add(field.Key);
                }
            if (fieldsOfScript.Count == 0) return;

            var prefabs = new Dictionary<string, string>();
            var values = new Dictionary<string, HashSet<string>>();
            foreach (string file in Files(Path.Combine(root, "Assets")))
            {
                if (file.EndsWith(".prefab.meta", StringComparison.Ordinal))
                {
                    if (MetaGuid(file) is string guid) prefabs[guid] = file.Substring(0, file.Length - ".meta".Length);
                    continue;
                }
                if (!file.EndsWith(".unity", StringComparison.Ordinal) && !file.EndsWith(".prefab", StringComparison.Ordinal)) continue;

                string text = Read(file);
                // An instance of a prefab stores a field it overrides by its path, away from the script: a second
                // value of the field, which may be another popup.
                foreach (string key in fieldsOfScript.Values.SelectMany(f => f))
                    if (text.Contains("propertyPath: " + key.Substring(key.LastIndexOf('.') + 1) + "\n"))
                    {
                        if (!values.TryGetValue(key, out var set)) values[key] = set = new HashSet<string>();
                        set.Add(Overridden);
                    }

                foreach (string document in text.Split(new[] { "\n--- " }, StringSplitOptions.None))
                {
                    var script = Script.Match(document);
                    if (!script.Success || !fieldsOfScript.TryGetValue(script.Groups[1].Value, out var fields)) continue;
                    foreach (string key in fields)
                    {
                        string name = key.Substring(key.LastIndexOf('.') + 1);
                        var value = new Regex("\n  " + Regex.Escape(name) + @": \{fileID: (-?\d+)(?:, guid: ([0-9a-f]{32}))?").Match(document);
                        if (!value.Success || value.Groups[1].Value == "0") continue;
                        if (!values.TryGetValue(key, out var set)) values[key] = set = new HashSet<string>();
                        set.Add(value.Groups[2].Success ? value.Groups[2].Value : "");
                    }
                }
            }

            var resolved = values.Where(v => v.Value.Count == 1 && IsLinkPopup(v.Value.Single(), prefabs, 0))
                .ToDictionary(v => v.Key, v => v.Value.Single());
            if (resolved.Count == 0 || resolved.Values.Distinct().Count() > 1 || resolved.Count < values.Count) return;
            if (legacy != null && resolved.Values.First() != legacy) return;
            foreach (var pair in resolved) host.PopupPrefabs[pair.Key] = pair.Value;
        }

        /// <summary>The line of the Link Popup slot in the settings asset, and what it holds.</summary>
        public static (int Line, string Popup) Slot(string root)
        {
            string settings = Read(SettingsPath(root));
            int at = settings.IndexOf("\n  _linkPopupPrefab:", StringComparison.Ordinal);
            string slot = Reference(settings, "_linkPopupPrefab");
            return (at < 0 ? 0 : settings.Take(at + 1).Count(c => c == '\n') + 1, slot == null ? "none" : Name(root, slot));
        }

        /// <summary>A popup prefab as the developer knows it: its path in the project.</summary>
        public static string Name(string root, string guid)
        {
            if (guid == BundledPopup) return "the bundled LinkPopup";
            foreach (string file in Files(Path.Combine(root, "Assets")))
                if (file.EndsWith(".prefab.meta", StringComparison.Ordinal) && MetaGuid(file) == guid)
                    return Path.GetRelativePath(root, file.Substring(0, file.Length - ".meta".Length)).Replace('\\', '/');
            return guid;
        }

        public static bool Assign(string guid)
        {
            var settings = AssetDatabase.LoadAssetAtPath<AlmediaSettings>(AlmediaBootstrap.SettingsAssetPath());
            var popup = AssetDatabase.LoadAssetAtPath<AlmediaLinkPopupController>(AssetDatabase.GUIDToAssetPath(guid));
            if (settings == null || popup == null) return false;

            var serialized = new SerializedObject(settings);
            serialized.FindProperty("_linkPopupPrefab").objectReferenceValue = popup;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssetIfDirty(settings);
            return true;
        }

        private static string SettingsPath(string root)
        {
            string path = Path.Combine(root, SettingsAsset);
            return File.Exists(path) ? path : Path.Combine(root, LegacySettingsAsset);
        }

        private static string Reference(string asset, string field)
        {
            var value = new Regex("\n  " + field + @": \{fileID: (-?\d+)(?:, guid: ([0-9a-f]{32}))?").Match(asset);
            return !value.Success || value.Groups[1].Value == "0" || !value.Groups[2].Success ? null : value.Groups[2].Value;
        }

        private static bool IsLinkPopup(string guid, Dictionary<string, string> prefabs, int depth)
        {
            if (guid == BundledPopup) return true;
            if (depth > 8 || !prefabs.TryGetValue(guid, out var path)) return false;
            foreach (string document in Read(path).Split(new[] { "\n--- " }, StringSplitOptions.None))
            {
                if (!document.Contains("PrefabInstance:") || !document.Contains("m_TransformParent: {fileID: 0}")) continue;
                var source = SourcePrefab.Match(document);
                return source.Success && IsLinkPopup(source.Groups[1].Value, prefabs, depth + 1);
            }
            return false;
        }

        private static string MetaGuid(string meta)
        {
            if (!File.Exists(meta)) return null;
            var match = GuidLine.Match(Read(meta));
            return match.Success ? match.Groups[1].Value : null;
        }

        private static IEnumerable<string> Files(string folder)
        {
            if (!Directory.Exists(folder)) return Enumerable.Empty<string>();
            try { return Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories).Select(f => f.Replace('\\', '/')).ToList(); }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { return Enumerable.Empty<string>(); }
        }

        private static string Read(string path)
        {
            try { return File.ReadAllText(path).Replace("\r\n", "\n"); }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { return ""; }
        }
    }
}
