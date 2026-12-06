using System;

namespace AlmediaSDK
{
    /// <summary>
    /// A temporary message for the Link button: a speech bubble next to the button or a banner at the top of
    /// the screen. <see cref="Almedia.OnButtonNotificationsReceived"/> delivers them. The backend decides which
    /// messages a player gets and how each one displays; the SDK shows each one once.
    /// </summary>
    public sealed class AlmediaButtonNotification : IEquatable<AlmediaButtonNotification>
    {
        /// <summary>Server-issued and unique per message.</summary>
        public string Id { get; }

        /// <summary>The raw ISO 8601 timestamp of the message. For display, use <see cref="ReceivedAt"/>.</summary>
        public string Timestamp { get; }

        /// <summary>The parsed timestamp as a UTC <see cref="DateTimeOffset"/>, or <c>null</c> when <see cref="Timestamp"/> is not valid ISO 8601.</summary>
        public DateTimeOffset? ReceivedAt { get; }

        /// <summary>
        /// Where the message shows, one of <see cref="AlmediaButtonDisplay"/>. The set is open: show a value you
        /// do not know as a bubble. Never null or empty: a missing value reads as a bubble.
        /// </summary>
        public string Display { get; }

        /// <summary>
        /// The bundled icon to show, one of <see cref="AlmediaButtonIcon"/>, or <c>null</c> for none. The set is
        /// open: show your default icon for a value you do not know.
        /// </summary>
        public string Icon { get; }

        /// <summary>The first line. Never null.</summary>
        public string Headline { get; }

        /// <summary>
        /// The second line, with the placeholders <c>{reward}</c> for <see cref="Reward"/> and
        /// <c>{inGameReward}</c> for <see cref="InGameReward"/>. Never null. Replace a placeholder whose value is
        /// <c>null</c>, and one you do not know, with nothing.
        /// </summary>
        public string BodyTemplate { get; }

        /// <summary>The Freecash reward the message is about, or <c>null</c> for none.</summary>
        public AlmediaRewardPoints Reward { get; }

        /// <summary>The in-game reward the message is about, or <c>null</c> for none.</summary>
        public AlmediaInGameReward InGameReward { get; }

        /// <summary>
        /// The motion that accompanies the message, one of <see cref="AlmediaButtonEffect"/>, or <c>null</c> for
        /// none. The set is open: play nothing for a value you do not know.
        /// </summary>
        public string Effect { get; }

        /// <summary>
        /// The action a tap performs, or <c>null</c> when the message has none. Pass the message to
        /// <see cref="Almedia.PerformAction(AlmediaButtonNotification)"/> on tap either way.
        /// </summary>
        public AlmediaNotificationAction Action { get; }

        public AlmediaButtonNotification(string id, string timestamp, string display, string icon, string headline, string bodyTemplate,
            AlmediaRewardPoints reward, AlmediaInGameReward inGameReward, string effect, AlmediaNotificationAction action)
        {
            Id = id ?? "";
            Timestamp = timestamp ?? "";
            ReceivedAt = AlmediaNotification.ParseTimestamp(Timestamp);
            Display = string.IsNullOrEmpty(display) ? AlmediaButtonDisplay.Bubble : display;
            Icon = string.IsNullOrEmpty(icon) ? null : icon;
            Headline = headline ?? "";
            BodyTemplate = bodyTemplate ?? "";
            Reward = reward;
            InGameReward = inGameReward;
            Effect = string.IsNullOrEmpty(effect) ? null : effect;
            Action = action;
        }

        // Throws FormatException on a wire fault: an unreadable amount, an unusable action.
        internal static AlmediaButtonNotification FromItem(ButtonNotificationItem item)
            => new AlmediaButtonNotification(item.id, item.timestamp, item.display, item.icon, item.headline, item.bodyTemplate,
                item.hasReward && item.reward != null ? AlmediaRewardPoints.FromItem(item.reward) : null,
                item.hasInGameReward && item.inGameReward != null ? new AlmediaInGameReward(item.inGameReward.amount, item.inGameReward.code) : null,
                item.effect, AlmediaNotificationAction.FromWire(item.actionType, item.actionUrl));

        public bool Equals(AlmediaButtonNotification other)
            => other != null
               && string.Equals(Id, other.Id, StringComparison.Ordinal)
               && string.Equals(Timestamp, other.Timestamp, StringComparison.Ordinal)
               && string.Equals(Display, other.Display, StringComparison.Ordinal)
               && string.Equals(Icon, other.Icon, StringComparison.Ordinal)
               && string.Equals(Headline, other.Headline, StringComparison.Ordinal)
               && string.Equals(BodyTemplate, other.BodyTemplate, StringComparison.Ordinal)
               && Equals(Reward, other.Reward)
               && InGameRewardEquals(InGameReward, other.InGameReward)
               && string.Equals(Effect, other.Effect, StringComparison.Ordinal)
               && Equals(Action, other.Action);

        public override bool Equals(object obj) => Equals(obj as AlmediaButtonNotification);

        public override int GetHashCode()
            => ValueEquality.Hash(Id, Timestamp, Display, Icon, Headline, BodyTemplate, Reward,
                InGameReward?.Amount, InGameReward?.Code, Effect, Action);

        public static bool operator ==(AlmediaButtonNotification a, AlmediaButtonNotification b) => a is null ? b is null : a.Equals(b);

        public static bool operator !=(AlmediaButtonNotification a, AlmediaButtonNotification b) => !(a == b);

        public override string ToString() => $"{Id} ({Display}, {Headline})";

        private static bool InGameRewardEquals(AlmediaInGameReward a, AlmediaInGameReward b)
        {
            if (a is null || b is null) return a is null && b is null;
            return a.Amount.Equals(b.Amount) && string.Equals(a.Code, b.Code, StringComparison.Ordinal);
        }
    }

    /// <summary>The known values of <see cref="AlmediaButtonNotification.Display"/>. The server can add more.</summary>
    public static class AlmediaButtonDisplay
    {
        /// <summary>A speech bubble next to the Link button.</summary>
        public const string Bubble = "bubble";

        /// <summary>A banner at the top of the screen.</summary>
        public const string Banner = "banner";
    }

    /// <summary>The known values of <see cref="AlmediaButtonNotification.Icon"/>. The server can add more.</summary>
    public static class AlmediaButtonIcon
    {
        /// <summary>The linking icon.</summary>
        public const string Link = "link";

        /// <summary>The coin icon.</summary>
        public const string Coin = "coin";
    }

    /// <summary>The known values of <see cref="AlmediaButtonNotification.Effect"/>. The server can add more.</summary>
    public static class AlmediaButtonEffect
    {
        /// <summary>Coins fly from the message into the button.</summary>
        public const string Coins = "coins";
    }
}
