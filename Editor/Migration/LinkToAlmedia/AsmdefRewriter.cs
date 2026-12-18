using System;
using System.Collections.Generic;
using System.Linq;

namespace AlmediaSDK.Editor
{
    /// <summary>
    /// Points the references of an assembly definition at AlmediaSDK. Only the entries of the
    /// "references" array that name AlmediaLink change; the rest of the file keeps its bytes.
    /// </summary>
    internal static class AsmdefRewriter
    {
        private const string OldRuntimeGuid = "GUID:80c0dae00df099e41bebdfdaf1603f3f";
        private const string RuntimeGuid = "GUID:f81ee22f9986b1d46b4a0692cb1dbd86";
        private const string EditorGuid = "GUID:30ca33f267b4eff4b9a0a998758e7a81"; // unchanged by the rename

        public static FileMigration Migrate(string path, string json)
        {
            var file = new FileMigration { Path = path, Original = json, Migrated = json };

            int key = json.IndexOf("\"references\"", StringComparison.Ordinal);
            int open = key < 0 ? -1 : json.IndexOf('[', key);
            int close = open < 0 ? -1 : json.IndexOf(']', open);
            if (close < 0) return file;

            var entries = new List<(int Start, int End, string Value)>();
            for (int i = open + 1; i < close; i++)
            {
                if (json[i] != '"') continue;
                int end = json.IndexOf('"', i + 1);
                if (end < 0 || end > close) return file;
                entries.Add((i, end + 1, json.Substring(i + 1, end - i - 1)));
                i = end;
            }

            var present = new HashSet<string>(entries.Where(e => Target(e.Value) == null).Select(e => Assembly(e.Value)));
            var kept = new List<string>();
            bool changed = false, removed = false;
            foreach (var entry in entries)
            {
                string target = Target(entry.Value);
                if (target == null)
                {
                    kept.Add(entry.Value);
                    continue;
                }

                changed = true;
                int line = 1 + json.Take(entry.Start).Count(c => c == '\n');
                if (present.Add(Assembly(target)))
                {
                    kept.Add(target);
                    file.Items.Add(Item(path, line, $"Reference {entry.Value} → {target}", entry.Value, target));
                }
                else
                {
                    removed = true;
                    file.Items.Add(Item(path, line, $"Reference {entry.Value} removed: the assembly is already referenced", entry.Value, null));
                }
            }
            if (!changed) return file;

            if (!removed)
            {
                // Same entries, new values: replace in place, last first.
                string result = json;
                for (int k = entries.Count - 1; k >= 0; k--)
                    result = result.Substring(0, entries[k].Start) + "\"" + kept[k] + "\"" + result.Substring(entries[k].End);
                file.Migrated = result;
                return file;
            }

            string lead = json.Substring(open + 1, entries[0].Start - open - 1);
            string tail = json.Substring(entries[entries.Count - 1].End, close - entries[entries.Count - 1].End);
            string separator = "," + (lead.Contains("\n") ? lead : " ");
            string body = kept.Count == 0 ? "" : lead + string.Join(separator, kept.Select(v => "\"" + v + "\"")) + tail;
            file.Migrated = json.Substring(0, open + 1) + body + json.Substring(close);
            return file;
        }

        private static string Target(string reference)
        {
            switch (reference)
            {
                case "AlmediaLink": return "AlmediaSDK";
                case OldRuntimeGuid: return RuntimeGuid;
                case "AlmediaLink.Editor": return "AlmediaSDK.Editor";
                default: return null;
            }
        }

        // A name and a GUID can reference the same assembly.
        private static string Assembly(string reference)
        {
            switch (reference)
            {
                case "AlmediaSDK":
                case RuntimeGuid: return "runtime";
                case "AlmediaSDK.Editor":
                case EditorGuid: return "editor";
                default: return reference;
            }
        }

        private static MigrationItem Item(string path, int line, string summary, string before, string after)
            => new MigrationItem
            {
                Path = path, Line = line, LineAfter = line, Automatic = true, Summary = summary,
                Code = "\"" + before + "\"", CodeAfter = after == null ? "" : "\"" + after + "\"",
            };
    }
}
