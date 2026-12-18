using System;
using System.Collections.Generic;
using System.Text;

namespace AlmediaSDK.Editor
{
    [Serializable]
    internal sealed class MigrationItem
    {
        public string Path;
        public int Line;
        public bool Automatic;
        public string Summary;
        public string Suggestion;
        public string Guide;
        public string Code;      // the line as it is
        public string CodeAfter; // the same line once the automatic changes are written
        public int LineAfter;
        public string Migration; // the name of the rule set it comes from
        [NonSerialized] public int Position;
    }

    internal sealed class FileMigration
    {
        public string Path;
        public string Original;
        public string Migrated;
        public byte[] OriginalBytes;
        public Encoding Encoding;
        public string LinkPopupPrefab;
        public readonly List<MigrationItem> Items = new List<MigrationItem>();

        public bool Changed => Migrated != Original;
    }

    /// <summary>Names the project declares itself. A rule set cannot tell them from the SDK's.</summary>
    internal sealed class HostDeclarations
    {
        public readonly HashSet<string> Namespaces = new HashSet<string>();
        public readonly HashSet<string> Types = new HashSet<string>();
        public readonly HashSet<string> Members = new HashSet<string>(); // only the names a rule set asks about
        public readonly HashSet<string> StatusMembers = new HashSet<string>();
        public readonly HashSet<string> OtherMembers = new HashSet<string>();
        public readonly HashSet<string> StatusEvents = new HashSet<string>();
        public readonly HashSet<string> StatusOwners = new HashSet<string>();
        public readonly Dictionary<string, string> PopupFields = new Dictionary<string, string>();
        public readonly Dictionary<string, string> PopupPrefabs = new Dictionary<string, string>();
        public string LinkPopupOverride;
        public bool PopupFieldsUnread; // a popup field whose scenes and prefabs are read only once the developer migrates

        /// <summary>Folders that hold an .asmdef or an .asmref.</summary>
        public readonly HashSet<string> AssemblyFolders = new HashSet<string>();

        private readonly Dictionary<string, List<string>> _namespaceFiles = new Dictionary<string, List<string>>();

        public void AddNamespace(string name, string path)
        {
            Namespaces.Add(name);
            if (!_namespaceFiles.TryGetValue(name, out var files)) _namespaceFiles[name] = files = new List<string>();
            files.Add(path);
        }

        /// <summary>
        /// Whether code in a file can use the project's own types of a namespace. The one case a path
        /// settles is no: the file is in an assembly definition and the namespace is declared only
        /// outside of them. Unity gives such an assembly no reference to Assembly-CSharp.
        /// </summary>
        public bool Reaches(string path, string ns)
        {
            if (!Namespaces.Contains(ns)) return false;
            if (!_namespaceFiles.TryGetValue(ns, out var files) || !InAssemblyDefinition(path)) return true;
            return files.Exists(InAssemblyDefinition);
        }

        private bool InAssemblyDefinition(string path)
        {
            for (int slash = path.LastIndexOf('/'); slash > 0; slash = path.LastIndexOf('/', slash - 1))
                if (AssemblyFolders.Contains(path.Substring(0, slash))) return true;
            return false;
        }
    }

    /// <summary>
    /// The rules of one migration: its name, the files that concern it and what it does to them.
    /// The tool runs the rule sets in <see cref="All"/>. A new migration is a new rule set in that
    /// list: the scan, the backup and the report are shared.
    /// </summary>
    internal abstract class MigrationRules
    {
        // Oldest migration first. A file goes to the first rule set that has something to say about
        // it. The next one sees the file once that is done: its rules expect the code the earlier
        // migration leaves behind.
        internal static readonly MigrationRules[] All = { new LinkToAlmediaRules() };

        private List<(byte[] Word, bool Api)>[] _wordsByFirstByte;

        /// <summary>Shown with its places in the report, for example "AlmediaLink to Almedia".</summary>
        public abstract string Name { get; }

        /// <summary>One sentence that tells the developer why their code has to change.</summary>
        public abstract string Reason { get; }

        /// <summary>A file with none of these words is not given to the rules. ASCII only.</summary>
        protected abstract string[] ApiWords { get; }

        /// <summary>
        /// A file with only these words is read for what it declares, such as a type the project
        /// named like one of the SDK's. ASCII only.
        /// </summary>
        protected virtual string[] SharedWords => Array.Empty<string>();

        public virtual IEnumerable<string> FollowedWords(HostDeclarations host) => Array.Empty<string>();

        public virtual void ReadAssets(string root, HostDeclarations host, bool scenesAndPrefabs)
        {
        }

        /// <summary>Adds the names a .cs file declares that the rules must not take for the SDK's.</summary>
        public virtual void Declarations(string path, string source, HostDeclarations into)
        {
        }

        /// <summary>
        /// Migrates one file: a .cs file, an .asmdef or a link.xml. The result lists what changes
        /// and what is left to the developer. Null or no items: nothing to say about the file.
        /// </summary>
        public abstract FileMigration Migrate(string path, string source, HostDeclarations host);

        /// <summary>2: the bytes hold an API word. 1: only a shared word. 0: neither.</summary>
        public int Mentions(byte[] bytes)
        {
            var index = _wordsByFirstByte ?? (_wordsByFirstByte = IndexWords());
            int found = 0;
            for (int i = 0; i < bytes.Length; i++)
            {
                var words = index[bytes[i]];
                if (words == null) continue;
                foreach (var (word, api) in words)
                {
                    if (i + word.Length > bytes.Length) continue;
                    int k = 1;
                    while (k < word.Length && bytes[i + k] == word[k]) k++;
                    if (k < word.Length) continue;
                    if (api) return 2;
                    found = 1;
                }
            }
            return found;
        }

        private List<(byte[], bool)>[] IndexWords()
        {
            var index = new List<(byte[], bool)>[256];
            void Add(string word, bool api)
            {
                byte[] bytes = Encoding.ASCII.GetBytes(word);
                (index[bytes[0]] ?? (index[bytes[0]] = new List<(byte[], bool)>())).Add((bytes, api));
            }
            foreach (string word in ApiWords) Add(word, true);
            foreach (string word in SharedWords) Add(word, false);
            return index;
        }
    }
}
