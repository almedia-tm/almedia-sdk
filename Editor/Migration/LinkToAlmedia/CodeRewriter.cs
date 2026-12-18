using System;
using System.Collections.Generic;
using System.Text;

namespace AlmediaSDK.Editor
{
    /// <summary>
    /// Moves one C# file from the AlmediaLink API to Almedia. It changes only what the file
    /// itself proves: an edit needs an exact token match, and names other code could own are
    /// touched only in a file that references AlmediaLink. Everything else becomes a manual
    /// item. A compile error the developer sees beats a wrong edit that compiles.
    /// </summary>
    internal sealed class CodeRewriter
    {
        private static readonly Dictionary<string, string> Namespaces = new Dictionary<string, string>
        {
            { "AlmediaLink", "AlmediaSDK" },
            { "AlmediaLink.Models", "AlmediaSDK" },
            { "AlmediaLink.UI", "AlmediaSDK.UI" },
            { "AlmediaLink.Tools", "AlmediaSDK.Tools" },
            { "AlmediaLink.Editor", "AlmediaSDK.Editor" },
            { "AlmediaLink.Editor.Testing", "AlmediaSDK.Editor.Testing" },
        };

        private static readonly Dictionary<string, string> Renames = new Dictionary<string, string>
        {
            { "AlmediaLinkSDK", "Almedia" },
            { "AlmediaLinkConfig", "AlmediaConfig" },
            { "AlmediaLinkSettings", "AlmediaSettings" },
            { "AlmediaLinkEditorMock", "AlmediaEditorMock" },
            { "AlmediaLinkSettingsEditor", "AlmediaSettingsEditor" },
            { "AlmediaLinkSettingsInspector", "AlmediaSettingsInspector" },
            { "AlmediaLinkBuildPostProcessor", "AlmediaBuildPostProcessor" },
            { "MockInGameReward", "AlmediaInGameReward" },
            { "PlacementType", "AlmediaPlacementType" },
            { "InAppScreenResult", "AlmediaInAppScreenResult" },
        };

        // Names no other code is likely to own. One of them puts a file in scope.
        private static readonly HashSet<string> Distinctive = new HashSet<string>
        {
            "AlmediaLinkSDK", "AlmediaLinkConfig", "AlmediaLinkSettings", "AlmediaLinkEditorMock",
            "AlmediaLinkSettingsEditor", "AlmediaLinkSettingsInspector", "AlmediaLinkBuildPostProcessor",
            "MockInGameReward", "MockNotification", "InAppScreenResultType", "AlmediaScreenAvailability",
        };

        // Old names a game is likely to use for something of its own. Both lived in AlmediaLink.Models.
        private static readonly HashSet<string> PlainNames = new HashSet<string> { "PlacementType", "InAppScreenResult" };

        // In AlmediaLink.Editor.Testing before, in AlmediaSDK now.
        private static readonly HashSet<string> MovedTypes = new HashSet<string> { "MockNotification", "MockInGameReward" };

        // The public types of the AlmediaLink namespaces, 1.0 to 1.3.
        private static readonly HashSet<string> KnownTypes = new HashSet<string>
        {
            "AlmediaLinkSDK", "AlmediaLinkConfig", "AlmediaLinkSettings", "AlmediaLinkEditorMock",
            "AlmediaLinkSettingsEditor", "AlmediaLinkSettingsInspector", "AlmediaLinkBuildPostProcessor",
            "MockInGameReward", "MockNotification", "PlacementType", "InAppScreenResult",
            "InAppScreenResultType", "AlmediaScreenAvailability", "AlmediaLogLevel", "AlmediaBalanceChange",
            "AlmediaErrorCode", "AlmediaError", "AlmediaFeature", "AlmediaInGameRewardGrant",
            "AlmediaInGameReward", "AlmediaMoney", "AlmediaNotAvailableReason", "AlmediaNotification",
            "AlmediaProgress", "AlmediaRewardPoints", "AlmediaScreen", "AlmediaStatus", "AlmediaTask",
            "AlmediaTaskKind", "AlmediaTaskProgress", "AlmediaCompletedTask", "AlmediaTaskCompletion",
            "AlmediaLinkSource", "AlmediaLinkSourceKind", "AlmediaLinkPopupController", "StatusExtensions",
            "RoundedImage", "UIGradient", "ATTPrePromptController", "ActivityOverlayController",
            "LinkButtonController", "LinkPopupController", "NotificationCardController",
            "NotificationRowView", "NotificationIconMap", "PopupAnimator", "NativeLogResponse",
        };

        // Bundled UI types with a member that changed. Whose member a call is on shows only where the file names the type.
        private static readonly HashSet<string> MemberOwners = new HashSet<string> { "NotificationCardController", "NotificationRowView" };

        // Enums in AlmediaLink, classes in AlmediaSDK.
        private static readonly HashSet<string> OldEnums = new HashSet<string>
        {
            "AlmediaStatus", "AlmediaNotAvailableReason", "AlmediaErrorCode", "AlmediaScreen",
            "AlmediaLogLevel", "PlacementType",
        };

        // What default was for each old enum: its first value. For the class it is null.
        // The members of each old enum in the order of their numbers, which start at 0.
        private static readonly Dictionary<string, string[]> Numbered = new Dictionary<string, string[]>
        {
            { "AlmediaStatus", new[] { "NotInitialized", "Eligible", "Linked", "NotAvailable", "Blocked", "Disabled" } },
            { "AlmediaNotAvailableReason", new[] { "Unknown", "Holdout", "Disabled" } },
            {
                "AlmediaErrorCode", new[]
                {
                    "Unknown", "InvalidConfiguration", "NetworkFailure", "ServerError", "RateLimited", "Disabled", "LinkingFailed",
                    "InvalidState", "Unexpected",
                }
            },
            { "AlmediaScreen", new[] { "Linking", "RewardHub", "Offer" } },
            { "AlmediaLogLevel", new[] { "Verbose", "Debug", "Info", "Warning", "Error" } },
            { "PlacementType", new[] { "Popup", "RewardHub", "Banner" } },
        };

        private static readonly Dictionary<string, string> FirstValues = new Dictionary<string, string>
        {
            { "AlmediaStatus", "NotInitialized" }, { "AlmediaNotAvailableReason", "Unknown" },
            { "AlmediaErrorCode", "Unknown" }, { "AlmediaScreen", "Linking" }, { "AlmediaLogLevel", "Verbose" },
            { "PlacementType", "Popup" },
        };

        // Mock methods whose first argument was an enum. They throw on null.
        private static readonly Dictionary<string, string> MockEnums = new Dictionary<string, string>
        {
            { "EmitError", "AlmediaErrorCode" }, { "EmitNativeLog", "AlmediaLogLevel" },
            { "EmitScreenPresented", "AlmediaScreen" }, { "EmitScreenDismissed", "AlmediaScreen" },
        };

        // Calls that compare what they are given, and whether equal is what they look for.
        private static readonly Dictionary<string, bool> EqualityCalls = new Dictionary<string, bool>
        {
            { "AreEqual", true }, { "AreNotEqual", false }, { "EqualTo", true }, { "Equals", true }, { "Contains", true },
        };

        private static readonly HashSet<string> Statuses = new HashSet<string>
        {
            "NotInitialized", "Eligible", "Linked", "NotAvailable", "Blocked", "Disabled",
        };

        private static readonly HashSet<string> ScreenResults = new HashSet<string>
        {
            "Completed", "Cancelled", "Failed",
        };

        private static readonly Dictionary<string, string> RemovedTypes = new Dictionary<string, string>
        {
            { "PopupAnimator", "PopupAnimator is gone. The link popup animates itself." },
            { "NotificationIconMap", "NotificationIconMap was removed in 1.2.0. Delete its use and the leftover asset." },
            { "ATTPrePromptController", "ATTPrePromptController is gone. Delete its use." },
            { "AlmediaScreenAvailability", "AlmediaScreenAvailability is gone. Its flags are on every AlmediaStatus." },
            { "InAppScreenResultType", "InAppScreenResultType is gone. Test the result with a type pattern." },
            { "StatusExtensions", "StatusExtensions is gone." },
            { "NativeLogResponse", "NativeLogResponse is internal now. Delete its use." },
        };

        private static readonly Dictionary<string, string> RemovedMembers = new Dictionary<string, string>
        {
            { "CanRunConsentFlow", "CanRunConsentFlow was removed in 1.1.0. Delete it." },
            { "EmitShowATTPrePrompt", "EmitShowATTPrePrompt is gone. Delete the call." },
        };

        private static readonly HashSet<string> RemovedSettings = new HashSet<string>
        {
            "PopupTitle", "Benefit1Title", "Benefit1Description", "Benefit2Title", "Benefit2Description",
            "CtaButtonText", "PopupBackgroundColor", "CtaButtonColor", "CtaButtonTextColor",
            "LinkPopupOverride", "NotificationCardOverride", "ActivityOverlayOverride", "AttPrePromptOverride",
            "AttBackgroundColor", "AttButtonTextColor", "AttContinueButtonText", "AttControlBody",
            "AttControlTitle", "AttPrimaryButtonColor", "AttPromptTitle", "AttRewardAmount", "AttWhyBody",
            "AttWhyTitle",
        };

        // Members of the entry point that stay a compile error after the type is renamed.
        private static readonly HashSet<string> EntryLeftovers = new HashSet<string>
        {
            "Engage", "ScreenAvailability", "NotAvailableReason", "OnScreenAvailabilityChanged", "CurrentStatus",
        };

        private static readonly HashSet<string> Keywords = new HashSet<string>
        {
            "return", "new", "is", "as", "in", "out", "ref", "params", "typeof", "default", "case", "public",
            "private", "protected", "internal", "static", "readonly", "const", "virtual", "override",
            "abstract", "sealed", "async", "await", "throw", "yield", "using", "else", "do", "event",
            "unsafe", "volatile", "extern", "partial", "this", "not", "and", "or", "when", "goto", "if",
            "while", "for", "foreach", "switch", "lock", "try", "catch", "finally", "class", "struct",
            "interface", "enum", "namespace", "delegate", "operator", "explicit", "implicit",
        };

        private sealed class Edit
        {
            public int Start;
            public int Length;
            public string Text;
            public int Order;
        }

        private sealed class UsingDirective
        {
            public int First;
            public int Last;
            public int Branch;
            public int Block = -1; // the '{' of the namespace block it is in, -1 at file level
            public string Namespace;
            public string Old;
            public Edit Mapping;
            public MigrationItem Item;
        }

        private sealed class SwitchScope
        {
            public int ExprStart;
            public int ExprEnd;
            public int Open;
            public int Depth;
            public bool TypeDropped;
            public bool Split; // #if branches choose between switch headers
        }

        private readonly string _path;
        private readonly string _s;
        private readonly List<CodeToken> _t;
        private readonly HostDeclarations _host;
        private readonly bool _unbalanced;
        private readonly int _suspectLine;
        private readonly bool[] _done;
        private readonly bool[] _qualified;  // a type written with its AlmediaLink namespace
        private readonly int[] _chainStart;  // where that namespace starts
        private readonly List<Edit> _edits = new List<Edit>();
        private readonly List<MigrationItem> _items = new List<MigrationItem>();
        private readonly List<UsingDirective> _usings = new List<UsingDirective>();
        private readonly List<string> _neededUsings = new List<string>();
        private readonly Stack<SwitchScope> _switches = new Stack<SwitchScope>();
        private readonly HashSet<string> _declared = new HashSet<string>();
        private readonly HashSet<string> _reported = new HashSet<string>();
        // Variables that hold a link popup or a NativeLogResponse, each with the tokens it is in sight for.
        // The same name is something else in the next method.
        private readonly List<(string Name, int First, int Last, bool Popup)> _held = new List<(string, int, int, bool)>();
        private readonly HashSet<string> _popupMethods = new HashSet<string>(); // declared to return a LinkPopupController
        private readonly HashSet<string> _memberOwners = new HashSet<string>(); // the MemberOwners this file names
        private readonly HashSet<string> _results = new HashSet<string>();       // declared as InAppScreenResult
        private readonly HashSet<string> _likelyResults = new HashSet<string>(); // used like one
        private readonly Dictionary<string, string> _valueVariables = new Dictionary<string, string>(); // name, old enum
        private readonly HashSet<int> _typedTokens = new HashSet<int>(); // where a result or one of those is declared
        private readonly HashSet<string> _otherVariables = new HashSet<string>();
        private readonly List<(string Name, int First, int Last)> _settings = new List<(string, int, int)>();
        private readonly HashSet<string> _resultKinds = new HashSet<string>(); // declared as InAppScreenResultType
        private readonly List<(string Name, int First, int Last)> _nullables = new List<(string, int, int)>();
        private readonly HashSet<int> _kept = new HashSet<int>(); // types a rule reported and left under their old name
        private readonly Stack<int> _blocks = new Stack<int>();
        private bool _importsModels;
        private bool _importsTools;
        private bool _usesResults;
        private bool _usesNotifications;
        private bool _usesNUnit;
        private bool _typelessNew;
        private bool _inScope;
        private bool _nested;
        private bool _usesSdkTypes;
        private bool _usesSettings;
        private bool _printsStatus;
        private string _sdk = "";
        private int _depth;
        private string _entry;
        private string _linkPopupPrefab;
        private string _unreadField;

        private CodeRewriter(string path, string source, HostDeclarations host)
        {
            _path = path;
            _s = source;
            _host = host ?? new HostDeclarations();
            _t = CodeLexer.Lex(source, out _unbalanced, out _suspectLine);
            _done = new bool[_t.Count];
            _qualified = new bool[_t.Count];
            _chainStart = new int[_t.Count];
        }

        public static FileMigration Migrate(string path, string source, HostDeclarations host = null)
        {
            var file = new FileMigration { Path = path, Original = source, Migrated = source };
            var rewriter = new CodeRewriter(path, source, host);
            if (host == null) rewriter.Declare(rewriter._host);
            rewriter.FindScope();
            rewriter.StatusValues();
            rewriter.RemovedFeatures();
            rewriter.Rewrite();
            file.Migrated = rewriter.Apply();
            rewriter.Describe(file.Migrated);
            file.Items.AddRange(rewriter._items);
            file.LinkPopupPrefab = rewriter._linkPopupPrefab;
            return file;
        }

        /// <summary>
        /// Adds what a file declares: namespaces, types, and members named like a plain old type or
        /// like the new entry point.
        /// </summary>
        public static void Declarations(string path, string source, HostDeclarations into)
            => new CodeRewriter(path, source, into).Declare(into);

        private void Declare(HostDeclarations into)
        {
            for (int i = 0; i < _t.Count; i++)
            {
                if (!IsName(i)) continue;

                if ((IsIn(i, PlainNames) || Is(i, "Almedia")) && IsDeclaredName(i)) into.Members.Add(Text(i));
                if (IsVariable(i) && IsAny(i + 1, "{", "=>", ";", "=") && (IsInTypeBody(i) || IsInInterface(i)))
                {
                    int type = Is(i - 1, "?") ? i - 2 : i - 1;
                    if (Is(type, "LinkPopupController") && !IsMember(type) && IsSerializedField(type) && EnclosingType(i) is string shop)
                        into.PopupFields[shop + "." + Text(i)] = _path;
                    if (Is(type, "AlmediaStatus") && EnclosingType(i) is string owner)
                    {
                        into.StatusMembers.Add(Text(i));
                        into.StatusOwners.Add(owner);
                    }
                    else if (Is(type, ">") && Is(type - 1, "AlmediaStatus") && Is(type - 2, "<") && Is(type - 3, "Action")) into.StatusEvents.Add(Text(i));
                    else if (IsName(type) && !Keywords.Contains(Text(type)) || IsAny(type, ">", "]")) into.OtherMembers.Add(Text(i));
                }
                if (!IsName(i + 1)) continue;

                if (Is(i, "namespace")) into.AddNamespace(DottedName(i + 1, out _), _path);
                else if (IsAny(i, "class", "struct", "interface", "record")) into.Types.Add(Text(i + 1));
                else if (Is(i, "enum"))
                {
                    into.Types.Add(Text(i + 1));
                    int open = i + 2;
                    while (open < _t.Count && !IsAny(open, "{", ";")) open++;
                    int close = Is(open, "{") ? MatchingClose(open) : -1;
                    for (int k = open + 1; k < close; k++)
                        if (IsIn(k, PlainNames) && IsAny(k - 1, "{", ",", "]")) into.Members.Add(Text(k));
                }
            }
        }

        #region Tokens

        private bool Is(int i, string text)
            => i >= 0 && i < _t.Count && _t[i].Kind != CodeTokenKind.Literal && _t[i].Text == text;

        private bool IsAny(int i, params string[] texts)
        {
            foreach (var text in texts)
                if (Is(i, text)) return true;
            return false;
        }

        private bool IsName(int i)
            => i >= 0 && i < _t.Count && _t[i].Kind == CodeTokenKind.Identifier;

        private bool IsLiteral(int i)
            => i >= 0 && i < _t.Count && _t[i].Kind == CodeTokenKind.Literal;

        private bool IsIn(int i, HashSet<string> set) => IsName(i) && set.Contains(_t[i].Text);

        // x.Name, x?.Name: a member of something, not a type of its own.
        private bool IsMember(int i) => !_qualified[i] && IsAny(i - 1, ".", "?.", "->");

        private bool IsVariable(int i) => IsName(i) && !Keywords.Contains(_t[i].Text);

        private string Text(int i) => i >= 0 && i < _t.Count ? _t[i].Text : "";

        private string Slice(int first, int last) => _s.Substring(_t[first].Start, _t[last].End - _t[first].Start);

        private int Before(int i) => (_qualified[i] ? _chainStart[i] : i) - 1;

        private void Done(int first, int last)
        {
            for (int k = first; k <= last && k < _done.Length; k++) _done[k] = true;
        }

        private int MatchingClose(int open)
        {
            int depth = 0;
            for (int k = open; k < _t.Count; k++)
            {
                if (IsAny(k, "(", "[", "{")) depth++;
                else if (IsAny(k, ")", "]", "}") && --depth == 0) return k;
            }
            return -1;
        }

        // Null when the arguments cannot be told apart.
        private List<(int First, int Last)> Arguments(int open)
        {
            int close = MatchingClose(open);
            if (close < 0) return null;

            var args = new List<(int, int)>();
            int depth = 0, angles = 0, first = open + 1;
            for (int k = open + 1; k < close; k++)
            {
                if (IsAny(k, "(", "[", "{")) depth++;
                else if (IsAny(k, ")", "]", "}")) depth--;
                else if (depth == 0 && Is(k, "<")) angles++;
                else if (depth == 0 && Is(k, ">") && angles > 0) angles--;
                else if (depth == 0 && Is(k, ","))
                {
                    // F<A, B>(x) is one argument, a < b, c > d is two.
                    if (angles > 0) return null;
                    if (k == first) return null;
                    args.Add((first, k - 1));
                    first = k + 1;
                }
            }
            if (close > first) args.Add((first, close - 1));
            else if (args.Count > 0) return null;
            return args;
        }

        private bool IsNamed((int First, int Last) arg) => IsName(arg.First) && Is(arg.First + 1, ":");

