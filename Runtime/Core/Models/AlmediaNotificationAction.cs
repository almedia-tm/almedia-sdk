using System;

namespace AlmediaSDK
{
    /// <summary>
    /// What tapping a notification, a Link button message or the Link button does. Read it from
    /// <see cref="AlmediaNotification.Action"/>, <see cref="AlmediaButtonNotification.Action"/> or
    /// <see cref="AlmediaButtonState.Action"/>, and pass the owner to <see cref="Almedia.PerformAction(AlmediaNotification)"/>,
    /// <see cref="Almedia.PerformAction(AlmediaButtonNotification)"/> or <see cref="Almedia.PerformButtonAction"/> on tap.
    /// Each case carries its own data.
    /// Keep a default branch when you switch on it: a later version can add cases.
    /// </summary>
    /// <example>
    /// <code>
    /// switch (notification.Action)
    /// {
    ///     case AlmediaNotificationAction.OpenWebview page:
    ///         Debug.Log($"Opens {page.Url} in the game");
    ///         break;
    ///     case AlmediaNotificationAction.ShowRewardHub _:
    ///         Debug.Log("Opens the reward hub");
    ///         break;
    ///     case null:
    ///         break;
    ///     default:
    ///         break;
    /// }
    /// </code>
    /// </example>
    /// <remarks>
    /// The SDK does not deliver a notification whose action it cannot perform: an action type this
    /// version does not know costs the whole notification.
    /// </remarks>
    public abstract class AlmediaNotificationAction : IEquatable<AlmediaNotificationAction>
    {
        private AlmediaNotificationAction() { }

        /// <summary>
        /// Opens <see cref="Url"/> in the SDK's in-app screen. <see cref="Almedia.OnScreenPresented"/>
        /// fires with <see cref="AlmediaScreen.Notification"/>.
        /// </summary>
        public sealed class OpenWebview : AlmediaNotificationAction
        {
            public OpenWebview(string url)
            {
                Url = url ?? "";
            }

            /// <summary>
            /// An absolute http or https URL. A page the backend sent inline reads <c>data:text/html,</c>:
            /// the native SDK keeps the page.
            /// </summary>
            public string Url { get; }
        }

        /// <summary>Opens <see cref="Url"/> in the system browser, or in the app that handles the link.</summary>
        public sealed class OpenBrowser : AlmediaNotificationAction
        {
            public OpenBrowser(string url)
            {
                Url = url ?? "";
            }

            /// <summary>
            /// An absolute http or https URL, or any URI an app opens, such as <c>mailto:</c>, <c>sms:</c>
            /// or an app's own scheme.
            /// </summary>
            public string Url { get; }
        }

        /// <summary>Opens the reward hub, as <see cref="Almedia.ShowRewardHub"/> does.</summary>
        public sealed class ShowRewardHub : AlmediaNotificationAction
        {
            public ShowRewardHub() { }
        }

        /// <summary>Opens the offer screen, as <see cref="Almedia.ShowOffer"/> does.</summary>
        public sealed class ShowOffer : AlmediaNotificationAction
        {
            public ShowOffer() { }
        }

        /// <summary>Presents the link popup, as <see cref="Almedia.ShowLink()"/> does.</summary>
        public sealed class ShowLink : AlmediaNotificationAction
        {
            public ShowLink() { }
        }

        internal string WireType
        {
            get
            {
                switch (this)
                {
                    case OpenWebview _: return "openWebview";
                    case OpenBrowser _: return "openBrowser";
                    case ShowRewardHub _: return "showRewardHub";
                    case ShowOffer _: return "showOffer";
                    default: return "showLink";
                }
            }
        }

        // The URL the action carries, or null for an action without one.
        internal string UrlOrNull
        {
            get
            {
                switch (this)
                {
                    case OpenWebview page: return page.Url;
                    case OpenBrowser link: return link.Url;
                    default: return null;
                }
            }
        }

        // Throws FormatException on an unknown type, on a URL without a type, and on a page or
        // browser action without a URL. An action without a URL ignores one the server still sent.
        internal static AlmediaNotificationAction FromWire(string type, string url)
        {
            bool hasType = !string.IsNullOrEmpty(type);
            bool hasUrl = !string.IsNullOrEmpty(url);
            if (!hasType && !hasUrl) return null;
            var incomplete = new FormatException($"Incomplete action: type '{type}', url '{url}'.");
            if (!hasType) throw incomplete;
            switch (type)
            {
                case "openWebview": return hasUrl ? new OpenWebview(url) : throw incomplete;
                case "openBrowser": return hasUrl ? new OpenBrowser(url) : throw incomplete;
                case "showRewardHub": return new ShowRewardHub();
                case "showOffer": return new ShowOffer();
                case "showLink": return new ShowLink();
                default:
                    throw new FormatException($"Unknown action type '{type}'.");
            }
        }

        public bool Equals(AlmediaNotificationAction other)
            => !(other is null) && other.GetType() == GetType() && string.Equals(UrlOrNull, other.UrlOrNull, StringComparison.Ordinal);

        public override bool Equals(object obj) => Equals(obj as AlmediaNotificationAction);

        public override int GetHashCode() => ValueEquality.Hash(GetType().Name, UrlOrNull);

        public static bool operator ==(AlmediaNotificationAction a, AlmediaNotificationAction b) => a is null ? b is null : a.Equals(b);

        public static bool operator !=(AlmediaNotificationAction a, AlmediaNotificationAction b) => !(a == b);

        public override string ToString()
        {
            var url = UrlOrNull;
            return url == null ? GetType().Name : $"{GetType().Name} {WithoutPageOrMessage(url)}";
        }

        // An inline page can be large, and a mail or text carries the message; a log line needs neither.
        private static string WithoutPageOrMessage(string url)
        {
            int colon = url.IndexOf(':');
            if (colon < 0) return url;
            string scheme = url.Substring(0, colon).ToLowerInvariant();
            switch (scheme)
            {
                case "data":
                    int comma = url.IndexOf(',');
                    return (comma < 0 ? url : url.Substring(0, comma)) + ",…";
                case "mailto":
                case "sms":
                case "smsto": return scheme + ":…";
                default: return url;
            }
        }
    }
}
