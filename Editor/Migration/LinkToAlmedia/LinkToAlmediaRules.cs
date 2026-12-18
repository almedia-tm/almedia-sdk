using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace AlmediaSDK.Editor
{
    /// <summary>
    /// SDK 1.x to 2.0: the AlmediaLink API became Almedia. C# goes through <see cref="CodeRewriter"/>
    /// and assembly definitions through <see cref="AsmdefRewriter"/>. A link.xml is only reported.
    /// </summary>
    internal sealed class LinkToAlmediaRules : MigrationRules
    {
        private const string OldAssemblyGuid = "80c0dae00df099e41bebdfdaf1603f3f";
        private static readonly Regex LinkXmlAssembly = new Regex("fullname\\s*=\\s*\"AlmediaLink(\\.Editor)?\"");

        public override string Name => "AlmediaLink to Almedia";

        public override string Reason => "Almedia SDK 2.0 removed the AlmediaLink API.";

        protected override string[] ApiWords => new[]
        {
            "AlmediaLink", "MockNotification", "MockInGameReward", "InAppScreenResultType", "AlmediaScreenAvailability",
            "Almedia.Engage", "Almedia.ScreenAvailability", "Almedia.NotAvailableReason",
            "Almedia.OnScreenAvailabilityChanged", "Almedia.CurrentStatus", OldAssemblyGuid,
        };

        // A type named like one of the SDK's, old or new.
        protected override string[] SharedWords => new[]
        {
            "Almedia", "PlacementType", "InAppScreenResult", "PopupAnimator", "NotificationIconMap", "ATTPrePromptController",
            "StatusExtensions", "NativeLogResponse", "UIGradient", "NotificationCardController", "NotificationRowView",
        };

        // A file that prints a status the project declares, such as sdk.Status, prints its data now.
        public override IEnumerable<string> FollowedWords(HostDeclarations host) => host.StatusOwners;

        public override void ReadAssets(string root, HostDeclarations host, bool scenesAndPrefabs)
            => PopupPrefabs.Resolve(root, host, scenesAndPrefabs);

        public override void Declarations(string path, string source, HostDeclarations into)
            => CodeRewriter.Declarations(path, source, into);

        public override FileMigration Migrate(string path, string source, HostDeclarations host)
        {
            if (path.EndsWith(".cs")) return CodeRewriter.Migrate(path, source, host);
            if (path.EndsWith(".asmdef")) return AsmdefRewriter.Migrate(path, source);
            return LinkXml(path, source);
        }

        private static FileMigration LinkXml(string path, string text)
        {
            var file = new FileMigration { Path = path, Original = text, Migrated = text };
            string[] lines = text.Split('\n');
            foreach (Match match in LinkXmlAssembly.Matches(text))
            {
                int line = 1 + text.Take(match.Index).Count(c => c == '\n');
                string code = lines[line - 1].Trim();
                file.Items.Add(new MigrationItem
                {
                    Path = path, Line = line, LineAfter = line, Code = code, CodeAfter = code, Guide = "what-no-longer-compiles",
                    Summary = "link.xml names the removed AlmediaLink assembly. The types are in AlmediaSDK now.",
                    Suggestion = code.Replace("AlmediaLink", "AlmediaSDK"),
                });
            }
            return file;
        }
    }
}