        // The end of "AlmediaLink", "AlmediaLink.Models" and the like at i, or -1 when no SDK type follows.
        private int NamespaceEnd(int i)
        {
            if (!Is(i, "AlmediaLink") || IsAny(i - 1, ".", "?.", "->", "namespace")) return -1;

            int last = i;
            if (Is(i + 1, ".") && Is(i + 2, "Editor") && Is(i + 3, ".") && Is(i + 4, "Testing")) last = i + 4;
            else if (Is(i + 1, ".") && IsAny(i + 2, "Models", "UI", "Tools", "Editor")) last = i + 2;
            return Is(last + 1, ".") && IsIn(last + 2, KnownTypes) ? last : -1;
        }

        private int TypeAt(int i)
        {
            int end = NamespaceEnd(i);
            return end < 0 ? i : end + 2;
        }

        // "x==y" has no spaces to borrow.
        private string Spaced(int i, string word)
        {
            var token = _t[i];
            bool before = token.Start > 0 && !char.IsWhiteSpace(_s[token.Start - 1]);
            bool after = token.End < _s.Length && !char.IsWhiteSpace(_s[token.End]);
            return (before ? " " : "") + word + (after ? " " : "");
        }

        private string Join(int first, int last)
        {
            var text = new StringBuilder();
            for (int k = first; k <= last; k++) text.Append(_t[k].Text);
            return text.ToString();
        }

        private string DottedName(int first, out int last)
        {
            var name = new StringBuilder(Text(first));
            last = first;
            while (Is(last + 1, ".") && IsName(last + 2))
            {
                last += 2;
                name.Append('.').Append(Text(last));
            }
            return name.ToString();
        }

        private bool SameBranch(int first, int last)
        {
            if (first < 0 || last >= _t.Count || last < first) return false;
            for (int k = first + 1; k <= last; k++)
                if (_t[k].Branch != _t[first].Branch) return false;
            return true;
        }

        // One #if branch and only spaces between the tokens: replacing the range loses no comment and no directive.
        private bool IsPlain(int first, int last)
        {
            if (!SameBranch(first, last)) return false;
            for (int k = first; k < last; k++)
                for (int c = _t[k].End; c < _t[k + 1].Start; c++)
                    if (!char.IsWhiteSpace(_s[c])) return false;
            return true;
        }

        private int EnclosingOpen(int i)
        {
            int depth = 0;
            for (int k = i - 1; k >= 0; k--)
            {
                if (IsAny(k, ")", "]", "}")) depth++;
                else if (IsAny(k, "(", "[", "{") && depth-- == 0) return k;
            }
            return -1;
        }

        private bool IsInTypeBody(int i)
        {
            int open = EnclosingOpen(i);
            if (!Is(open, "{")) return false;
            for (int k = open - 1; k >= 0 && !IsAny(k, ";", "{", "}"); k--)
                if (IsAny(k, "class", "struct", "record") && !IsAny(k - 1, ":", ",")) return true; // not "where T : class"
            return false;
        }

        private bool IsInInterface(int i)
        {
            int open = EnclosingOpen(i);
            if (!Is(open, "{")) return false;
            for (int k = open - 1; k >= 0 && !IsAny(k, ";", "{", "}"); k--)
                if (Is(k, "interface")) return true;
            return false;
        }

        // Of an attribute, not of an index.
        private bool OpensAttribute(int open)
        {
            while (Is(open - 1, "]")) open = EnclosingOpen(open - 1);
            return Is(open, "[") && (open == 0 || IsAny(open - 1, ";", "{", "}", "(", ","));
        }

        private bool ClosesIntCast(int close) => Is(close, ")") && Is(close - 1, "int") && Is(close - 2, "(");

        // AlmediaLinkSDK or Almedia where it is the SDK's: bare and not the project's, or with the SDK's namespace.
        private bool IsEntry(int i)
        {
            if (!IsAny(i, "AlmediaLinkSDK", "Almedia")) return false;
            if (!IsAny(i - 1, ".", "?.", "->")) return !HostOwns(Text(i));
            return Is(i - 1, ".") && IsAny(i - 2, "AlmediaLink", "AlmediaSDK") && !IsAny(i - 3, ".", "?.", "->");
        }

        private bool HostHasType(string name) => _declared.Contains(name) || _host.Types.Contains(name);

        private bool HostOwns(string name) => HostHasType(name) || _host.Members.Contains(name);

        // How code in this project reaches the entry point. C# finds a member or a namespace called
        // Almedia before a type that a using brings in, and one file cannot tell where those are in
        // reach. So the namespace is written out wherever the project has one.
        private string Entry
        {
            get
            {
                if (_sdk.Length > 0) return "AlmediaSDK.Almedia";
                if (_entry != null) return _entry;
                bool taken = HostOwns("Almedia");
                foreach (string ns in _host.Namespaces)
                    taken |= Array.IndexOf(ns.Split('.'), "Almedia") >= 0;
                return _entry = taken ? "AlmediaSDK.Almedia" : "Almedia";
            }
        }

        #endregion

        #region Edits and items

        private Edit Replace(int first, int last, string text)
        {
            var edit = new Edit
            {
                Start = _t[first].Start, Length = _t[last].End - _t[first].Start, Text = text, Order = _edits.Count,
            };
            _edits.Add(edit);
            return edit;
        }

        private void Insert(int position, string text)
            => _edits.Add(new Edit { Start = position, Length = 0, Text = text, Order = _edits.Count });

        private void Delete(int start, int end)
            => _edits.Add(new Edit { Start = start, Length = end - start, Text = "", Order = _edits.Count });

        private MigrationItem Automatic(int token, string summary)
        {
            var item = new MigrationItem
            {
                Path = _path, Line = _t[token].Line, Position = _t[token].Start, Automatic = true, Summary = summary,
            };
            _items.Add(item);
            return item;
        }

        private void Manual(int token, string summary, string guide, string suggestion = null)
            => _items.Add(new MigrationItem
            {
                Path = _path, Line = _t[token].Line, Position = _t[token].Start, Summary = summary, Guide = guide,
                Suggestion = suggestion,
            });

        private void ManualOnce(int token, string key, string summary, string guide, string suggestion = null)
        {
            if (_reported.Add(key)) Manual(token, summary, guide, suggestion);
        }

        private string Apply()
        {
            if (_edits.Count == 0) return _s;

            // At one position an insertion goes in front of a replacement.
            _edits.Sort((a, b) => a.Start != b.Start ? a.Start.CompareTo(b.Start)
                : a.Length == 0 != (b.Length == 0) ? (a.Length == 0 ? -1 : 1)
                : a.Order.CompareTo(b.Order));
            var result = new StringBuilder(_s.Length + 64);
            int position = 0;
            foreach (var edit in _edits)
            {
                if (edit.Start < position) throw new InvalidOperationException("Overlapping edits in " + _path);
                result.Append(_s, position, edit.Start - position).Append(edit.Text);
                position = edit.Start + edit.Length;
            }
            return result.Append(_s, position, _s.Length - position).ToString();
        }

        // Removed and added lines above an item move it.
        private void Describe(string migrated)
        {
            // One line can break the same way twice. It is reported once.
            var seen = new HashSet<string>();
            _items.RemoveAll(item => !item.Automatic && !seen.Add(item.Line + ":" + item.Summary));

            string[] before = Lines(_s), after = Lines(migrated);
            foreach (var item in _items)
            {
                int shift = 0;
                foreach (var edit in _edits)
                {
                    if (edit.Start >= item.Position) continue;
                    shift += LineEnds(edit.Text, 0, edit.Text.Length) - LineEnds(_s, edit.Start, edit.Start + edit.Length);
                }
                // An added line comes with how far under its token it lands.
                item.LineAfter += item.Line + shift;
                item.Code = item.Code ?? LineOf(before, item.Line);
                item.CodeAfter = item.CodeAfter ?? LineOf(after, item.LineAfter);
            }
        }

        // A line ends at "\n", at "\r\n" and at a "\r" on its own, as C# reads it.
        private static string[] Lines(string text) => text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');

        private static int LineEnds(string text, int start, int end)
        {
            int count = 0;
            for (int k = start; k < end; k++)
                if (text[k] == '\n' || text[k] == '\r' && (k + 1 == text.Length || text[k + 1] != '\n')) count++;
            return count;
        }

        private static string LineOf(string[] lines, int number)
            => number >= 1 && number <= lines.Length ? lines[number - 1].Trim() : "";

        #endregion

        private void FindScope()
        {
            // What the file declares comes first: a name the project owns says nothing about the SDK.
            for (int i = 0; i < _t.Count; i++)
            {
                if (!IsName(i)) continue;
                string text = _t[i].Text;

                // An alias, or a member the file names like the type. "using Almedia = AlmediaSDK.Almedia;"
                // is the SDK's own type under its own name.
                if (Is(i - 1, "using") && Is(i + 1, "="))
                {
                    DottedName(i + 2, out int last);
                    if (!IsAny(i + 2, "AlmediaSDK", "AlmediaLink") || !Is(last, text) || !Is(last + 1, ";")) _declared.Add(text);
                }
                else if ((Renames.ContainsKey(text) || text == "MockNotification") && IsDeclaredName(i)) _declared.Add(text);
                else if (text == "new" && IsTypelessNew(i)) _typelessNew = true;
                else if (text == "AlmediaLink" && Is(i + 1, ".") && IsAny(i + 2, "Models", "Tools")
                         && (Is(i - 1, "namespace") || Is(i - 1, "using") && Is(i + 3, ";")))
                {
                    if (Is(i + 2, "Models")) _importsModels = true;
                    else _importsTools = true;
                }
            }

            for (int i = 0; i < _t.Count; i++)
            {
                if (!IsName(i)) continue;
                string text = _t[i].Text;
                bool member = IsAny(i - 1, ".", "?.", "->");

                if (!member && KnownTypes.Contains(text)) _usesSdkTypes = true;
                if (member && _host.StatusMembers.Contains(text) && !_host.OtherMembers.Contains(text)) _printsStatus = true;
                if (text == "NUnit") _usesNUnit = true;
                if (MemberOwners.Contains(text) && (!member || Is(i - 2, "UI")) && !HostOwns(text)) _memberOwners.Add(text);
                if (text == "InAppScreenResultType" || text == "InAppScreenResult" && (_importsModels || i >= 4 && NamespaceEnd(i - 4) == i - 2))
                    _usesResults |= !HostOwns(text);

                if (text == "InAppScreenResultType" && !member && !HostOwns(text)
                    && (IsVariable(i + 1) && IsAny(i + 2, ";", "=", ",", ")")
                        || Is(i + 1, "?") && IsVariable(i + 2) && IsAny(i + 3, ";", "=", ",", ")")))
                {
                    int held = Is(i + 1, "?") ? i + 2 : i + 1;
                    _resultKinds.Add(Text(held));
                    _typedTokens.Add(held);
                }

                if (Distinctive.Contains(text))
                {
                    if (HostOwns(text)) continue;
                    _inScope = true;
                    if (text == "AlmediaLinkSettings")
                    {
                        _usesSettings = true;
                        if (!IsMember(i) && IsVariable(i + 1) && IsAny(i + 2, ";", "=", ",", ")")) HoldSettings(i + 1);
                    }
                    else if (text == "MockNotification") _usesNotifications = true;
                }
                else if (text == "Almedia" && !member && !HostOwns(text) && Is(i + 1, ".") && IsIn(i + 2, EntryLeftovers))
                    _inScope = true;
                else if (text == "AlmediaLink" && !member)
                {
                    if (Is(i - 1, "namespace")) _inScope = _nested = true;
                    else if (Is(i - 1, "using") && Is(i + 1, ";")) _inScope = true;
                    else if (Is(i + 1, ".") && (IsAny(i + 2, "Models", "UI", "Tools", "Editor") || IsIn(i + 2, KnownTypes)))
                        _inScope = true;
                }
                else if (text == "EmitNotifications") _usesNotifications = true;
                else if (text == "LinkPopupController" && IsVariable(i + 1) && Is(i + 2, "("))
                    _popupMethods.Add(Text(i + 1));
                else if (IsAny(i, "LinkPopupController", "NativeLogResponse") && IsVariable(i + 1) && IsAny(i + 2, ";", "=", ",", ")"))
                    Hold(i + 1, text == "LinkPopupController");
                else if (text == "InAppScreenResult" && (_importsModels || i >= 4 && NamespaceEnd(i - 4) == i - 2)
                         && IsVariable(i + 1) && IsAny(i + 2, ";", "=", ",", ")"))
                    Result(i + 1);
                // The project's own event of that name hands over the project's own type.
                else if (text == "OnScreenDismissed" && Is(i - 1, ".") && IsEntry(i - 2) && Is(i + 1, "+=") && Is(i + 2, "(")
                         && IsName(i + 3) && Is(i + 4, ",") && IsVariable(i + 5) && Is(i + 6, ")") && Is(i + 7, "=>"))
                    Result(i + 5);
                else if (OldEnums.Contains(text) && !member && !HostOwns(text) && (_importsModels || !PlainNames.Contains(text))
                         && IsVariable(i + 1) && (IsAny(i + 2, ";", "=", ",", ")", "=>", "{") || Is(i + 2, "in") && Is(i - 1, "(") && Is(i - 2, "foreach")))
                {
                    _valueVariables[Text(i + 1)] = text;
                    _typedTokens.Add(i + 1);
                }
                else if (OldEnums.Contains(text) && !member && !HostOwns(text) && (_importsModels || !PlainNames.Contains(text))
                         && Is(i + 1, "?") && IsVariable(i + 2) && IsAny(i + 3, ";", "=", ",", ")", "=>", "{"))
                {
                    _valueVariables[Text(i + 2)] = text;
                    _typedTokens.Add(i + 2);
                    Nullable(i + 2);
                }
                else if (IsVariable(i) && Is(i + 1, "=>") && HandlerOf(i) is string handled)
                {
                    _valueVariables[text] = handled;
                    _typedTokens.Add(i);
                }
                else if (text == "Type" && Is(i - 1, ".") && IsVariable(i - 2) && !IsAny(i - 3, ".", "?.", "->"))
                {
                    bool compared = IsAny(i + 1, "==", "!=") && Is(TypeAt(i + 2), "InAppScreenResultType");
                    bool switched = Is(i - 3, "(") && Is(i - 4, "switch") && Is(i + 1, ")") && Is(i + 2, "{")
                                    && Is(i + 3, "case") && Is(TypeAt(i + 4), "InAppScreenResultType");
                    if (compared || switched) _likelyResults.Add(Text(i - 2));
                }
                else if (text == "var" && IsVariable(i + 1) && Is(i + 2, "=") && IsStatusRead(i + 3))
                {
                    _valueVariables[Text(i + 1)] = "AlmediaStatus";
                    _typedTokens.Add(i + 1);
                }
                else if (text == "var" && IsVariable(i + 1) && Is(i + 2, "in") && Is(i - 1, "(") && Is(i - 2, "foreach")
                         && ValuesType(i + 3) is string values)
                {
                    _valueVariables[Text(i + 1)] = values;
                    _typedTokens.Add(i + 1);
                }
                else if (!_typedTokens.Contains(i) && IsVariableDeclaration(i)) _otherVariables.Add(text);
            }

            // A name that is a screen result in one method and something else in another proves nothing.
            foreach (string name in _otherVariables)
            {
                if (_results.Remove(name)) _likelyResults.Add(name);
                _valueVariables.Remove(name);
            }

            // "var popup = Instantiate(_prefab);" names no type. What the initializer gives decides.
            for (int i = 0; i < _t.Count; i++)
            {
                if (!Is(i, "var") || !IsVariable(i + 1) || !Is(i + 2, "=")) continue;

                int last = ExpressionEnd(i + 3);
                if (Names(i + 3, last, "AlmediaLinkSettings") && !HostOwns("AlmediaLinkSettings")) HoldSettings(i + 1);
                bool popup = IsPopup(i + 3, last);
                if (popup || Names(i + 3, last, "NativeLogResponse")) Hold(i + 1, popup);
            }
        }

        #region Removed features

        // What 2.0 removed goes with the statements that use it, and with the variables those declare.
        // A statement that showed the link popup becomes Almedia.ShowLink().
        private void RemovedFeatures()
        {
            if (!_inScope || _suspectLine > 0) return;

            var queue = new Queue<(int Token, string Why)>();
            var stored = new List<(int Token, string Why)>();
            for (int i = 0; i < _t.Count; i++)
            {
                if (!IsName(i) || _done[i]) continue;
                string text = Text(i);
                bool member = IsMember(i);

                if (!member && IsAny(i, "PopupAnimator", "ATTPrePromptController", "NotificationIconMap", "NativeLogResponse")
                    && !IsHostName(i))
                    queue.Enqueue((i, $"{text} is gone"));
                else if (member && SettingDefaults.TryGetValue(text, out var value) && SettingsAt(i) is int start
                         && start >= 0 && IsPlain(start, i) && !Is(i + 1, "=")
                         && (IsHandedOn(start, i) || text == "LinkPopupOverride" && IsHeldInALocal(start, i)))
                {
                    Replace(start, i, value);
                    Done(start, i);
                    if (IsHandedOn(start, i)) Automatic(i, $"{text} is gone from the settings → {value}");
                    else
                        // The code compiles, but the path that showed the override is dead: the developer has to see it.
                        Manual(i, "LinkPopupOverride is gone from the settings, so this holds no popup now. Almedia.ShowLink() opens " +
                                  "the popup assigned in Almedia > Settings: call it in place of the code that reads and shows the override.",
                            "opening-the-link-popup", $"{Entry}.ShowLink();");
                }
                else if (member && Is(i, "AttPrePromptOverride") && SettingsAt(i) >= 0)
                    queue.Enqueue((i, $"{text} is gone from the settings"));
                else if (member && Is(i, "Direction") && Is(i - 2, "UIGradient") && !IsMember(i - 2) && _importsTools && !HostOwns("UIGradient"))
                    queue.Enqueue((i, "UIGradient.Direction is set in the Inspector now"));
                else if (member && Is(i, "ShowNotifications") && Is(i + 1, "(") && _memberOwners.Contains("NotificationCardController"))
                    queue.Enqueue((i, "the SDK shows notifications itself"));
                else if (member && Is(i, "CanRunConsentFlow") && IsEntry(i - 2))
                    queue.Enqueue((i, "CanRunConsentFlow is gone"));
            }

            if (_usesSettings)
                for (int i = 0; i < _t.Count; i++)
                    if (IsLiteral(i) && !_done[i] && Text(i).StartsWith("\"", StringComparison.Ordinal) && RemovedFields.Contains(Text(i).Trim('"')))
                        queue.Enqueue((i, $"the settings have no {Text(i)} field now"));

            while (queue.Count > 0)
            {
                var (token, why) = queue.Dequeue();
                if (_done[token]) continue;
                bool statement = Statement(token, out int first, out int last);
                if (statement && Stores(token, first))
                {
                    stored.Add((token, why));
                    continue;
                }
                if (!statement || !IsAbout(token, first, last))
                {
                    if (Is(token, "NativeLogResponse") || why.Contains("NativeLogResponse"))
                        ManualOnce(token, "log", RemovedTypes["NativeLogResponse"], "what-no-longer-compiles");
                    else
                        Manual(token, $"{why}. This statement does more than use it, so it was left: change it by hand.",
                            "what-no-longer-compiles");
                    Done(token, token);
                    continue;
                }

                DeleteStatement(first, last);
                Automatic(token, $"{why}: the statement is removed" +
                                 (IsLiteral(token) && PopupLooks.Contains(Text(token).Trim('"'))
                                     ? ". Your popup texts go on a Prefab Variant of the LinkPopup now" : ""));
                Done(first, last);

                int declared = Declared(first, last);
                if (declared < 0) continue;
                int scopeOpen = EnclosingOpen(declared);
                int scopeLast = scopeOpen < 0 ? _t.Count - 1 : MatchingClose(scopeOpen);
                for (int k = Math.Max(scopeOpen, 0); k <= scopeLast; k++)
                {
                    if (_done[k] || !Is(k, Text(declared))) continue;
                    if (IsMember(k) && !(Is(k - 1, ".") && Is(k - 2, "this"))) continue;
                    if (IsShadowed(k, Text(declared), scopeOpen)) continue;
                    queue.Enqueue((k, $"{Text(declared)} went with it, as {why}"));
                }
            }

            foreach (var (token, why) in stored)
            {
                if (_done[token]) continue;
                Manual(token, $"{why}. This statement stores it in a variable that stays, so it was left: change it by hand.",
                    "what-no-longer-compiles");
                Done(token, token);
            }
        }

        private bool Stores(int token, int first)
        {
            int target = Is(first, "this") && Is(first + 1, ".") ? first + 2 : first;
            return IsVariable(target) && Is(target + 1, "=") && token > target + 1;
        }

        // The statement only uses the removed thing: it starts with it, declares it, stores it, or names it as a
        // field for reflection. One that hands it on to other code, or does more with it, is left to the developer.
        private bool IsAbout(int token, int first, int last)
        {
            if (first == token || Is(first, "this") && first + 2 == token) return true;
            if (IsLiteral(token)) return SetsSettings(token, first, last);

            int receiver = IsMember(token) ? ReceiverStart(token) : -1;
            if (receiver == first && Is(token + 1, "(") && MatchingClose(token + 1) == last - 1) return true;

            int declared = Declared(first, last);
            if (declared >= 0) return token < declared || Leads(declared + 2, token) && Trails(token, last);

            for (int k = first, depth = 0; k < last; k++)
            {
                if (IsAny(k, "(", "[")) depth++;
                else if (IsAny(k, ")", "]")) depth--;
                else if (depth == 0 && Is(k, "=")) return Leads(k + 1, token) && Trails(token, last);
            }
            return false;
        }

        // The value is only handed to other code. Stored, tested or used here, an empty default would change what
        // this code does, and Instantiate throws on null.
        private bool IsHandedOn(int first, int last)
        {
            if (!IsAny(first - 1, "(", ",") || !IsAny(last + 1, ")", ",")) return false;
            int open = EnclosingOpen(first);
            if (!Is(open, "(") || !IsVariable(open - 1) || Is(open - 1, "Instantiate")) return false;
            if (!Statement(first, out int from, out int to) || Declared(from, to) >= 0) return false;
            for (int k = from, depth = 0; k < to; k++)
            {
                if (IsAny(k, "(", "[")) depth++;
                else if (IsAny(k, ")", "]")) depth--;
                else if (depth == 0 && Is(k, "=")) return false;
            }
            return true;
        }

        // "var prefab = settings.LinkPopupOverride;": a local that holds the override, not a copy made of it or a member read from it.
        private bool IsHeldInALocal(int first, int last)
        {
            if (IsAny(last + 1, ".", "?.") || Is(EnclosingOpen(first) - 1, "Instantiate")) return false;
            return Statement(first, out int from, out int to) && Declared(from, to) is int name && name >= 0 && name < first
                   && !IsInTypeBody(name);
        }

        private bool Trails(int token, int last)
        {
            int k = Is(token - 1, "<") && Is(token + 1, ">") ? token + 2 : token + 1;
            while (k < last)
            {
                if (IsAny(k, ".", "?.") && IsName(k + 1)) k += 2;
                else if (IsAny(k, "(", "["))
                {
                    k = MatchingClose(k);
                    if (k < 0) return false;
                    k++;
                }
                else return false;
            }
            return k == last;
        }

        private bool SetsSettings(int token, int first, int last)
        {
            int open = EnclosingOpen(token);
            if (!Is(open, "(") || MatchingClose(open) != last - 1) return false;
            for (int k = first; k < open; k++)
                if (!IsName(k) && !Is(k, ".")) return false;

            var args = Arguments(open);
            if (args == null) return false;
            bool settings = false;
            foreach (var (argFirst, argLast) in args)
            {
                if (argFirst == argLast && HoldsSettings(argFirst)) settings = true;
                else if (argLast == argFirst + 4 && Is(argFirst, "AlmediaLinkSettings") && Is(argFirst + 2, "Load")) settings = true;
                else if (Names(argFirst, argLast, "(")) return false;
            }
            return settings;
        }

        // The value starting at first is the removed thing: names and dots up to it, its generic argument, or new of it.
        private bool Leads(int first, int token)
        {
            if (Is(token - 1, "<") && Is(token + 1, ">") || Is(token - 1, "new")) return true;
            for (int k = first; k < token; k++)
                if (!IsName(k) && !Is(k, ".")) return false;
            return token >= first;
        }

        // A local or a parameter of the same name hides the field in a method.
        private bool IsShadowed(int k, string name, int scopeOpen)
        {
            for (int open = EnclosingOpen(k); open > scopeOpen; open = EnclosingOpen(open))
            {
                int from = open;
                if (Is(open, "{") && Is(open - 1, ")")) from = MatchingOpen(open - 1);
                for (int m = Math.Max(from, 0) + 1; m < k; m++)
                    if (Is(m, name) && !IsMember(m) && IsVariableDeclaration(m)) return true;
            }
            return false;
        }

        // The ":" that ends "case X:" or "default:".
        private bool IsLabel(int colon)
        {
            if (!Is(colon, ":")) return false;
            if (Is(colon - 1, "default")) return true;
            for (int k = colon - 1; k >= 0 && !IsAny(k, ";", "{", "}"); k--)
            {
                if (IsAny(k, "?", "(")) return false;
                if (Is(k, "case")) return true;
            }
            return false;
        }

        private int MatchingOpen(int close)
        {
            int depth = 0;
            for (int k = close; k >= 0; k--)
            {
                if (IsAny(k, ")", "]", "}")) depth++;
                else if (IsAny(k, "(", "[", "{") && --depth == 0) return k;
            }
            return -1;
        }

        // Where the settings are read: AlmediaLinkSettings.Load().Member, or a variable that holds them. -1 otherwise.
        private int SettingsAt(int member)
        {
            int start = ReceiverStart(member);
            if (start < 0) return -1;
            if (Is(start, "AlmediaLinkSettings") && !IsMember(start) && !IsHostName(start) && Is(start + 1, ".") && Is(start + 2, "Load")
                && Is(start + 3, "(") && Is(start + 4, ")") && start + 6 == member) return start;
            if (start + 2 == member && HoldsSettings(start)) return start;
            if (Is(start, "this") && start + 4 == member && HoldsSettings(start + 2)) return start;
            return -1;
        }

        // Fields of the settings asset before 2.0 that it no longer has, as reflection names them.
        private static readonly HashSet<string> RemovedFields = new HashSet<string>
        {
            "_popupTitle", "_benefit1Title", "_benefit1Description", "_benefit2Title", "_benefit2Description", "_ctaButtonText",
            "_popupBackgroundColor", "_ctaButtonColor", "_ctaButtonTextColor", "_notificationCardOverride", "_activityOverlayOverride",
            "_attPrePromptOverride", "_attPromptTitle", "_attRewardAmount", "_attWhyTitle", "_attWhyBody", "_attControlTitle",
            "_attControlBody", "_attContinueButtonText", "_attBackgroundColor", "_attPrimaryButtonColor", "_attButtonTextColor",
        };

        private static readonly HashSet<string> PopupLooks = new HashSet<string>
        {
            "_popupTitle", "_benefit1Title", "_benefit1Description", "_benefit2Title", "_benefit2Description", "_ctaButtonText",
            "_popupBackgroundColor", "_ctaButtonColor", "_ctaButtonTextColor",
        };

        // What a removed member of the settings reads as now.
        private static readonly Dictionary<string, string> SettingDefaults = new Dictionary<string, string>
        {
            { "PopupTitle", "\"\"" }, { "Benefit1Title", "\"\"" }, { "Benefit1Description", "\"\"" }, { "Benefit2Title", "\"\"" },
            { "Benefit2Description", "\"\"" }, { "CtaButtonText", "\"\"" }, { "AttPromptTitle", "\"\"" }, { "AttRewardAmount", "\"\"" },
            { "AttWhyTitle", "\"\"" }, { "AttWhyBody", "\"\"" }, { "AttControlTitle", "\"\"" }, { "AttControlBody", "\"\"" },
            { "AttContinueButtonText", "\"\"" },
            { "PopupBackgroundColor", "default(UnityEngine.Color)" }, { "CtaButtonColor", "default(UnityEngine.Color)" },
            { "CtaButtonTextColor", "default(UnityEngine.Color)" }, { "AttBackgroundColor", "default(UnityEngine.Color)" },
            { "AttPrimaryButtonColor", "default(UnityEngine.Color)" }, { "AttButtonTextColor", "default(UnityEngine.Color)" },
            { "LinkPopupOverride", "default(AlmediaSDK.UI.LinkPopupController)" },
            { "NotificationCardOverride", "default(AlmediaSDK.UI.NotificationCardController)" },
            { "ActivityOverlayOverride", "default(AlmediaSDK.UI.ActivityOverlayController)" },
        };

        // Where "a.b().c.Member" starts: the first token of what the member is read from.
        private int ReceiverStart(int member)
        {
            int k = member - 2;
            if (!IsMember(member)) return -1;
            while (true)
            {
                if (Is(k, ")"))
                {
                    int depth = 0, open = k;
                    for (; open >= 0; open--)
                    {
                        if (IsAny(open, ")", "]")) depth++;
                        else if (IsAny(open, "(", "[") && --depth == 0) break;
                    }
                    if (open <= 0 || !IsName(open - 1)) return -1;
                    k = open - 1;
                }
                if (!IsName(k)) return -1;
                if (IsAny(k - 1, ".", "?.") && (IsName(k - 2) || Is(k - 2, ")"))) { k -= 2; continue; }
                return k;
            }
        }

        // The statement around token: from the ;, { or } before it to the ; after it, with no block inside.
        private bool Statement(int token, out int first, out int last)
        {
            first = last = -1;
            int k = token - 1;
            while (k >= 0 && !IsAny(k, ";", "{", "}") && !IsLabel(k)) k--;
            first = k + 1;
            int depth = 0;
            for (k = first; k < _t.Count; k++)
            {
                if (IsAny(k, "(", "[")) depth++;
                else if (IsAny(k, ")", "]")) { if (depth-- == 0) return false; }
                else if (IsAny(k, "{", "}")) return false;
                else if (depth == 0 && Is(k, ";")) break;
            }
            last = k;
            if (last >= _t.Count || token > last || !SameBranch(first, last)) return false;
            if (IsAny(first, "if", "else", "for", "foreach", "while", "do", "return", "case", "default", "using", "lock",
                    "yield", "throw", "switch", "goto", "break", "continue", "namespace")) return false;
            for (int m = first; m <= last; m++) if (Is(m, "=>")) return false;
            return true;
        }

        // "Type name = ...;" or "Type name;": the name, or -1.
        private int Declared(int first, int last)
        {
            int depth = 0;
            for (int k = first; k <= last; k++)
            {
                if (IsAny(k, "(", "[", "<")) depth++;
                else if (IsAny(k, ")", "]", ">")) depth--;
                else if (depth == 0 && IsAny(k, "=", ";") && IsVariable(k - 1) && k - 1 > first
                         && (IsName(k - 2) || IsAny(k - 2, ">", "]", "?")) && !Is(k - 2, "return"))
                    return k - 1;
                else if (depth == 0 && Is(k, "=")) return -1;
            }
            return -1;
        }

        // The tokens go, and the line with them when nothing else is on it.
        private void DeleteStatement(int first, int last)
        {
            int start = _t[first].Start, stop = _t[last].End;
            int lineStart = _s.LastIndexOf('\n', Math.Max(start - 1, 0)) + 1, lineEnd = _s.IndexOf('\n', stop);
            if (lineEnd < 0) lineEnd = _s.Length;
            if (string.IsNullOrWhiteSpace(_s.Substring(lineStart, start - lineStart))
                && string.IsNullOrWhiteSpace(_s.Substring(stop, lineEnd - stop)))
            {
                start = lineStart;
                stop = Math.Min(lineEnd + 1, _s.Length);
            }
            Delete(start, stop);
        }

        #endregion

        #region Status values

        private static readonly HashSet<string> Lists = new HashSet<string>
        {
            "List", "HashSet", "IList", "ISet", "ICollection", "IReadOnlyList", "IReadOnlyCollection", "IEnumerable",
        };

        private static readonly HashSet<string> Maps = new HashSet<string> { "Dictionary", "IDictionary", "IReadOnlyDictionary" };

        private enum Holder { Value, List, Array, Map }

        // The enum value meant a kind of status. A created status equals only one with the same flags, so a
        // collection that is searched holds kinds, typeof(AlmediaStatus.Linked), and is searched with GetType().
        // A collection that is only read by position, and a variable that is never compared, hold created ones.
        private void StatusValues()
        {
            if (!_inScope || _suspectLine > 0 || HostOwns("AlmediaStatus")) return;

            for (int i = 0; i < _t.Count; i++)
            {
                if (Is(i, "var") && IsVariable(i + 1) && Is(i + 2, "=") && Is(i + 3, "new") && IsOwnDeclaration(i))
                {
                    if (Is(i + 4, "[") && Is(i + 5, "]") || Is(i + 4, "AlmediaStatus") && Is(i + 5, "["))
                        StatusHolder(Holder.Array, -1, i + 1);
                    else if (IsIn(i + 4, Lists) && Is(i + 5, "<") && Is(i + 6, "AlmediaStatus") && Is(i + 7, ">"))
                        StatusHolder(Holder.List, -1, i + 1);
                    else if (IsIn(i + 4, Maps) && Is(i + 5, "<") && Is(i + 6, "AlmediaStatus") && Is(i + 7, ","))
                        StatusHolder(Holder.Map, -1, i + 1);
                    continue;
                }
                if (!Is(i, "AlmediaStatus") || IsMember(i) || _qualified[i] || _done[i]) continue;

                int typeStart = i, name;
                Holder holder;
                if (Is(i - 1, "<") && IsIn(i - 2, Lists) && Is(i + 1, ">"))
                {
                    holder = Holder.List;
                    typeStart = i - 2;
                    name = i + 2;
                }
                else if (Is(i - 1, "<") && IsIn(i - 2, Maps) && Is(i + 1, ","))
                {
                    int close = AngleClose(i - 1);
                    if (close < 0) continue;
                    holder = Holder.Map;
                    typeStart = i - 2;
                    name = close + 1;
                }
                else if (Is(i + 1, "[") && Is(i + 2, "]"))
                {
                    holder = Holder.Array;
                    name = i + 3;
                }
                else
                {
                    holder = Holder.Value;
                    name = i + 1;
                }
                if (!IsVariable(name) || !IsAny(name + 1, "=", ";") || !IsOwnDeclaration(typeStart)) continue;

                StatusHolder(holder, i, name);
            }
        }

        private void StatusHolder(Holder holder, int type, int name)
        {
            string text = Text(name);
            var elements = new List<int>();
            var lookups = new List<(int First, int Last)>();
            var typeTokens = new List<int>();
            if (type >= 0) typeTokens.Add(type);
            bool searched = false, read = false;
            var lambdas = new List<(string Name, int First, int Last)>();
            var kinds = new List<(int Left, int Operator, int Right)>();

            if (Is(name + 1, "="))
            {
                int end = ExpressionEnd(name + 2);
                if (end < 0 || !Is(end + 1, ";")) return;
                if (holder == Holder.Value)
                {
                    if (!IsStatusValue(name + 2) || end != name + 4) return;
                    elements.Add(name + 2);
                }
                else if (!Initializer(holder, name + 2, end, elements, typeTokens)) return;
            }

            for (int k = 0; k < _t.Count; k++)
            {
                if (k == name || !Is(k, text) || IsMember(k) && !(Is(k - 1, ".") && Is(k - 2, "this"))) continue;
                int at = IsMember(k) ? k - 2 : k;

                if (holder == Holder.Value)
                {
                    if (IsAny(k + 1, "==", "!=") && Is(k + 2, "null") || IsAny(at - 1, "==", "!=") && Is(at - 2, "null")) continue;
                    if (IsAny(k + 1, "==", "!=") && !IsStatusValue(k + 2))
                    {
                        int right = ChainEnd(k + 2);
                        if (right < 0 || !IsOperandEnd(right + 1) || !IsOperandStart(at - 1)) return;
                        kinds.Add((k, k + 1, right));
                        continue;
                    }
                    if (IsAny(at - 1, "==", "!="))
                    {
                        int left = OperandStart(at - 2);
                        if (left < 0 || IsStatusValue(left) || !IsOperandEnd(k + 1)) return;
                        kinds.Add((at - 2, at - 1, k));
                        continue;
                    }
                    if (Is(k + 1, ".") && Is(k + 2, "Equals")) return;
                    if (Is(at - 1, "[") || IsAny(at - 1, "(", ",") && IsLookupCall(EnclosingOpen(at))) return;
                    if (Escapes(at, k)) return;
                    if (Is(k + 1, "=") && IsStatusValue(k + 2) && Is(k + 5, ";")) elements.Add(k + 2);
                    continue;
                }

                if (Is(k + 1, ".") && IsAny(k + 2, "Count", "Length") && !Is(k + 3, "(")) continue;

                if (Is(k + 1, ".") && IsAny(k + 2, "Contains", "ContainsKey", "TryGetValue") && Is(k + 3, "("))
                {
                    if ((holder == Holder.Map) == Is(k + 2, "Contains")) return;
                    var args = Arguments(k + 3);
                    if (args == null || args.Count != (Is(k + 2, "TryGetValue") ? 2 : 1)) return;
                    if (!Lookup(args[0], elements, lookups)) return;
                    searched = true;
                    continue;
                }

                if (Is(k + 1, ".") && Is(k + 2, "Add") && Is(k + 3, "("))
                {
                    var args = Arguments(k + 3);
                    if (args == null || args.Count != (holder == Holder.Map ? 2 : 1)) return;
                    if (args[0].Last != args[0].First + 2 || !IsStatusValue(args[0].First)) return;
                    elements.Add(args[0].First);
                    continue;
                }

                if (Is(k + 1, "["))
                {
                    int close = MatchingClose(k + 1);
                    if (close < 0) return;
                    if (holder == Holder.Map)
                    {
                        if (close == k + 5 && IsStatusValue(k + 2)) elements.Add(k + 2);
                        else if (!Lookup((k + 2, close - 1), elements, lookups)) return;
                        searched = true;
                    }
                    else read = true;
                    continue;
                }

                if (holder != Holder.Map && Is(at - 1, "in") && Is(k + 1, ")")) { read = true; continue; }

                if (holder == Holder.Array && Is(at - 1, "(") && Is(k + 1, ",") && IsIndexOf(at - 1))
                {
                    var args = Arguments(at - 1);
                    if (args == null || args.Count != 2 || !Lookup(args[1], elements, lookups)) return;
                    searched = true;
                    continue;
                }
                if (holder == Holder.Map) return;
                if (Is(k + 1, ".") && IsName(k + 2) && Is(k + 3, "(") && IsVariable(k + 4) && Is(k + 5, "=>"))
                    lambdas.Add((Text(k + 4), k + 6, MatchingClose(k + 3)));
                read = true;
            }

            if (holder == Holder.Value || !searched)
            {
                if (searched || elements.Count == 0) return;
                foreach (int element in elements)
                {
                    if (_done[element]) continue;
                    string created = Created(Text(element + 2));
                    Replace(element, element + 2, created);
                    Done(element, element + 2);
                    Automatic(element, $"AlmediaStatus.{Text(element + 2)} → {created}");
                }
                foreach (var (left, op, right) in kinds)
                {
                    if (_done[op]) continue;
                    Insert(_t[left].End, "?.GetType()");
                    Insert(_t[right].End, "?.GetType()");
                    Done(op, op);
                    Automatic(op, $"{text} {Text(op)} a status → compares the kinds of status, as the enum did");
                }
                foreach (var (parameter, first, last) in lambdas)
                    for (int m = first; m + 4 <= last; m++)
                        if (Is(m, parameter) && !IsMember(m) && NameCallEnd(m + 1) is int end && end > 0
                            && !_done[m + 1] && IsPlain(m, end))
                        {
                            Replace(m + 1, end, ".GetType().Name");
                            Done(m + 1, end);
                            Automatic(m, StatusText);
                        }
                return;
            }
            if (read) return;

            foreach (int token in typeTokens)
            {
                if (_done[token]) continue;
                Replace(token, token, "System.Type");
                Done(token, token);
            }
            foreach (int element in elements)
            {
                if (_done[element]) continue;
                Replace(element, element + 2, $"typeof(AlmediaStatus.{Text(element + 2)})");
                Done(element, element + 2);
            }
            foreach (var (first, last) in lookups) Insert(_t[last].End, "?.GetType()");
            Automatic(name, $"{text} holds kinds of status now: typeof(AlmediaStatus.X), searched with GetType(), as the enum matched");
        }

        private bool IsOperandStart(int before)
            => IsAny(before, "(", "=", ",", "return", "&&", "||", "!", "?", ":", "{", ";", "=>");

        private bool IsOperandEnd(int after) => IsAny(after, ")", ";", "&&", "||", ",", "?", ":", "}");

        private int OperandStart(int last)
        {
            int k = last;
            while (Is(k - 1, ".") && IsName(k - 2)) k -= 2;
            return IsOperandStart(k - 1) && ChainEnd(k) == last ? k : -1;
        }

        private bool Escapes(int at, int k)
        {
            if (IsPrinted(at, k)) return false;
            if (IsAny(at - 1, "return", "=>", "=", "?", ":")) return true;
            if (!IsAny(at - 1, "(", ",")) return false;
            int open = EnclosingOpen(at);
            return Is(open, "(") && (IsName(open - 1) || Is(open - 1, ">"))
                   && !IsAny(open - 1, "if", "while", "for", "foreach", "switch", "lock", "using", "catch", "when", "nameof");
        }

        private static string Created(string status)
            => $"new AlmediaStatus.{status}({(status == "Linked" ? "true, true" : status == "NotAvailable" ? "\"\"" : "")})";

        private bool IsStatusValue(int i)
            => Is(i, "AlmediaStatus") && !IsMember(i) && !_qualified[i] && Is(i + 1, ".") && IsIn(i + 2, Statuses) && !Is(i + 3, "(");

        // What a lookup is given: a status of the old enum, or a name or a chain of names that holds one.
        private bool Lookup((int First, int Last) arg, List<int> elements, List<(int, int)> lookups)
        {
            if (arg.Last == arg.First + 2 && IsStatusValue(arg.First))
            {
                elements.Add(arg.First);
                return true;
            }
            for (int k = arg.First; k <= arg.Last; k++)
                if ((k - arg.First) % 2 == 0 ? !IsName(k) || Keywords.Contains(Text(k)) && !Is(k, "this") : !Is(k, ".")) return false;
            if ((arg.Last - arg.First) % 2 != 0) return false;
            lookups.Add(arg);
            return true;
        }

        private bool IsLookupCall(int open)
            => Is(open, "(") && IsAny(open - 1, "Contains", "ContainsKey", "TryGetValue", "IndexOf", "AreEqual", "AreNotEqual",
                "Equals", "EqualTo", "Remove");

        private bool IsIndexOf(int open) => Is(open, "(") && Is(open - 1, "IndexOf") && Is(open - 2, ".") && Is(open - 3, "Array");

        // new List<AlmediaStatus> { ... }, new AlmediaStatus[] { ... }, new[] { ... } or { ... }.
        private bool Initializer(Holder holder, int first, int last, List<int> elements, List<int> typeTokens)
        {
            int open = first;
            if (Is(first, "new"))
            {
                if (holder == Holder.Array && Is(first + 1, "[") && Is(first + 2, "]")) open = first + 3;
                else if (holder == Holder.Array && Is(first + 1, "AlmediaStatus") && Is(first + 2, "[") && Is(first + 3, "]"))
                {
                    typeTokens.Add(first + 1);
                    open = first + 4;
                }
                else if (holder != Holder.Array && IsName(first + 1) && Is(first + 2, "<") && Is(first + 3, "AlmediaStatus"))
                {
                    int close = AngleClose(first + 2);
                    if (close < 0 || holder == Holder.List && close != first + 4) return false;
                    typeTokens.Add(first + 3);
                    open = close + 1;
                    if (Is(open, "(") && Is(open + 1, ")")) open += 2;
                    if (open == last + 1) return true;
                }
                else return false;
            }
            if (!Is(open, "{") || MatchingClose(open) != last) return false;

            var items = Items(open, last);
            if (items == null) return false;
            foreach (var (itemFirst, itemLast) in items)
            {
                if (holder != Holder.Map)
                {
                    if (itemLast != itemFirst + 2 || !IsStatusValue(itemFirst)) return false;
                    elements.Add(itemFirst);
                    continue;
                }
                int key = Is(itemFirst, "{") ? itemFirst + 1 : Is(itemFirst, "[") ? itemFirst + 1 : -1;
                if (key < 0 || !IsStatusValue(key) || !IsAny(key + 3, ",", "]")) return false;
                if (Is(itemFirst, "[") && !Is(key + 4, "=")) return false;
                elements.Add(key);
            }
            return true;
        }

        // The comma-separated items between { and }, a trailing comma allowed. Null when one is empty.
        private List<(int First, int Last)> Items(int open, int close)
        {
            var items = new List<(int First, int Last)>();
            int depth = 0, first = open + 1;
            for (int k = open + 1; k <= close; k++)
            {
                if (k < close && IsAny(k, "(", "[", "{")) depth++;
                else if (k < close && IsAny(k, ")", "]", "}")) depth--;
                else if (depth == 0 && (Is(k, ",") || k == close))
                {
                    if (k == first) { if (k == close) break; return null; }
                    items.Add((first, k - 1));
                    first = k + 1;
                }
            }
            return items;
        }

        private int AngleClose(int open)
        {
            int depth = 0;
            for (int k = open; k < _t.Count; k++)
            {
                if (Is(k, "<")) depth++;
                else if (Is(k, ">") && --depth == 0) return k;
                else if (IsAny(k, ";", "{", "}", "(", ")")) return -1;
            }
            return -1;
        }

        // A local, or a private field of a class that is not partial: what reads it is in this file.
        private bool IsOwnDeclaration(int typeStart)
        {
            int k = typeStart - 1;
            while (IsAny(k, "static", "readonly", "private")) k--;
            if (!IsAny(k, ";", "{", "}") && !IsLabel(k)) return false;
            if (!IsInTypeBody(typeStart)) return true;

            int open = EnclosingOpen(typeStart);
            for (int m = open - 1; m >= 0 && !IsAny(m, ";", "{", "}"); m--)
                if (Is(m, "partial")) return false;
            return true;
        }

        #endregion

        // "x => ..." handed to OnStatusChanged, or to a variable declared Action<AlmediaStatus>: x is a status.
        private string HandlerOf(int parameter)
        {
            if (Is(parameter - 1, "+=") && Is(parameter - 2, "OnStatusChanged") && IsEntry(parameter - 4)) return "AlmediaStatus";
            if (Is(parameter - 1, "+=") && _host.StatusEvents.Contains(Text(parameter - 2)) && !_host.OtherMembers.Contains(Text(parameter - 2)))
                return "AlmediaStatus";
            if (!Is(parameter - 1, "=") || !IsVariable(parameter - 2)) return null;
            string target = Text(parameter - 2);
            for (int k = 3; k < _t.Count; k++)
                if (Is(k, target) && Is(k - 1, ">") && IsIn(k - 2, OldEnums) && Is(k - 3, "<") && Is(k - 4, "Action") && k != parameter - 2)
                    return Text(k - 2);
            return null;
        }

        // A variable of a value set with ?, and the value of the setter of a property of that kind.
        private void Nullable(int name)
        {
            int open = EnclosingOpen(name), first = name, last;
            if (Is(name + 1, "{"))
            {
                int close = MatchingClose(name + 1);
                for (int k = name + 2; k < close; k++)
                    if (Is(k, "set") && IsAny(k + 1, "=>", "{"))
                    {
                        int end = Is(k + 1, "{") ? MatchingClose(k + 1) : ExpressionEnd(k + 2);
                        _nullables.Add(("value", k, end));
                    }
            }
            if (Is(open, "("))
            {
                int close = MatchingClose(open), body = Is(close + 1, "=>") ? close + 2 : close + 1;
                last = Is(body, "{") ? MatchingClose(body) : ExpressionEnd(body);
            }
            else
            {
                last = open < 0 ? _t.Count - 1 : MatchingClose(open);
                if (IsInTypeBody(name)) first = open;
            }
            _nullables.Add((Text(name), first, last < 0 ? _t.Count - 1 : last));
        }

        private bool IsNullable(int i)
        {
            foreach (var held in _nullables)
                if (held.Name == Text(i) && i >= held.First && i <= held.Last) return true;
            return false;
        }

        // Enum.GetValues(typeof(AlmediaStatus)): the type. A var that loops over it was an object and is of that type now.
        private string ValuesType(int first)
        {
            int k = Is(first, "System") && Is(first + 1, ".") ? first + 2 : first;
            bool values = Is(k, "Enum") && Is(k + 1, ".") && Is(k + 2, "GetValues") && Is(k + 3, "(") && Is(k + 4, "typeof")
                          && Is(k + 5, "(") && IsIn(k + 6, OldEnums) && Is(k + 7, ")") && Is(k + 8, ")");
            string type = Text(k + 6);
            return values && !HostOwns(type) && (_importsModels || !PlainNames.Contains(type)) ? type : null;
        }

        // AlmediaLinkSDK.CurrentStatus, with or without its namespace, and nothing more.
        private bool IsStatusRead(int first)
        {
            int last = ExpressionEnd(first);
            return Is(last, "CurrentStatus") && Is(last - 1, ".") && IsEntry(last - 2)
                   && (first == last - 2 || first == last - 4 && Is(first, "AlmediaLink"));
        }

        private void Hold(int name, bool popup)
        {
            int open = EnclosingOpen(name), first = name, last = -1;
            if (Is(open, "("))
            {
                // A parameter, or the variable of a using or a for: in sight in the body after the brackets.
                int close = MatchingClose(open), body = Is(close + 1, "=>") ? close + 2 : close + 1;
                if (close >= 0) last = Is(body, "{") ? MatchingClose(body) : ExpressionEnd(body);
            }
            else if (open >= 0)
            {
                last = MatchingClose(open);
                if (IsInTypeBody(name)) first = open; // a field, wherever its type declares it
            }
            _held.Add((Text(name), first, last < 0 ? _t.Count : last, popup));
        }

        private void HoldSettings(int name)
        {
            int count = _held.Count;
            Hold(name, false);
            var held = _held[count];
            _held.RemoveAt(count);
            _settings.Add((held.Name, held.First, held.Last));
        }

        private bool HoldsSettings(int i)
        {
            foreach (var held in _settings)
                if (i >= held.First && i <= held.Last && held.Name == Text(i)) return true;
            return false;
        }

        private bool Holds(int i, bool popup)
        {
            foreach (var held in _held)
                if (held.Popup == popup && i >= held.First && i <= held.Last && held.Name == Text(i)) return true;
            return false;
        }

        // The last token of the expression: in front of its ";" or of the bracket that closes around it.
        private int ExpressionEnd(int first)
        {
            int depth = 0;
            for (int k = first; k < _t.Count; k++)
            {
                if (IsAny(k, "(", "[", "{")) depth++;
                else if (IsAny(k, ")", "]", "}"))
                {
                    if (depth-- == 0) return k - 1;
                }
                else if (depth == 0 && Is(k, ";")) return k - 1;
            }
            return -1;
        }

        private bool Names(int first, int last, string name)
        {
            for (int k = first; k <= last; k++)
                if (Is(k, name)) return true;
            return false;
        }

        // An expression that gives a LinkPopupController, as far as one file shows: a popup the file
        // declares, a call or a cast that names the type, or one of those handed to Instantiate.
        private bool IsPopup(int first, int last)
        {
            if (first < 0 || first > last) return false;
            if (first == last) return Holds(first, true);
            for (int k = first; k <= last; k++)
                if (Is(k, "LinkPopupOverride") && IsMember(k) && SettingsAt(k) >= 0) return true;
            if (Is(last, "LinkPopupController") && Is(last - 1, "as")) return true;
            if (Is(first, "(") && Is(first + 1, "LinkPopupController") && Is(first + 2, ")")) return true;
            if (!Is(last, ")")) return false;

            int open = EnclosingOpen(last);
            if (open <= first) return false;
            if (Is(open - 1, ">") && Is(open - 2, "LinkPopupController")) return true; // GetComponent<LinkPopupController>()
            if (_popupMethods.Contains(Text(open - 1))) return true;
            if (!Is(open - 1, "Instantiate")) return false;

            var args = Arguments(open);
            return args != null && args.Count > 0 && IsPopup(args[0].First, args[0].Last);
        }

        // Where the call that ends at this ")" starts: "Object.Instantiate<T>(x)" at "Object".
        private int CallStart(int close)
        {
            int first = EnclosingOpen(close) - 1;
            if (Is(first, ">"))
            {
                while (first > 0 && !Is(first, "<")) first--;
                first--;
            }
            while (IsName(first) && IsAny(first - 1, ".", "?.") && IsName(first - 2)) first -= 2;
            return first;
        }

        private void Result(int name)
        {
            _results.Add(Text(name));
            _typedTokens.Add(name);
        }

        // "Wrapper result", "var result", "result =>" and "(a, result) =>".
        private bool IsVariableDeclaration(int i)
        {
            if (!IsVariable(i)) return false;
            if (Is(i + 1, "=>")) return true;

            if (IsVariable(i - 1) && IsAny(i + 1, ";", "=", ",", ")", "in", ":")) return true;
            if (IsAny(i - 1, ">", "]", "?") && IsAny(i + 1, ";", "=", ",", ")")) return true;
            if (!IsAny(i - 1, "(", ",") || !IsAny(i + 1, ",", ")")) return false;

            int close = i + 1;
            while (Is(close, ",") && IsVariable(close + 1)) close += 2;
            return Is(close, ")") && Is(close + 1, "=>");
        }

        private void Rewrite()
        {
            if (_suspectLine > 0)
            {
                // From that line on the tokens may be a string read as code, or code read as a string.
                if (_inScope)
                    _items.Add(new MigrationItem
                    {
                        Path = _path, Line = _suspectLine, Guide = "migrate-the-code",
                        Summary = "A string or a comment in an #if block here runs past the end of the block, so this " +
                                  "file cannot be read safely. It was left alone: migrate it by hand.",
                    });
                return;
            }

            for (int i = 0; i < _t.Count; i++)
            {
                var token = _t[i];
                if (token.Kind == CodeTokenKind.Literal)
                {
                    if (!_done[i]) Literal(i);
                    continue;
                }

                if (token.Kind == CodeTokenKind.Punctuation)
                {
                    if (token.Text == "{")
                    {
                        _depth++;
                        _blocks.Push(i);
                        if (_switches.Count > 0 && _switches.Peek().Open == i) _switches.Peek().Depth = _depth;
                    }
                    else if (token.Text == "}")
                    {
                        if (_switches.Count > 0 && _switches.Peek().Depth == _depth) _switches.Pop();
                        _depth--;
                        if (_blocks.Count > 0) _blocks.Pop();
                    }
                    else if ((token.Text == "==" || token.Text == "!=") && _inScope && !_done[i]) Comparison(i);
                    continue;
                }

                if (_done[i]) continue;
                string text = token.Text;

                if (text == "using") Using(i);
                else if (text == "switch") Switch(i);
                else if (text == "case") { if (_inScope) Case(i); }
                else if (text == "new") { if (_inScope) TypelessNew(i); }
                else if (text == "AlmediaLink") QualifiedName(i);
                else if (text == "Almedia") { if (_inScope && !IsMember(i) && !IsHostName(i) && Is(i + 1, ".")) EntryMember(i); }
                else if (text == "MockNotification") MockNotification(i);
                else if (OldEnums.Contains(text)) OldEnum(i);
                else if (Renames.ContainsKey(text)) Rename(i);
                else if (_inScope) Leftover(i);
                else if (_printsStatus) StatusMemberText(i);
            }

            FinishUsings();
        }

        // Names that have no replacement. They are reported, never changed.
        private void Leftover(int i)
        {
            string text = _t[i].Text;
            bool member = IsMember(i);

            if (text == "AlmediaScreenAvailability" && !IsMember(i) && !IsHostName(i) && !HostHasType("AlmediaStatus") && Is(i - 1, "new")
                && Is(i + 1, "(") && IsPlain(i - 1, i + 1))
            {
                Replace(i - 1, i, "new AlmediaStatus.Linked");
                Automatic(i, "new AlmediaScreenAvailability(...) → new AlmediaStatus.Linked(...), which carries the same flags");
            }
            else if (text == "AlmediaScreenAvailability" && !IsMember(i) && !IsHostName(i) && !HostHasType("AlmediaStatus")
                     && Is(i - 1, "(") && Is(i - 2, "default") && Is(i + 1, ")") && IsPlain(i - 2, i + 1))
            {
                Replace(i - 2, i + 1, "new AlmediaStatus.NotInitialized()");
                Done(i - 2, i + 1);
                Automatic(i, "default(AlmediaScreenAvailability) → new AlmediaStatus.NotInitialized(), whose flags are false");
            }
            else if (text == "AlmediaScreenAvailability" && !IsMember(i) && !IsHostName(i) && !HostHasType("AlmediaStatus"))
            {
                Replace(i, i, "AlmediaStatus");
                Automatic(i, "AlmediaScreenAvailability → AlmediaStatus, which carries the flags");
                if (IsValuelessMember(i) && Is(i + 2, ";") && IsInClass(i))
                    Insert(_t[i + 1].End, " = new AlmediaStatus.NotInitialized()");
                else if (Is(i + 1, "?") && IsVariable(i + 2))
                {
                    Replace(i + 1, i + 1, "");
                    Done(i + 1, i + 1);
                }
            }
            else if (text == "StatusExtensions" && !member && !IsHostName(i) && Is(i + 1, ".") && Is(i + 2, "FromString")
                     && FromString(i, i + 3)) { }
            else if (text == "InAppScreenResultType" && !member && !IsHostName(i)
                     && (IsVariable(i + 1) && _resultKinds.Contains(Text(i + 1))
                         || Is(i + 1, "?") && IsVariable(i + 2) && _resultKinds.Contains(Text(i + 2))))
            {
                Replace(i, Is(i + 1, "?") ? i + 1 : i, "AlmediaInAppScreenResult");
                Done(i, Is(i + 1, "?") ? i + 1 : i);
                Automatic(i, "InAppScreenResultType → AlmediaInAppScreenResult: the result is its own type now");
            }
            else if (RemovedTypes.TryGetValue(text, out var gone))
            {
                if (member || IsHostName(i)) { }
                else if (text == "NativeLogResponse") ManualOnce(i, "log", gone, "what-no-longer-compiles");
                else Manual(i, gone, "what-no-longer-compiles");
            }
            else if (RemovedMembers.TryGetValue(text, out gone))
            {
                if (member || Is(i + 1, "=")) Manual(i, gone, "what-no-longer-compiles");
            }
            else if (_usesSettings && member && text == "LinkPopupOverride" && SettingsAt(i) >= 0)
                Manual(i, "LinkPopupOverride is gone from the settings. Almedia.ShowLink() opens the popup assigned in " +
                          "Almedia > Settings: call it in place of the code that reads and shows the override.",
                    "opening-the-link-popup", $"{Entry}.ShowLink();");
            else if (_usesSettings && member && RemovedSettings.Contains(text) && SettingsAt(i) >= 0)
                Manual(i, $"{text} is gone from the settings asset.", "what-no-longer-compiles");
            else if (member) Member(i);
            else if (Holds(i, true) && IsAny(i + 1, ".", "?.") && Is(i + 2, "Show") && Is(i + 3, "("))
                PopupShow(i, i + 3);
            else if (Holds(i, false) && !HostOwns("NativeLogResponse") && IsAny(i + 1, ".", "?.") && IsName(i + 2))
                ManualOnce(i, "log", RemovedTypes["NativeLogResponse"], "what-no-longer-compiles");
            else if ((_results.Contains(text) || _likelyResults.Contains(text)) && Is(i + 1, "."))
                ResultMember(i);
            else if (IsNullable(i) && Is(i + 1, ".") && IsAny(i + 2, "HasValue", "Value") && !Is(i + 3, "(") && IsPlain(i, i + 2)
                     && NullableValue(i)) { }
            else if (IsNullable(i) && Is(i + 1, ".") && Is(i + 2, "GetValueOrDefault") && Is(i + 3, "(")
                     && (text == "value" ? NullableType(i) : _valueVariables.TryGetValue(text, out var nullable) ? nullable : null) is string held
                     && MatchingClose(i + 3) is int close && close > 0 && IsPlain(i, close))
            {
                string fallback = close == i + 4 ? FirstValue(held) : Slice(i + 4, close - 1);
                Replace(i, close, $"({text} ?? {fallback})");
                Done(i, close);
                Automatic(i, $"{text}.GetValueOrDefault() on a {held}, which is a class now and can be null itself → {text} ?? {fallback}");
            }
            else if (_valueVariables.TryGetValue(text, out var type) && ClosesIntCast(i - 1) && !IsAny(i + 1, ".", "?.", "->")
                     && !IsAny(i + 1, "(", "[") && IsPlain(i - 3, i))
            {
                Replace(i - 3, i, Number(type, text));
                Done(i - 3, i);
                Automatic(i, NumberText);
            }
            else if (_valueVariables.TryGetValue(text, out type) && ClosesIntCast(i - 1) && !IsAny(i + 1, ".", "?.", "->"))
                Manual(i, $"Cast of {text} to int. Its type, {type}, has no numeric value now.", "value-sets");
            else if (type == "AlmediaStatus" && NameCallEnd(i + 1) is int end && end > 0 && IsPlain(i, end))
            {
                Replace(i + 1, end, "?.GetType().Name");
                Done(i + 1, end);
                Automatic(i, StatusText);
            }
            else if (type == "AlmediaStatus" && IsPrinted(i, i))
            {
                Insert(_t[i].End, "?.GetType().Name");
                Automatic(i, StatusText);
            }
            else if (type == "AlmediaStatus" && Is(i + 1, ".") && Is(i + 2, "ToString"))
                ManualOnce(i, "status@" + _t[i].Line, StatusAsText, "status", $"{text}.GetType().Name");
        }

        // x.HasValue is x != null for the class, and x.Value is x.
        private bool NullableValue(int i)
        {
            string name = Text(i);
            string type = name == "value" ? NullableType(i) : _valueVariables.TryGetValue(name, out var t) ? t : null;
            if (type == null) return false;
            if (Is(i + 2, "HasValue"))
            {
                Replace(i, i + 2, $"({name} != null)");
                Done(i, i + 2);
            }
            else if (ClosesIntCast(i - 1) && IsPlain(i - 3, i))
            {
                Replace(i - 3, i + 2, Number(type, name));
                Done(i - 3, i + 2);
            }
            else
            {
                Replace(i + 1, i + 2, "");
                Done(i + 1, i + 2);
            }
            Automatic(i, $"{name}.{Text(i + 2)} on a {type}, which is a class now and can be null itself");
            return true;
        }

        // The type of the property whose setter this value is in.
        private string NullableType(int i)
        {
            for (int k = i; k >= 0; k--)
                if (IsVariable(k) && Is(k - 1, "?") && IsIn(k - 2, OldEnums) && Is(k + 1, "{") && MatchingClose(k + 1) > i) return Text(k - 2);
            return null;
        }

        // A status the project declares, written into text: it prints the name it printed before.
        private bool StatusMemberText(int i)
        {
            string name = Text(i);
            if (_done[i] || !IsMember(i) || !_host.StatusMembers.Contains(name) || _host.OtherMembers.Contains(name) || IsEntry(i - 2)
                || !IsOwnedStatus(i - 2))
                return false;
            if (NameCallEnd(i + 1) is int end && end > 0 && IsPlain(i, end))
            {
                Replace(i + 1, end, "?.GetType().Name");
                Done(i + 1, end);
            }
            else if (Is(i + 1, ".") && Is(i + 2, "ToString"))
            {
                ManualOnce(i, "status@" + _t[i].Line, StatusAsText, "status", $"{name}.GetType().Name");
                return true;
            }
            else if (ReceiverStart(i) is int start && start >= 0 && IsPrinted(start, i) && !Is(i + 1, "("))
                Insert(_t[i].End, "?.GetType().Name");
            else return false;
            Automatic(i, StatusText);
            return true;
        }

        private bool IsOwnedStatus(int receiver)
        {
            if (Is(receiver, "this")) return EnclosingType(receiver) is string type && _host.StatusOwners.Contains(type);
            if (!IsVariable(receiver) || IsMember(receiver) && !(Is(receiver - 1, ".") && Is(receiver - 2, "this"))) return false;
            string name = Text(receiver);
            if (_host.StatusOwners.Contains(name)) return true;
            for (int k = 1; k < _t.Count; k++)
            {
                if (!Is(k, name) || IsMember(k)) continue;
                if (IsVariableDeclaration(k) && _host.StatusOwners.Contains(Text(k - 1))) return true;
                if (Is(k - 1, "var") && Is(k + 1, "=") && Is(k + 2, "new") && _host.StatusOwners.Contains(Text(k + 3))) return true;
            }
            return false;
        }

        private string EnclosingType(int i)
        {
            for (int open = EnclosingOpen(i); open >= 0; open = EnclosingOpen(open))
            {
                if (!Is(open, "{")) continue;
                for (int k = open - 1; k >= 0 && !IsAny(k, ";", "{", "}"); k--)
                    if (IsAny(k, "class", "struct", "interface", "record") && IsName(k + 1) && !IsAny(k - 1, ":", ",")) return Text(k + 1);
            }
            return null;
        }

        // A handler of the flags event reads CanShowRewardHub and CanShowOffer, and a status has both.
        private bool IsFlagsParameter(int i) => IsAny(Before(i), "(", ",") && IsVariable(i + 1) && IsAny(i + 2, ")", ",");

        // "x = AlmediaLinkSDK.ScreenAvailability;" in a declaration: the status read then has the same flags.
        private bool IsFlagsLocal(int first)
        {
            int last = ExpressionEnd(first), declared = first - 3;
            return Is(last, "ScreenAvailability") && Is(last - 1, ".") && IsEntry(last - 2) && Is(last + 1, ";")
                   && Is(first - 1, "=") && IsVariable(first - 2) && IsAny(declared, "var", "AlmediaScreenAvailability")
                   && IsAny(declared - 1, ";", "{", "}") && !HostHasType("AlmediaStatus");
        }

        // Members that changed on a type the tool cannot see: it reads no types, only what the file names.
        private void Member(int i)
        {
            if (StatusMemberText(i)) return;
            int receiver = i - 2;
            switch (_t[i].Text)
            {
                case "Load":
                    if (IsResourcesPopup(i))
                        Manual(i, "2.0 keeps no link popup in a Resources folder, so this loads null. Almedia.ShowLink() opens the " +
                                  "popup assigned in Almedia > Settings: call it in place of the code that loads and shows a popup.",
                            "opening-the-link-popup", $"{Entry}.ShowLink();");
                    break;
                case "Show":
                    if (!Is(i + 1, "(")) break;
                    // GetComponent<LinkPopupController>().Show(), Instantiate(_prefab).Show()
                    if (Is(receiver, ")") && IsPopup(CallStart(receiver), receiver)) PopupShow(CallStart(receiver), i + 1);
                    else if (Is(receiver - 2, "this") && Is(receiver - 1, ".") && Holds(receiver, true))
                        PopupShow(receiver - 2, i + 1);
                    break;
                case "ShowNotifications":
                    if (Is(i + 1, "(") && _memberOwners.Contains("NotificationCardController"))
                        Manual(i, "NotificationCardController.ShowNotifications is gone. The SDK shows notifications itself. " +
                                  "For your own notification UI, derive from AlmediaNotificationsController.", "what-no-longer-compiles");
                    break;
                case "Populate":
                {
                    var args = Is(i + 1, "(") && _memberOwners.Contains("NotificationRowView") ? Arguments(i + 1) : null;
                    if (args != null && args.Count == 2)
                        Manual(i, "NotificationRowView.Populate takes only the notification now. Remove the icon.",
                            "what-no-longer-compiles", $"Populate({Slice(args[0].First, args[0].Last)})");
                    break;
                }
                case "Direction":
                    if (Is(receiver, "UIGradient")
                        && (_qualified[receiver] || !IsMember(receiver) && _importsTools && !HostOwns("UIGradient")))
                        Manual(i, "UIGradient.Direction is private now. Delete its use: the direction is set in the Inspector.",
                            "what-no-longer-compiles");
                    break;
                case "Error":
                    // results[0].Error.Code. A name alone is a result only where the file declares it one.
                    if (_usesResults && receiver >= 0 && (IsAny(receiver, ")", "]") || IsMember(receiver))
                        && (IsAny(i + 1, ".", "?.") && IsAny(i + 2, "Code", "Message") || IsAny(i + 1, "==", "!=") && Is(i + 2, "null")))
                        Manual(i, "If this is a screen result: only AlmediaInAppScreenResult.Failed carries Error. Test the type first.",
                            "screen-results", "if (result is AlmediaInAppScreenResult.Failed failed) { /* failed.Error */ }");
                    break;
            }
        }

        private bool IsHostName(int i) => !_qualified[i] && HostOwns(Text(i));

        // The type keeps its old name here, but the namespace in front of it is already rewritten.
        private void ReportNamespace(int type)
        {
            if (!_qualified[type]) return;
            int first = _chainStart[type];
            string mapped = IsIn(type, MovedTypes) ? "AlmediaSDK" : Namespaces[Join(first, type - 2)];
            Automatic(first, $"{Join(first, type)} → {mapped}.{Text(type)}");
        }

        #region Namespaces

        private void Using(int i)
        {
            int first = i + 1;
            if (!IsName(first) || Is(first, "static")) return;
            if (Is(first + 1, "="))
            {
                Alias(first);
                return;
            }

            string name = DottedName(first, out int last);
            if (!Is(last + 1, ";")) return; // a using declaration

            var directive = new UsingDirective
            {
                First = Is(i - 1, "global") ? i - 1 : i, Last = last + 1, Branch = _t[i].Branch,
                Block = _blocks.Count > 0 ? _blocks.Peek() : -1, Namespace = name,
            };
            _usings.Add(directive);
            if (!Namespaces.TryGetValue(name, out var mapped) || !IsPlain(directive.First, directive.Last)) return;

            Done(first, last);
            if (_host.Reaches(_path, directive.Namespace))
            {
                // The project has its own types in this namespace, so the using stays.
                _neededUsings.Add(mapped);
                return;
            }

            directive.Old = directive.Namespace;
            directive.Namespace = mapped;
            directive.Mapping = Replace(first, last, mapped);
            directive.Item = Automatic(first, $"using {directive.Old} → using {mapped}");
        }

        // "using Models = AlmediaLink.Models;". The names written through it are not read, so it is only reported.
        private void Alias(int name)
        {
            string old = DottedName(name + 2, out int last);
            if (!Is(last + 1, ";") || !Namespaces.TryGetValue(old, out var mapped) || _host.Reaches(_path, old)) return;

            Manual(name, $"{Text(name)} is an alias of the removed namespace {old}. Point it at {mapped}. Names written " +
                         "through an alias are not migrated: fix what stops compiling then.",
                "migrate-the-code", $"using {Text(name)} = {mapped};");
        }

        // AlmediaLink.Models.AlmediaStatus, using static AlmediaLink.AlmediaLinkSDK, an alias of a type.
        private void QualifiedName(int i)
        {
            int last = NamespaceEnd(i);
            if (last < 0 || !IsPlain(i, last + 2)) return; // the host's own namespace

            int type = last + 2;
            string name = Join(i, last);
            string mapped = IsIn(type, MovedTypes) ? "AlmediaSDK" : Namespaces[name];

            Replace(i, last, mapped);
            Done(i, last);
            _qualified[type] = true;
            _chainStart[type] = i;
            // A type that is renamed or rewritten as well reports the change itself.
            if (!Renames.ContainsKey(Text(type)) && Text(type) != "MockNotification" && (!_done[type] || _kept.Contains(type)))
                Automatic(i, $"{name}.{Text(type)} → {mapped}.{Text(type)}");
        }

        private void FinishUsings()
        {
            // A using that became a copy of another one goes. One in an #if branch is covered only by
            // a using outside #if or in the same branch.
            var kept = new List<UsingDirective>();
            bool Covered(string ns, int branch, int block)
                => kept.Exists(k => k.Namespace == ns && (k.Branch == 0 || k.Branch == branch)
                                    && (k.Block < 0 || k.Block == block));

            foreach (var directive in _usings)
                if (directive.Mapping == null) kept.Add(directive);
            for (int pass = 0; pass < 2; pass++)
            {
                foreach (var directive in _usings)
                {
                    if (directive.Mapping == null || directive.Branch == 0 != (pass == 0)) continue;
                    if (Covered(directive.Namespace, directive.Branch, directive.Block)) RemoveUsing(directive);
                    else kept.Add(directive);
                }
            }

            // Code in a namespace under AlmediaLink saw the old types without a using.
            if (_nested && _usesSdkTypes) _neededUsings.Add("AlmediaSDK");

            int added = 0;
            foreach (string ns in _neededUsings)
            {
                if (Covered(ns, 0, -1)) continue;

                var anchor = kept.FindLast(k => k.Branch == 0 && k.Block < 0 && k.Last > 0);
                string newline = _s.Contains("\r\n") ? "\r\n" : _s.Contains("\n") || !_s.Contains("\r") ? "\n" : "\r";
                MigrationItem item;
                if (anchor != null)
                {
                    int start = _t[anchor.First].Start, lineStart = start;
                    while (lineStart > 0 && (_s[lineStart - 1] == ' ' || _s[lineStart - 1] == '\t')) lineStart--;
                    Insert(_t[anchor.Last].End, newline + _s.Substring(lineStart, start - lineStart) + $"using {ns};");
                    item = Automatic(anchor.Last, $"using {ns} added");
                    item.LineAfter = ++added; // under the anchor and the usings added before this one
                }
                else if (!_usings.Exists(u => u.Block < 0) && _t.Count > 0 && _t[0].Branch == 0 && !Is(0, "extern"))
                {
                    Insert(_t[0].Start, $"using {ns};" + newline + newline);
                    item = Automatic(0, $"using {ns} added");
                    item.LineAfter = 2 * added++; // each comes with an empty line
                }
                else
                {
                    if (_t.Count > 0) Manual(0, $"Add \"using {ns};\" to this file.", "migrate-the-code", $"using {ns};");
                    continue;
                }
                item.Code = "";
                item.CodeAfter = $"using {ns};";
                kept.Add(new UsingDirective { Namespace = ns });
            }
        }

        private void RemoveUsing(UsingDirective directive)
        {
            _edits.Remove(directive.Mapping);
            int start = _t[directive.First].Start, end = _t[directive.Last].End;

            int lineStart = start;
            while (lineStart > 0 && (_s[lineStart - 1] == ' ' || _s[lineStart - 1] == '\t')) lineStart--;
            int lineEnd = end;
            while (lineEnd < _s.Length && (_s[lineEnd] == ' ' || _s[lineEnd] == '\t')) lineEnd++;
            int next = lineEnd;
            if (next < _s.Length && _s[next] == '\r') next++;
            if (next < _s.Length && _s[next] == '\n') next++;

            bool first = lineStart == 0 || _s[lineStart - 1] == '\n' || _s[lineStart - 1] == '\r';
            if (first && next > lineEnd) Delete(lineStart, next);
            // A comment after it stays, and moves up to where the using was.
            else Delete(start, first ? lineEnd : end);

            directive.Item.Summary = $"using {directive.Old} removed: using {directive.Namespace} is already there";
            directive.Item.Code = _s.Substring(start, end - start);
            directive.Item.CodeAfter = "";
        }

        #endregion

        #region Types and members

        private void Rename(int i)
        {
            string text = _t[i].Text;
            if (IsMember(i)) return;

            bool distinctive = Distinctive.Contains(text);
            if (!_inScope) return;
            // A plain name is the SDK's only where its namespace is in sight.
            if (!distinctive && !_qualified[i] && !_importsModels) return;
            if (IsHostName(i))
            {
                if (!IsTypeDeclaration(i))
                    ManualOnce(i, text, $"This project has its own {text}, so the SDK's cannot be told apart here. " +
                                        $"Rename the SDK's {text} to {Renames[text]} by hand.", "api-mapping");
                return;
            }
            // "PlacementType = x" and "PlacementType: x" name a member or a parameter.
            if (!distinctive && (Is(i + 1, "=") || Is(i + 1, ":") && IsAny(i - 1, "(", ","))) return;

            if (text == "AlmediaLinkEditorMock" && DeleteAttPrompt(i)) return;

            string renamed = Renames[text];
            if (!_qualified[i] && HostHasType(renamed))
            {
                // Renamed alone, the code would compile against the project's type.
                string full = NewNamespace(renamed) + "." + renamed;
                Replace(i, i, full);
                Automatic(i, $"{text} → {full}: this project has its own {renamed}");
                if (text == "AlmediaLinkSDK") EntryMember(i, true);
                else if (text == "AlmediaLinkEditorMock") MockCall(i);
                return;
            }

            if (Is(Before(i), "(") && Is(Before(i) - 1, "nameof") && Is(i + 1, ")") && !_qualified[i] && IsPlain(Before(i) - 1, i + 1))
            {
                Replace(Before(i) - 1, i + 1, $"\"{text}\"");
                Done(Before(i) - 1, i + 1);
                Automatic(i, $"nameof({text}) → \"{text}\", the text it gave");
                return;
            }

            bool spelledOut = !_qualified[i] && renamed == "Almedia" && Entry != renamed;
            Replace(i, i, spelledOut ? Entry : renamed);
            Automatic(i, spelledOut ? $"{text} → {Entry}: this project has its own {renamed}" : $"{text} → {renamed}");
            if (MovedTypes.Contains(text) && !_qualified[i]) _neededUsings.Add("AlmediaSDK");
            if (Is(Before(i), "(") && Is(Before(i) - 1, "nameof") && Is(i + 1, ")"))
                Manual(i, $"nameof({text}) was \"{text}\" and is \"{renamed}\" now. Keep the old text if it is saved or sent.",
                    "api-mapping", $"\"{text}\"");

            if (text == "AlmediaLinkSDK") EntryMember(i, true);
            else if (text == "AlmediaLinkEditorMock") MockCall(i);
        }

        // The mock emitted a prompt the SDK no longer has, so the statement goes.
        private bool DeleteAttPrompt(int type)
        {
            int end = type + 5;
            if (_qualified[type] || !Is(type + 1, ".") || !Is(type + 2, "EmitShowATTPrePrompt") || !Is(type + 3, "(")
                || !Is(type + 4, ")") || !Is(end, ";") || !IsAny(type - 1, ";", "{", "}") || !IsPlain(type, end))
                return false;

            int start = _t[type].Start, stop = _t[end].End;
            int lineStart = _s.LastIndexOf('\n', Math.Max(start - 1, 0)) + 1, lineEnd = _s.IndexOf('\n', stop);
            if (lineEnd < 0) lineEnd = _s.Length;
            if (string.IsNullOrWhiteSpace(_s.Substring(lineStart, start - lineStart))
                && string.IsNullOrWhiteSpace(_s.Substring(stop, lineEnd - stop)))
            {
                start = lineStart;
                stop = Math.Min(lineEnd + 1, _s.Length);
            }
            Automatic(type + 2, "EmitShowATTPrePrompt() removed: the SDK has no ATT prompt");
            Delete(start, stop);
            Done(type, end);
            return true;
        }

        private static string NewNamespace(string type)
            => type == "AlmediaEditorMock" ? "AlmediaSDK.Editor.Testing"
                : type.StartsWith("AlmediaSettings", StringComparison.Ordinal) && type != "AlmediaSettings" || type == "AlmediaBuildPostProcessor"
                    ? "AlmediaSDK.Editor" : "AlmediaSDK";

        // "enum PlacementType" and what its body holds, such as a constructor: there the name is the
        // project's own type, and nothing is the SDK's.
        private bool IsTypeDeclaration(int i)
        {
            if (IsTypeKeyword(i - 1)) return true;
            for (int open = EnclosingOpen(i); open >= 0; open = EnclosingOpen(open))
            {
                if (!Is(open, "{")) continue;
                for (int k = open - 1; k > 0 && !IsAny(k, ";", "{", "}"); k--)
                    if (Is(k, Text(i)) && IsTypeKeyword(k - 1)) return true;
            }
            return false;
        }

        private bool IsTypeKeyword(int i) => IsAny(i, "class", "struct", "interface", "record", "enum");

        // "PlacementType PlacementType;": the second one is a name the host chose.
        private bool IsDeclaredName(int i)
        {
            bool afterType = IsAny(i - 1, ">", "]", "?") || IsVariable(i - 1);
            return afterType && IsAny(i + 1, ";", "=", ",", ")", "{", "(", "=>");
        }

        private void OldEnum(int i)
        {
            if (!_inScope || IsMember(i)) return;

            string type = Text(i);
            if (PlainNames.Contains(type) && !_qualified[i] && !_importsModels) return;
            bool renames = Renames.ContainsKey(type);
            if (IsHostName(i))
            {
                if (renames) Rename(i);
                return;
            }

            int before = Before(i);
            if (Is(i + 1, "?") && (IsVariable(i + 2) || IsAny(i + 2, ")", ">", ",", "]")) && !IsAny(before, "is", "as") && IsPlain(i, i + 1))
            {
                Replace(i + 1, i + 1, "");
                Done(i + 1, i + 1);
            }
            if (IsSerializedField(i))
                // A scene saved the enum as a number, and Unity does not save the class. The field starts at its default.
                Manual(i, $"Field of type {type}, migrated to the new type. Unity does not save it, so a value set in the " +
                          "Inspector is lost and the field starts at its default value. Set it in code where it differed.", "value-sets");
            if (IsValuelessMember(i) && Is(i + 2, ";") && IsInClass(i) && IsPlain(i + 1, i + 2))
            {
                Insert(_t[i + 1].End, " = " + FirstValueAt(i));
                Automatic(i, $"{type} with no value → {FirstValue(type)}, the value the enum started at");
            }
            else if (IsValuelessMember(i))
                Manual(i, $"{type} with no value. The enum started at its first value; the class is null until you set it.",
                    "value-sets");
            else if (IsDefaulted(i) && !Is(EnclosingOpen(i), "("))
            {
                int value = Is(i + 2, "{") ? MatchingClose(i + 2) + 2 : i + 3;
                Replace(value, value, FirstValueAt(i));
                Done(value, value);
                Automatic(i, $"{type} = default → {FirstValue(type)}, the value default gave the enum");
            }
            else if (IsDefaulted(i) && DefaultParameter(i + 3, i + 2, FirstValueAt(i), true)) { }
            else if (IsDefaulted(i))
                // A parameter can only default to a constant, and the new values are not.
                Manual(i, $"{type} set to default, which is null now. For the enum it was {type}.{FirstValues[type]}.",
                    "value-sets");

            if (ClosesIntCast(before) && Is(i + 1, ".") && IsName(i + 2) && !_qualified[i] && IsPlain(before - 2, i + 2)
                && Array.IndexOf(Numbered[type], Text(i + 2)) is int number && number >= 0 && !Is(i + 3, "("))
            {
                Replace(before - 2, i + 2, number.ToString());
                Done(before - 2, i + 2);
                Automatic(i, $"(int){type}.{Text(i + 2)} → {number}, the number the enum gave");
                return;
            }
            if (ClosesIntCast(before))
                Manual(i, $"Cast of {type} to int. The new type has no numeric value.", "value-sets");
            else if (Is(before, "(") && Is(before - 1, "typeof") && Is(before - 2, "(") && Is(before - 4, ".") && Is(before - 5, "Enum")
                     && IsAny(before - 3, "GetValues", "GetNames") && Is(i + 1, ")") && Is(i + 2, ")") && !_qualified[i]
                     && IsPlain(Is(before - 6, ".") && Is(before - 7, "System") ? before - 7 : before - 5, i + 2))
            {
                int start = Is(before - 6, ".") && Is(before - 7, "System") ? before - 7 : before - 5;
                Replace(start, i + 2, Members(type, Is(before - 3, "GetNames")));
                Done(start, i + 2);
                Automatic(i, $"Enum.{Text(before - 3)}(typeof({type})) → the values 1.x had");
                return;
            }
            else if (Is(before, "(") && Is(before - 1, "typeof") && Is(before - 2, "(") && Is(before - 4, ".") && Is(before - 5, "Enum")
                     || Is(before, "<") && Is(i + 1, ">") && Is(before - 2, ".") && Is(before - 3, "Enum"))
                Manual(i, $"Enum method on {type}. The new type is a class, so this fails when it runs. Name the values you need.", "value-sets");
            else if (Is(before, "(") && Is(before - 1, "default") && Is(i + 1, ")") && !_qualified[i] && IsPlain(before - 1, i + 1))
            {
                Replace(before - 1, i + 1, FirstValueAt(i));
                Done(before - 1, i + 1);
                Automatic(i, $"default({type}) → {FirstValue(type)}, the value default gave the enum");
                return;
            }
            else if (Is(before, "(") && Is(before - 1, "default") && Is(i + 1, ")"))
                Manual(i, $"default({type}) is null now.", "value-sets");
            else if (Is(before, "(") && Is(i + 1, ")") && !IsAny(before - 1, "typeof", "nameof") && !_qualified[i]
                     && ChainEnd(i + 2) is int operand && operand >= 0 && IsPlain(before, operand))
            {
                Replace(before, operand, FromNumber(type, Slice(i + 2, operand)));
                Done(before, operand);
                Automatic(i, $"({type}) on a number → the value with that number in 1.x");
                return;
            }
            else if (Is(before, "(") && Is(i + 1, ")") && !IsAny(before - 1, "typeof", "nameof")
                     && (IsVariable(i + 2) || IsLiteral(i + 2) || Is(i + 2, "(")))
                Manual(i, $"Cast to {type}. The new type has no numeric value, so a cast from a number does not compile.", "value-sets");

            if (Is(i + 1, ".") && IsName(i + 2)) EnumMember(i, before);
            if (renames && !_done[i]) Rename(i);
        }

        private void EnumMember(int i, int before)
        {
            string type = Text(i), member = Text(i + 2);
            string renamed = Renames.TryGetValue(type, out var to) ? to : type;

            if (type != "AlmediaStatus")
            {
                if (Is(i + 3, "=>") && IsAny(before, "{", ","))
                    Manual(i, $"{type}.{member} is not a constant now and cannot be a switch arm.", "value-sets",
                        $"var value when value == {renamed}.{member} => ...");
                else if (DefaultParameter(i, before, $"{renamed}.{member}")) { }
                else if (ConstantUse(i, before) is string use)
                    Manual(i, $"{type}.{member} is not a constant now and cannot be {use}", "value-sets");
                return;
            }

            if (member == "FromString")
            {
                if (!FromString(i, i + 3)) Manual(i, "AlmediaStatus.FromString is gone.", "status");
                return;
            }
            if (!Statuses.Contains(member) || Is(before, "new")) return;

            if (IsAny(i + 3, "==", "!=") || IsAny(before, "==", "!="))
                Manual(i, $"AlmediaStatus.{member} is a class now and cannot be compared as a value.", "status",
                    $"x is AlmediaStatus.{member}");
            else if (EqualityCall(i, before) == "Equals" && Is(i + 3, ")") && Is(before - 2, ".") && IsVariable(before - 3)
                     && !IsMember(before - 3) && IsPlain(before - 3, i + 3))
            {
                Replace(before - 3, i + 3, $"({Text(before - 3)} is AlmediaStatus.{member})");
                Done(before - 3, i + 3);
                Automatic(i, $"Equals(AlmediaStatus.{member}) → is AlmediaStatus.{member}");
            }
            else if (EqualityCall(i, before) is string call)
            {
                // Equal to the enum value meant any status of that kind. A created one equals only its own flags.
                bool equal = EqualityCalls[call], assert = _usesNUnit && call.StartsWith("Are", StringComparison.Ordinal);
                string status = $"AlmediaStatus.{member}";
                Manual(i, $"{status} is a class now, and a created one equals only a status with the same flags. Test the type.",
                    "status",
                    assert ? $"Assert.{(equal ? "IsInstanceOf" : "IsNotInstanceOf")}<{status}>(actual)"
                    : call == "EqualTo" ? $"Is.InstanceOf<{status}>()"
                    : $"x {(equal ? "is" : "is not")} {status}");
            }
            else if (Is(before, "=") && DefaultParameter(i, before, Created(member))) { }
            else if (IsAny(before, "(", ",", "=", "return", "?", ":", "=>", "[", "{", "??")
                     && IsAny(i + 3, ")", ",", ";", ":", ".", "]", "}", "?", "??")
                     && !(Is(before, "(") && IsAny(before - 1, "typeof", "nameof")))
            {
                string arguments = member == "Linked" ? "true, true" : member == "NotAvailable" ? "\"\"" : "";
                Manual(i, $"AlmediaStatus.{member} is a class now, not a value. Create one, or test with a type pattern.",
                    "status", $"new AlmediaStatus.{member}({arguments})");
            }
        }

        // The call that compares the status at i with something, where the status is a whole argument of it.
        private string EqualityCall(int i, int before)
        {
            int open = EnclosingOpen(i);
            bool argument = IsAny(before, "(", ",") && IsAny(i + 3, ")", ",") && Is(open, "(");
            return argument && EqualityCalls.ContainsKey(Text(open - 1)) ? Text(open - 1) : null;
        }

        // Where C# takes only a constant, as the end of a sentence. Null anywhere else.
        private string ConstantUse(int i, int before)
        {
            int open = EnclosingOpen(i);
            if (Is(open, "(") && OpensAttribute(EnclosingOpen(open))) return "an attribute argument.";
            if (!Is(before, "=")) return null;

            for (int k = before - 1; k >= 0 && !IsAny(k, ";", "{", "}", "(", ")"); k--)
                if (Is(k, "const")) return "the value of a const. Drop const, or make the field static readonly.";

            // "Type name = value" in the parameters of a method. The head of a for or a using starts with a keyword.
            bool parameter = IsVariable(before - 1) && (IsVariable(before - 2) || IsAny(before - 2, ">", "]", "?"))
                             && Is(open, "(") && (IsVariable(open - 1) || Is(open - 1, ">"));
            return parameter ? "a default parameter value. Default to null and set the value in the method." : null;
        }

        // A field Unity may serialize, or the field behind a property marked [field: SerializeField].
        private bool IsSerializedField(int i)
        {
            int typeStart = Before(i) + 1, name = i + 1;
            if (Is(typeStart - 1, "<") && Is(i + 1, ">"))
            {
                // List<T>, System.Collections.Generic.List<T>
                typeStart -= 2;
                name = i + 2;
                while (Is(typeStart - 1, ".") && IsName(typeStart - 2)) typeStart -= 2;
            }
            if (Is(name, "[") && Is(name + 1, "]")) name += 2;
            bool property = Is(name + 1, "{");
            if (!IsVariable(name) || !property && !IsAny(name + 1, ";", "=", ",")) return false;

            bool isPublic = false, hasAttribute = false, onField = false;
            for (int k = typeStart - 1; k >= 0; k--)
            {
                if (IsAny(k, "static", "const", "readonly")) return false;
                if (Is(k, "public")) isPublic = true;
                else if (IsAny(k, "private", "protected", "internal", "new", "volatile", "virtual", "override", "sealed")) continue;
                else if (Is(k, "]"))
                {
                    int open = k;
                    while (open > 0 && !Is(open, "[")) open--;
                    for (int a = open; a < k; a++)
                    {
                        if (Is(a, "NonSerialized")) return false;
                        if (!Is(a, "SerializeField")) continue;
                        hasAttribute = true;
                        if (Is(open + 1, "field") && Is(open + 2, ":")) onField = true;
                    }
                    k = open;
                }
                else break;
            }
            return property ? onField : isPublic || hasAttribute;
        }

        // "AlmediaStatus _last;" in a class, or an auto-property with no initializer.
        private bool IsValuelessMember(int i)
        {
            if (!IsVariable(i + 1) || !IsInTypeBody(i)) return false;
            if (IsAny(i + 2, ";", ",")) return true;
            if (!Is(i + 2, "{") || !Is(i + 3, "get") || !Is(i + 4, ";")) return false;
            return !Is(MatchingClose(i + 2) + 1, "=");
        }

        // A field initializer is allowed in a class, not in a struct.
        private bool IsInClass(int i)
        {
            int open = EnclosingOpen(i);
            for (int k = open - 1; k >= 0 && !IsAny(k, ";", "{", "}"); k--)
                if (IsTypeKeyword(k)) return IsAny(k, "class", "record") && !Is(k + 1, "struct");
            return false;
        }

        // "AlmediaStatus last = default", and an auto-property that starts the same way.
        private bool IsDefaulted(int i)
        {
            if (!IsVariable(i + 1)) return false;
            int assign = Is(i + 2, "{") ? MatchingClose(i + 2) + 1 : i + 2;
            return assign > i && Is(assign, "=") && Is(assign + 1, "default") && !Is(assign + 2, "(");
        }

        // Written with the namespace where the type at i is.
        private string FirstValueAt(int i)
        {
            string value = FirstValue(Text(i));
            if (!_qualified[i]) return value;
            return value.StartsWith("new ", StringComparison.Ordinal) ? "new AlmediaSDK." + value.Substring(4) : "AlmediaSDK." + value;
        }

        private const string NumberText = "(int) → the number the enum gave, -1 for a value 1.x did not have";

        // What follows a status to give the number the enum gave, -1 for null.
        private static string StatusNumber()
        {
            var text = new StringBuilder(" switch { ");
            var members = Numbered["AlmediaStatus"];
            for (int n = 0; n < members.Length; n++) text.Append($"AlmediaStatus.{members[n]} _ => {n}, ");
            return text.Append("_ => -1 })").ToString();
        }

        // "Type name = value" in the parameters of a method with a block body: the parameter defaults to null,
        // and the method's first statement gives it the value when it is null.
        private bool DefaultParameter(int value, int assign, string replacement, bool single = false)
        {
            int name = assign - 1, open = EnclosingOpen(value), last = single ? value : value + 2;
            if (!Is(assign, "=") || !IsVariable(name) || !Is(open, "(") || !IsVariable(open - 1) || !IsAny(last + 1, ",", ")")) return false;
            if (!IsPlain(assign, last)) return false;
            int close = MatchingClose(open);
            if (!Is(close + 1, "{") || !SameBranch(close, close + 1)) return false;

            Replace(assign + 1, last, "null");
            Done(assign + 1, last);
            Insert(_t[close + 1].End, $" {Text(name)} ??= {replacement};");
            Automatic(value, $"{Text(name)} defaults to null and is set to {replacement} in the method: a parameter takes only a constant");
            return true;
        }

        // A number literal, or names joined by dots: the last token, or -1.
        private int ChainEnd(int first)
        {
            if (IsLiteral(first) && char.IsDigit(Text(first)[0])) return first;
            if (!IsVariable(first) && !Is(first, "this") || IsAny(first, "null", "true", "false", "default")) return -1;
            int k = first;
            while (Is(k + 1, ".") && IsName(k + 2)) k += 2;
            return IsAny(k + 1, "(", "[", "?.", "++", "--") ? -1 : k;
        }

        // The value that had this number in 1.x, null for any other number.
        private static string FromNumber(string type, string number)
        {
            string renamed = Renames.TryGetValue(type, out var to) ? to : type;
            var members = Numbered[type];
            var text = new StringBuilder($"({number} switch {{ ");
            for (int n = 0; n < members.Length; n++)
            {
                string value = type == "AlmediaStatus" ? Created(members[n]) : $"{renamed}.{members[n]}";
                text.Append(n == 0 ? $"{n} => ({renamed}){value}, " : $"{n} => {value}, ");
            }
            return text.Append("_ => null })").ToString();
        }

        // What Enum.GetValues or Enum.GetNames gave for the enum, in its order.
        private static string Members(string type, bool names)
        {
            string renamed = Renames.TryGetValue(type, out var to) ? to : type;
            var members = Numbered[type];
            if (names) return "new[] { " + string.Join(", ", Array.ConvertAll(members, m => $"\"{m}\"")) + " }";
            if (type == "AlmediaStatus")
                return "new AlmediaStatus[] { " + string.Join(", ", Array.ConvertAll(members, Created)) + " }";
            return $"new {renamed}[] {{ " + string.Join(", ", Array.ConvertAll(members, m => $"{renamed}.{m}")) + " }";
        }

        // The wire names FromString took, and NotInitialized for anything else.
        private bool FromString(int first, int open)
        {
            var args = Is(open, "(") ? Arguments(open) : null;
            if (args == null || args.Count != 1 || !IsPlain(first, open)) return false;

            var text = new StringBuilder(" switch { ");
            text.Append("\"notInitialized\" => (AlmediaStatus)new AlmediaStatus.NotInitialized(), ");
            text.Append("\"eligible\" => new AlmediaStatus.Eligible(), \"linked\" => new AlmediaStatus.Linked(true, true), ");
            text.Append("\"notAvailable\" => new AlmediaStatus.NotAvailable(\"\"), \"blocked\" => new AlmediaStatus.Blocked(), ");
            text.Append("\"disabled\" => new AlmediaStatus.Disabled(), _ => new AlmediaStatus.NotInitialized() })");
            int close = MatchingClose(open);
            Replace(first, open, "(");
            Replace(close, close, text.ToString());
            Done(first, open);
            Done(close, close);
            Automatic(first, "FromString(...) → a switch on the names it took");
            return true;
        }

        // The number the enum gave for the value in a variable, -1 for a value 1.x did not have.
        private static string Number(string type, string variable)
        {
            if (type == "AlmediaStatus") return "(" + variable + StatusNumber();
            string renamed = Renames.TryGetValue(type, out var to) ? to : type;
            var members = Numbered[type];
            var text = new StringBuilder("(");
            for (int n = 0; n < members.Length; n++) text.Append($"{variable} == {renamed}.{members[n]} ? {n} : ");
            return text.Append("-1)").ToString();
        }

        private static string FirstValue(string type)
        {
            string first = FirstValues[type];
            return type == "AlmediaStatus" ? $"new AlmediaStatus.{first}()" : $"{(Renames.TryGetValue(type, out var to) ? to : type)}.{first}";
        }

        private const string StatusText = "status as text → GetType().Name, the name it printed before";

        private const string StatusAsText = "As text a status now includes its data, for example " +
                                            "Linked(canShowRewardHub: True, canShowOffer: False). GetType().Name gives the bare name.";

        // old: written against AlmediaLinkSDK. Almedia.X in the same file is code for the new API already.
        // Code written for a call with its namespace has the namespace too.
        private void EntryMember(int type, bool old = false)
        {
            _sdk = _qualified[type] ? "AlmediaSDK." : "";
            try { EntryMemberOf(type, old); }
            finally { _sdk = ""; }
        }

        private void EntryMemberOf(int type, bool old)
        {
            int member = type + 2;
            if (!Is(type + 1, ".") || !IsName(member)) return;

            switch (Text(member))
            {
                case "CurrentStatus":
                    Replace(member, member, "Status");
                    Automatic(member, "CurrentStatus → Status");
                    if (NameCallEnd(member + 1) is int end && end > 0 && IsPlain(member + 1, end))
                    {
                        Replace(member + 2, end, "GetType().Name");
                        Done(member + 1, end);
                        Automatic(member, StatusText);
                    }
                    else if (Is(member + 1, ".") && Is(member + 2, "ToString"))
                        Manual(member, StatusAsText, "status", $"{Entry}.Status.GetType().Name");
                    else if (old && IsPrinted(type, member))
                    {
                        Insert(_t[member].End, ".GetType().Name");
                        Automatic(member, StatusText);
                    }
                    else if (ClosesIntCast(Before(type)) && IsPlain(Before(type) - 2, Before(type)) && !IsAny(member + 1, ".", "?.", "("))
                    {
                        Replace(Before(type) - 2, Before(type), "(");
                        Insert(_t[member].End, StatusNumber().Replace("AlmediaStatus.", _sdk + "AlmediaStatus."));
                        Automatic(member, NumberText);
                    }
                    else if (ClosesIntCast(Before(type)))
                        Manual(member, "Cast of the status to int. AlmediaStatus is a class now and has no numeric value.", "status");
                    break;
                case "ScreenAvailability":
                    if (Is(member + 1, ".") && IsAny(member + 2, "CanShowRewardHub", "CanShowOffer"))
                    {
                        Replace(member, member, "Status");
                        Automatic(member, $"ScreenAvailability.{Text(member + 2)} → Status.{Text(member + 2)}");
                    }
                    else if (!Is(member + 1, "(") && !HostHasType("AlmediaStatus"))
                    {
                        Replace(member, member, "Status");
                        Automatic(member, "ScreenAvailability → Status, which carries the flags");
                    }
                    else
                        Manual(member, "ScreenAvailability is gone. Read CanShowRewardHub and CanShowOffer on Almedia.Status.",
                            "status", $"{Entry}.Status.CanShowRewardHub");
                    break;
                case "NotAvailableReason":
                    if (!Reason(type, member))
                        Manual(member, "NotAvailableReason is gone. The reason is on AlmediaStatus.NotAvailable.",
                            "status", $"({Entry}.Status as AlmediaStatus.NotAvailable)?.Reason");
                    break;
                case "OnScreenAvailabilityChanged":
                    if (IsAny(member + 1, "+=", "-=") && !HostHasType("AlmediaStatus"))
                    {
                        Replace(member, member, "OnStatusChanged");
                        Automatic(member, "OnScreenAvailabilityChanged → OnStatusChanged, which carries the flags. The handler now runs on every status " +
                                          "change too, and when Initialize resets the status");
                    }
                    else
                        Manual(member, "OnScreenAvailabilityChanged is gone. Almedia.OnStatusChanged also fires when a flag changes; " +
                                       "its handler takes an AlmediaStatus.",
                            "event-differences", $"{Entry}.OnStatusChanged += status => {{ /* status.CanShowRewardHub, status.CanShowOffer */ }};");
                    break;
                case "Engage":
                    if (!Engage(type, member))
                        Manual(member, "Engage() is gone. StartLinking() starts linking for a player who can link, as Engage() did, " +
                                       "and ShowRewardHub() opens the reward hub.",
                            "starting-linking",
                            $"var status = {Entry}.Status;\nif (status.CanShowLink) {Entry}.StartLinking({Placement});\nelse if (status.CanShowRewardHub) {Entry}.ShowRewardHub();");
                    break;
                default:
                    return;
            }
            Done(member, member);
        }

        // The reason was null unless the status was NotAvailable, and so is this.
        private bool Reason(int type, int member)
        {
            if (HostHasType("AlmediaStatus") || ClosesIntCast(Before(type))) return false;

            int start = _t[Before(type) + 1].Start, last = member;
            string read = $"Status as {_sdk}AlmediaStatus.NotAvailable)?.Reason";
            if (Is(member + 1, "."))
            {
                last = member + 2;
                if (Is(last, "ToString") && Is(last + 1, "(") && Is(last + 2, ")") && IsPlain(member, last + 2))
                {
                    Insert(start, "((");
                    Replace(member, last + 2, read + "?.ToString() ?? \"\")");
                    Done(member, last + 2);
                    Automatic(member, "NotAvailableReason → the Reason of AlmediaStatus.NotAvailable");
                    return true;
                }
                if (Is(last + 1, "(") || !IsPlain(member, last)) return false;
                if (Is(last, "HasValue")) Insert(start, "((");
                else if (Is(last, "Value")) Insert(start, "(");
                else return false;
                Replace(member, last, Is(last, "HasValue") ? read + " != null)" : read);
            }
            else
            {
                Insert(start, "(");
                Replace(member, member, read);
            }

            Done(member, last);
            Automatic(member, "NotAvailableReason → the Reason of AlmediaStatus.NotAvailable");
            return true;
        }

        // Engage() chose by the status. The call becomes an if that chooses the same way, where one fits.
        private bool Engage(int type, int member)
        {
            int first = Before(type) + 1, close = member + 2, before = first - 1, after = close + 1;
            if (!Is(member + 1, "(") || !Is(close, ")") || !SameBranch(before, after)) return false;

            string link = $"if ({Entry}.Status.CanShowLink) ";
            string hub = $" else if ({Entry}.Status.CanShowRewardHub) {Entry}.ShowRewardHub();";
            bool statement = Is(after, ";");

            if (statement && IsAny(before, ";", "{", "}", ":"))
            {
                Insert(_t[first].Start, link);
                Insert(_t[after].End, hub);
            }
            else if (statement && IsAny(before, ")", "else", "do"))
            {
                Insert(_t[first].Start, "{ " + link);
                Insert(_t[after].End, hub + " }");
            }
            else if (Is(before, "=>") && statement && IsMemberBody(before))
            {
                Replace(before, before, "{");
                Insert(_t[first].Start, link);
                Insert(_t[after].End, hub + " }");
            }
            else if (Is(before, "=>") && IsAny(after, ")", ",", ";") && IsLambda(before))
            {
                Insert(_t[first].Start, "{ " + link);
                Insert(_t[close].End, ";" + hub + " }");
            }
            else return false;

            Replace(member, member + 1, $"StartLinking({Placement}");
            Automatic(member, "Engage() → StartLinking() from the reward hub or ShowRewardHub(), by the status");
            return true;
        }

        private string Placement => (_sdk.Length > 0 || HostHasType("AlmediaPlacementType") ? "AlmediaSDK." : "") + "AlmediaPlacementType.RewardHub";

        // void F() => ...; and set => ...; take a block in place of the arrow. A lambda keeps its arrow.
        private bool IsMemberBody(int arrow)
        {
            if (IsAny(arrow - 1, "set", "add", "remove", "init")) return true;
            if (!Is(arrow - 1, ")")) return false;
            int name = EnclosingOpen(arrow - 1) - 1;
            return IsVariable(name);
        }

        // A generic method, F<T>() => ..., cannot be told from a lambda after a comparison.
        private bool IsLambda(int arrow)
            => !IsMemberBody(arrow) && !(Is(arrow - 1, ")") && Is(EnclosingOpen(arrow - 1) - 1, ">"));

        // The status ends up as text: in a string, next to a +, or handed to a call that prints.
        private bool IsPrinted(int first, int last)
        {
            int before = Before(first), after = last + 1;
            if (IsAny(after, ".", "?.", "->")) return false;
            if (Is(before, "+") || Is(after, "+")) return true;
            if (IsLiteral(before) && _t[before].Text.EndsWith("{", StringComparison.Ordinal)) return true;
            if (!IsAny(before, "(", ",") || !IsAny(after, ")", ",")) return false;

            int open = EnclosingOpen(first);
            string call = Is(open, "(") ? Text(open - 1) : "";
            return call.StartsWith("Log", StringComparison.Ordinal) || call.StartsWith("Append", StringComparison.Ordinal)
                   || call.StartsWith("Write", StringComparison.Ordinal) || call == "Format" || call == "Concat" || call == "Join";
        }

        private int NameCallEnd(int dot)
        {
            if (!Is(dot, ".") || !Is(dot + 1, "ToString") || !Is(dot + 2, "(")) return -1;
            if (Is(dot + 3, ")")) return dot + 3;
            bool general = IsLiteral(dot + 3) && (Text(dot + 3) == "\"G\"" || Text(dot + 3) == "\"g\"");
            return general && Is(dot + 4, ")") ? dot + 4 : -1;
        }

        // new("id", "title", "message", "popup") names no type, so nothing here tells what it creates.
        // Four arguments or more can be a notification. Arguments that cannot be counted may be four.
        private bool IsTypelessNew(int i)
        {
            if (!Is(i + 1, "(")) return false;
            var args = Arguments(i + 1);
            return args == null || args.Count >= 4;
        }

        private void TypelessNew(int i)
        {
            if (!_usesNotifications || !IsTypelessNew(i)) return;
            Manual(i, "new(...) without a type. If it creates a MockNotification: AlmediaNotification takes the timestamp " +
                      "before the presentation hint, so this can compile with the two swapped. Write the type and check the order.",
                "editor-mock");
        }

        private void PopupShow(int at, int open)
        {
            if (HostOwns("LinkPopupController")) return;

            int close = MatchingClose(open);
            string args = close > open + 1 ? Slice(open + 1, close - 1) : "";
            _unreadField = null;
            string origin = PopupOrigin(at, open - 3, 0);
            if (origin != null && close > open && SameBranch(at, close) && TakeAlong(at, open - 1))
            {
                Replace(at, open - 1, $"{Entry}.ShowLink");
                Done(at, open - 1);
                string summary = "LinkPopupController.Show() → Almedia.ShowLink(), which opens the popup assigned in Almedia > Settings";
                if (_host.PopupPrefabs.TryGetValue(origin, out var prefab))
                {
                    _linkPopupPrefab = prefab;
                    summary += $". The prefab in {origin.Substring(origin.LastIndexOf('.') + 1)} becomes that popup";
                }
                DeleteShownCopy(at);
                Automatic(at, summary);
                return;
            }
            Manual(at, "LinkPopupController.Show() is gone. Almedia.ShowLink() opens the popup assigned in Almedia > Settings; " +
                      "it does not open a popup placed in a scene." +
                      (_unreadField == null ? "" : $" Migrate reads your scenes and prefabs: where the prefab in {_unreadField} is " +
                                                   "one Prefab Variant of the LinkPopup, it becomes the Link Popup and this call becomes Almedia.ShowLink()."),
                "opening-the-link-popup", $"{Entry}.ShowLink({args});");
        }

        private const string Ours = "ours";

        private string PopupOrigin(int first, int last, int depth)
        {
            if (depth > 4 || first < 0 || first > last) return null;
            for (int k = first; k <= last; k++)
                if (Is(k, "LinkPopupOverride") && IsMember(k) && SettingsAt(k) >= 0 || IsResourcesPopup(k)) return Ours;

            if (first == last && IsVariable(first))
            {
                var held = HeldPopup(first);
                if (held.First < 0 || Is(held.First, "{")) return null;
                string found = null;
                foreach (var (valueFirst, valueLast) in Values(Text(first), held.First, held.Last))
                {
                    string origin = PopupOrigin(valueFirst, valueLast, depth + 1);
                    if (origin == null || found != null && found != origin) return null;
                    found = origin;
                }
                return found;
            }

            if (!Is(last, ")")) return null;
            int open = EnclosingOpen(last);
            if (open <= first || !Is(open - 1, "Instantiate")) return null;
            var args = Arguments(open);
            if (args == null || args.Count == 0) return null;
            var (argFirst, argLast) = args[0];
            if (argFirst == argLast && IsVariable(argFirst) && Is(HeldPopup(argFirst).First, "{"))
            {
                string key = EnclosingType(argFirst) + "." + Text(argFirst);
                if (_host.PopupPrefabs.ContainsKey(key)) return key;
                if (_host.PopupFieldsUnread && _host.PopupFields.ContainsKey(key)) _unreadField = Text(argFirst);
                return null;
            }
            return PopupOrigin(argFirst, argLast, depth + 1);
        }

        private const string BundledPath = "\"Prefabs/LinkPopup\"";

        // Resources.Load<LinkPopupController>("Prefabs/LinkPopup"): the popup 1.1 kept in its Resources folder, by its
        // path or by a constant of this file that holds it. Any other path loads a prefab of the game's own.
        private bool IsResourcesPopup(int load)
        {
            if (!Is(load, "Load") || !Is(load - 1, ".") || !Is(load - 2, "Resources") || !Is(load + 1, "<")
                || !Is(load + 2, "LinkPopupController") || !Is(load + 3, ">") || !Is(load + 4, "(") || !Is(load + 6, ")")
                || HostOwns("LinkPopupController")) return false;

            int path = load + 5;
            if (IsLiteral(path)) return Text(path) == BundledPath;
            for (int k = 0; k + 2 < _t.Count; k++)
                if (Is(k, Text(path)) && !IsMember(k) && Is(k + 1, "=") && IsLiteral(k + 2) && Text(k + 2) == BundledPath) return true;
            return false;
        }

        private (int First, int Last) HeldPopup(int i)
        {
            (int, int) found = (-1, -1);
            foreach (var held in _held)
                if (held.Popup && held.Name == Text(i) && i >= held.First && i <= held.Last) found = (held.First, held.Last);
            return found;
        }

        private List<(int First, int Last)> Values(string name, int first, int last)
        {
            var values = new List<(int, int)>();
            for (int k = first; k < last; k++)
                if (Is(k, name) && !IsMember(k) && Is(k + 1, "=") && ExpressionEnd(k + 2) is int end && end > k + 1)
                    values.Add((k + 2, end));
            return values;
        }

        // "var popup = Instantiate(_prefab);" made the copy that Show() opened. Used for nothing else, it goes.
        private void DeleteShownCopy(int at)
        {
            if (!IsVariable(at) || IsMember(at)) return;
            string name = Text(at);
            int open = EnclosingOpen(at);
            if (!Is(open, "{")) return;

            int declared = -1;
            for (int k = open + 1; k < at; k++)
                if (Is(k, name) && Is(k - 1, "var") && Is(k + 1, "=") && Is(k + 2, "Instantiate")) declared = k;
            if (declared < 0 || !Statement(declared, out int first, out int last) || first != declared - 1) return;
            for (int k = open + 1; k < MatchingClose(open); k++)
                if (k != declared && k != at && Is(k, name)) return;
            if (!TakeAlong(first, last)) return;

            DeleteStatement(first, last);
            Done(first, last);
            Automatic(declared, $"{name} was the copy that Show() opened: the statement is removed").CodeAfter = "";
        }

        // Code that goes as a whole takes the edits and the items inside it along: they have nothing left to change.
        // False where an edit reaches across its border.
        private bool TakeAlong(int first, int last)
        {
            int start = _t[first].Start, end = _t[last].End;
            bool Inside(Edit edit)
                => edit.Start >= start && edit.Start + edit.Length <= end && (edit.Length > 0 || edit.Start > start && edit.Start < end);

            foreach (var edit in _edits)
                if (!Inside(edit) && edit.Start < end && edit.Start + edit.Length > start) return false;
            _edits.RemoveAll(Inside);
            _items.RemoveAll(item => item.Position >= start && item.Position < end);
            return true;
        }

        // result.Error and result.Type, where no rule rewrites them.
        private void ResultMember(int i)
        {
            string name = Text(i);
            if (Is(i + 2, "Error") && _results.Contains(name) && !HostHasType("AlmediaInAppScreenResult")
                && !IsAny(i + 3, "(", "=") && IsPlain(i, i + 2))
            {
                Replace(i, i + 2, $"({name} as AlmediaInAppScreenResult.Failed)?.Error");
                Done(i, i + 2);
                Automatic(i, $"{name}.Error → the Error of AlmediaInAppScreenResult.Failed, null otherwise as before");
            }
            else if (Is(i + 2, "Error"))
                Manual(i, $"{name}.Error: only AlmediaInAppScreenResult.Failed carries Error. Test the type first.",
                    "screen-results", $"if ({name} is AlmediaInAppScreenResult.Failed failed) {{ /* failed.Error */ }}");
            else if (Is(i + 2, "Type"))
            {
                bool compared = IsAny(i + 3, "==", "!=") && Is(TypeAt(i + 4), "InAppScreenResultType");
                bool switched = Is(i - 1, "(") && Is(i - 2, "switch") && Is(i + 3, ")");
                bool text = Is(i + 3, ".") && Is(i + 4, "ToString") && Is(i + 5, "(") && Is(i + 6, ")");
                if (!compared && !switched && _results.Contains(name) && (text && IsPlain(i, i + 6) || IsPrinted(i, i + 2) && IsPlain(i, i + 2)))
                {
                    Replace(i + 1, text ? i + 6 : i + 2, ".GetType().Name");
                    Done(i + 1, text ? i + 6 : i + 2);
                    Automatic(i, $"{name}.Type as text → {name}.GetType().Name, the name it printed before");
                }
                else if (!compared && !switched && _results.Contains(name) && IsAny(i + 3, ")", ",", ";") && IsPlain(i, i + 2))
                {
                    Delete(_t[i].End, _t[i + 2].End);
                    Done(i + 1, i + 2);
                    Automatic(i, $"{name}.Type → {name}: the result is its own type now");
                }
                else if (!compared && !switched)
                    Manual(i, $"{name}.Type is gone. The class of the result is its type: test it with a type pattern, " +
                              "print it with GetType().Name.", "screen-results", $"{name}.GetType().Name");
            }
        }

        private void Literal(int i)
        {
            string text = _t[i].Text;
            if (text == "\"AlmediaLinkSettings\"" && Is(i - 1, "(") && Is(i + 1, ")") && IsLoadCall(i - 1))
            {
                Replace(i, i, "\"AlmediaSettings\"");
                Automatic(i, "\"AlmediaLinkSettings\" → \"AlmediaSettings\", the name of the settings asset now");
            }
            else if (text == "\"AlmediaLinkSettings\"")
                Manual(i, "The settings asset is named AlmediaSettings now.", "upgrade-the-package", "AlmediaSettings.Load()");
            else if (text.StartsWith("\"AlmediaLink.", StringComparison.Ordinal) && text.EndsWith("\"", StringComparison.Ordinal)
                     && NamesOldType(text.Substring(1, text.Length - 2)))
                Manual(i, "This string names a type of the removed AlmediaLink API.", "what-no-longer-compiles");
        }

        // Resources.Load(...) or Resources.Load<T>(...).
        private bool IsLoadCall(int open)
        {
            int name = open - 1;
            if (Is(name, ">"))
            {
                int angles = 0;
                for (; name > 0; name--)
                {
                    if (Is(name, ">")) angles++;
                    else if (Is(name, "<") && --angles == 0) break;
                }
                name--;
            }
            return Is(name, "Load") && Is(name - 1, ".") && Is(name - 2, "Resources");
        }

        // "AlmediaLink.AlmediaLinkSDK" or "AlmediaLink.Models.AlmediaStatus, AlmediaLink", as reflection takes
        // them. Any other string that starts with AlmediaLink, a log tag for one, is the project's own.
        private static bool NamesOldType(string name)
        {
            int comma = name.IndexOf(',');
            if (comma >= 0) name = name.Substring(0, comma);
            int dot = name.LastIndexOf('.');
            return dot > 0 && Namespaces.ContainsKey(name.Substring(0, dot)) && KnownTypes.Contains(name.Substring(dot + 1));
        }

        #endregion

        #region Statuses, results and value sets

        private void Comparison(int i)
        {
            int type = TypeAt(i + 1);
            if (!Is(type + 1, ".") || IsAny(type + 3, ".", "(") || _done[type]) return;
            // The project's own type of that name, or a comparison that #if cuts in two.
            if (type == i + 1 && HostOwns(Text(type)) || !SameBranch(i - 1, type + 2)) return;

            string op = _t[i].Text, pattern = op == "==" ? "is" : "is not";
            string member = Text(type + 2);

            if (Is(type, "AlmediaStatus") && Statuses.Contains(member))
            {
                Replace(i, i, Spaced(i, pattern));
                Done(type, type + 2);
                Automatic(i, $"{op} AlmediaStatus.{member} → {pattern} AlmediaStatus.{member}");
            }
            else if (Is(type, "InAppScreenResultType") && ScreenResults.Contains(member))
            {
                Done(type, type + 2);
                bool held = IsIn(i - 1, _resultKinds) && !IsMember(i - 1);
                if (held)
                {
                    Replace(i, i, Spaced(i, pattern));
                    Replace(type, type, "AlmediaInAppScreenResult");
                    Automatic(i, $"{op} InAppScreenResultType.{member} → {pattern} AlmediaInAppScreenResult.{member}");
                    return;
                }
                bool known = Is(i - 1, "Type") && Is(i - 2, ".") && IsIn(i - 3, _results) && !IsAny(i - 4, ".", "?.", "->")
                             && IsPlain(i - 3, i - 1);
                if (!known)
                {
                    _kept.Add(type);
                    Manual(i, "InAppScreenResultType is gone. Test the result with a type pattern.", "screen-results",
                        $"result {pattern} AlmediaInAppScreenResult.{member}");
                    return;
                }
                Delete(_t[i - 3].End, _t[i - 1].End);
                Replace(i, i, Spaced(i, pattern));
                Replace(type, type, "AlmediaInAppScreenResult");
                Automatic(i, $".Type {op} InAppScreenResultType.{member} → {pattern} AlmediaInAppScreenResult.{member}");
            }
        }

        private void Switch(int i)
        {
            if (!Is(i + 1, "(")) return;
            int close = MatchingClose(i + 1);
            if (close < 0 || !Is(close + 1, "{") || close == i + 2) return;
            _switches.Push(new SwitchScope
            {
                ExprStart = i + 2, ExprEnd = close - 1, Open = close + 1, Split = !SameBranch(i, close + 1),
            });
        }

        private void Case(int i)
        {
            int type = TypeAt(i + 1), member = type + 2;
            if (!IsName(type) || !Is(type + 1, ".") || !IsName(member)) return;

            string typeName = Text(type), memberName = Text(member);
            bool qualified = type > i + 1;
            if (!qualified && (HostOwns(typeName) || PlainNames.Contains(typeName) && !_importsModels)) return;

            bool valueSet = OldEnums.Contains(typeName) && typeName != "AlmediaStatus";
            if (Is(i - 1, "goto"))
            {
                if (valueSet || typeName == "AlmediaStatus" || typeName == "InAppScreenResultType")
                    Manual(i, $"goto case {typeName}.{memberName} needs a constant, and {typeName}.{memberName} is not one now.", "value-sets");
                return;
            }
            if (!IsAny(member + 1, ":", "when")) return;

            // The switch this case belongs to. Unknown when #if branches do not pair their brackets or pick the switch.
            var scope = _switches.Count > 0 && !_unbalanced && !_switches.Peek().Split ? _switches.Peek() : null;

            if (typeName == "AlmediaStatus" && Statuses.Contains(memberName))
            {
                Insert(_t[member].End, " _");
                Done(type, member);
                Automatic(type, $"case AlmediaStatus.{memberName} → case AlmediaStatus.{memberName} _");
            }
            else if (typeName == "InAppScreenResultType" && ScreenResults.Contains(memberName))
            {
                Done(type, member);
                bool held = scope != null && scope.ExprEnd == scope.ExprStart && IsIn(scope.ExprStart, _resultKinds);
                bool known = held || scope != null && scope.ExprEnd == scope.ExprStart + 2 && IsIn(scope.ExprStart, _results)
                             && Is(scope.ExprStart + 1, ".") && Is(scope.ExprEnd, "Type")
                             && IsPlain(scope.ExprStart, scope.ExprEnd);
                if (!known)
                {
                    _kept.Add(type);
                    Manual(type, "InAppScreenResultType is gone. Switch on the result and use type patterns.",
                        "screen-results", $"case AlmediaInAppScreenResult.{memberName} _:");
                    return;
                }
                if (!scope.TypeDropped && !held)
                {
                    string result = Text(scope.ExprStart);
                    Delete(_t[scope.ExprStart].End, _t[scope.ExprEnd].End);
                    Automatic(scope.ExprStart, $"switch ({result}.Type) → switch ({result})");
                }
                scope.TypeDropped = true;
                Replace(type, type, "AlmediaInAppScreenResult");
                Insert(_t[member].End, " _");
                Automatic(type, $"case InAppScreenResultType.{memberName} → case AlmediaInAppScreenResult.{memberName} _");
            }
            else if (valueSet)
            {
                string renamed = Renames.TryGetValue(typeName, out var to) ? to : typeName;
                if (Is(member + 1, ":") && scope != null && IsPlainExpression(scope) && IsPlain(i + 1, member))
                {
                    string expression = Slice(scope.ExprStart, scope.ExprEnd);
                    string value = (qualified ? Namespaces[Join(i + 1, type - 2)] + "." : "") + $"{renamed}.{memberName}";
                    Replace(i + 1, member, $"var _ when {expression} == {value}");
                    Done(i + 1, member);
                    Automatic(type, $"case {typeName}.{memberName} → case var _ when {expression} == {value}");
                }
                else
                {
                    Done(type + 1, member);
                    Manual(type, $"{typeName}.{memberName} is not a constant now and cannot be a case label. Compare with == instead.",
                        "value-sets", $"case var _ when value == {renamed}.{memberName}:");
                }
            }
        }

        // Names and dots only, so the expression can be repeated in a guard.
        private bool IsPlainExpression(SwitchScope scope)
        {
            for (int k = scope.ExprStart; k <= scope.ExprEnd; k++)
            {
                bool dot = (k - scope.ExprStart) % 2 == 1;
                if (dot ? !Is(k, ".") : !IsVariable(k)) return false;
                if (!dot && (Renames.ContainsKey(Text(k)) || EntryLeftovers.Contains(Text(k)) || IsAny(k, "AlmediaLink", "MockNotification")))
                    return false;
            }
            return (scope.ExprEnd - scope.ExprStart) % 2 == 0 && IsPlain(scope.ExprStart, scope.ExprEnd);
        }

        #endregion

        #region Editor mock

        private void MockCall(int type)
        {
            int method = type + 2, open = type + 3;
            if (!Is(type + 1, ".") || !IsName(method) || !Is(open, "(")) return;

            if (MockEnums.TryGetValue(Text(method), out string taken) && Is(open + 1, "default") && IsAny(open + 2, ",", ")"))
                Manual(open + 1, $"{Text(method)}(default) throws now: default is null. For the enum it was " +
                                 $"{taken}.{FirstValues[taken]}.", "editor-mock", FirstValue(taken));

            if (Text(method) == "EmitStatus") EmitStatus(method, open);
            else if (Text(method) == "EmitScreenDismissed") EmitScreenDismissed(method, open);
        }

        private void EmitStatus(int method, int open)
        {
            const string Help = "EmitStatus takes a status object now.";
            var args = Arguments(open);
            if (args == null || args.Count == 0) { Manual(method, Help, "editor-mock"); return; }

            var (first, last) = args[0];
            // A status that compiled in 1.x is an AlmediaStatus after the migration too.
            if (args.Count == 1 && first == last && IsVariable(first)) return;
            if (last - first != 2 || !Is(first, "AlmediaStatus") || !Is(first + 1, ".") || !IsIn(first + 2, Statuses))
            {
                Manual(method, Help, "editor-mock");
                return;
            }

            string status = Text(first + 2), reason = null, hub = null, offer = null;
            bool unknown = !IsPlain(open, MatchingClose(open));
            int position = 0;
            for (int k = 1; k < args.Count; k++)
            {
                var arg = args[k];
                bool named = IsNamed(arg);
                if (named && arg.Last < arg.First + 2) { unknown = true; continue; }

                string name = named ? Text(arg.First) : k == 1 ? "reason" : k == 2 ? "canShowRewardHub" : k == 3 ? "canShowOffer" : "";
                string value = named ? Slice(arg.First + 2, arg.Last) : Slice(arg.First, arg.Last);

                // The constructor takes them in this order. Moving a named one changes which is evaluated first.
                int at = name == "reason" ? 1 : name == "canShowRewardHub" ? 2 : 3;
                if (at < position) unknown = true;
                position = at;
                if (value == "null" || value == "default") continue;

                if (name == "reason") reason = value;
                else if (name == "canShowRewardHub") hub = value;
                else if (name == "canShowOffer") offer = value;
                else unknown = true;
            }

            string replacement;
            if (status == "Linked" && reason == null) replacement = $"new AlmediaStatus.Linked({hub ?? "true"}, {offer ?? "true"})";
            else if (status == "NotAvailable" && hub == null && offer == null) replacement = $"new AlmediaStatus.NotAvailable({reason ?? "\"\""})";
            else if (status != "Linked" && status != "NotAvailable" && reason == null && hub == null && offer == null)
                replacement = $"new AlmediaStatus.{status}()";
            else replacement = null;

            // The flags were bool? and are bool. Only a literal is sure to fit.
            bool IsSure(string flag) => flag == null || flag == "true" || flag == "false";
            if (unknown || replacement == null || !IsSure(hub) || !IsSure(offer))
            {
                Manual(method, Help, "editor-mock", unknown ? null : replacement);
                Done(first, first + 2);
                return;
            }

            int end = args[args.Count - 1].Last;
            string before = Slice(first, end);
            Replace(first, end, replacement);
            Done(first, end);
            Automatic(method, $"EmitStatus({before}) → EmitStatus({replacement})");
        }

        private void EmitScreenDismissed(int method, int open)
        {
            const string Help = "EmitScreenDismissed takes an AlmediaInAppScreenResult now.";
            var args = Arguments(open);
            if (args != null && args.Count == 2 && args[1].First == args[1].Last && IsIn(args[1].First, _resultKinds)) return;
            if (args == null || args.Count < 2 || args.Count > 4 || args.Exists(IsNamed))
            {
                Manual(method, Help, "editor-mock");
                return;
            }

            var (first, last) = args[1];
            if (last - first != 2 || !Is(first, "InAppScreenResultType") || !Is(first + 1, ".") || !IsIn(first + 2, ScreenResults))
            {
                Manual(method, Help, "editor-mock");
                return;
            }

            string result = Text(first + 2), replacement;
            if (result == "Failed")
            {
                string code = args.Count > 2 ? Slice(args[2].First, args[2].Last) : "AlmediaErrorCode.Unknown";
                if (code == "default") code = "AlmediaErrorCode.Unknown";
                string message = args.Count > 3 ? Slice(args[3].First, args[3].Last) : "null";
                replacement = $"new AlmediaInAppScreenResult.Failed(new AlmediaError({code}, {message}))";
            }
            else replacement = args.Count == 2 ? $"new AlmediaInAppScreenResult.{result}()" : null;

            if (replacement == null || !IsPlain(open, MatchingClose(open)))
            {
                Manual(method, Help, "editor-mock");
                Done(first, first + 2);
                return;
            }

            int end = args[args.Count - 1].Last;
            Replace(first, end, replacement);
            Done(first, end);
            Automatic(method, $"EmitScreenDismissed result → {replacement}");
        }

        private void MockNotification(int i)
        {
            if (IsMember(i) || !_inScope) return;
            if (IsHostName(i))
            {
                if (!IsTypeDeclaration(i))
                    ManualOnce(i, "MockNotification", "This project has its own MockNotification, so the SDK's cannot be told " +
                                                      "apart here. Rename the SDK's to AlmediaNotification by hand.", "editor-mock");
                return;
            }
            if (!_qualified[i] && HostOwns("AlmediaNotification"))
            {
                ManualOnce(i, "AlmediaNotification", "This project has its own AlmediaNotification, so MockNotification was not " +
                                                     "renamed to it here. Write the SDK's with its namespace, or rename yours.",
                    "editor-mock");
                return;
            }
            if (_typelessNew)
            {
                // Renamed, a new(...) of the old argument order would compile with two arguments swapped.
                Manual(i, "MockNotification is AlmediaNotification now. It stays as it is here because a new(...) in this file " +
                          "may create one with the arguments in the old order.", "editor-mock");
                ReportNamespace(i);
                return;
            }

            if (!Is(Before(i), "new") || !Is(i + 1, "("))
            {
                Replace(i, i, "AlmediaNotification");
                Automatic(i, "MockNotification → AlmediaNotification");
                if (!_qualified[i]) _neededUsings.Add("AlmediaSDK");
                return;
            }

            var args = Arguments(i + 1);
            if (args != null && !SameBranch(i + 1, MatchingClose(i + 1))) args = null;
            if (args != null && args.Count == 4 && !args.Exists(IsNamed))
            {
                if (!_qualified[i]) _neededUsings.Add("AlmediaSDK");
                Replace(i, i, "AlmediaNotification");
                Insert(_t[args[2].Last].End, ", System.DateTime.UtcNow.ToString(\"o\")");
                Insert(_t[args[3].Last].End, ", null");
                Automatic(i, "new MockNotification(...) → new AlmediaNotification(...) with the timestamp and the icon URL");
                Category(args[3]);
                return;
            }

            if (args != null && (args.Count == 5 || args.Count == 6) && !args.Exists(IsNamed)
                && IsSimple(args[3]) && IsSimple(args[4]) && IsPlain(args[3].First, args[4].Last))
            {
                if (!_qualified[i]) _neededUsings.Add("AlmediaSDK");
                Replace(i, i, "AlmediaNotification");
                string hint = Slice(args[3].First, args[3].Last), timestamp = Slice(args[4].First, args[4].Last);
                Replace(args[3].First, args[3].Last, timestamp);
                Replace(args[4].First, args[4].Last, hint);
                if (args.Count == 5) Insert(_t[args[4].Last].End, ", null");
                Done(args[3].First, args[4].Last);
                Automatic(i, "new MockNotification(...) → new AlmediaNotification(...) with the timestamp before the presentation hint");
                Category(args[3]);
                return;
            }

            string suggestion = null;
            if (args != null && (args.Count == 5 || args.Count == 6) && !args.Exists(IsNamed))
            {
                string Arg(int k) => Slice(args[k].First, args[k].Last);
                suggestion = $"new AlmediaNotification({Arg(0)}, {Arg(1)}, {Arg(2)}, {Arg(4)}, {Arg(3)}, {(args.Count == 6 ? Arg(5) : "null")})";
            }
            Manual(i, "AlmediaNotification takes the timestamp before the presentation hint. Renamed as is, this call compiles " +
                      "and the two trade places.",
                "editor-mock", suggestion);
            if (args != null && args.Count > 3) Category(args[3]);
            ReportNamespace(i);
        }

        // A name or a literal: moving it changes nothing that runs.
        private bool IsSimple((int First, int Last) arg)
        {
            for (int k = arg.First; k <= arg.Last; k++)
                if (IsAny(k, "(", "[", "{", "=", "++", "--", "new", "await")) return false;
            return true;
        }

        // Until 1.2.0 the fourth argument was a category, "reward" and the like.
        private void Category((int First, int Last) arg)
        {
            string text = Text(arg.First);
            if (arg.First != arg.Last || !IsLiteral(arg.First) || !text.StartsWith("\"", StringComparison.Ordinal)) return;
            if (text == "\"popup\"" || text == "\"tray\"" || text == "\"\"") return;

            Manual(arg.First, $"{text} is not a presentation hint. Until 1.2.0 this argument was a category. It is \"popup\" or " +
                              "\"tray\" now, and notifications carry no category.", "editor-mock", "\"popup\"");
        }

        #endregion
    }
}
