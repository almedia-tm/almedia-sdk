using System;

namespace AlmediaSDK
{
    /// <summary>
    /// What the Link button shows and what a tap opens. <see cref="Almedia.ButtonState"/> exposes it and
    /// <see cref="Almedia.OnButtonStateChanged"/> delivers it. The backend decides the content. A newer state
    /// replaces the previous one completely; <c>null</c> means there is nothing to show.
    /// </summary>
    public sealed class AlmediaButtonState : IEquatable<AlmediaButtonState>
    {
        /// <summary>
        /// Identifies the presentation in telemetry: the snapshot id, or <c>default:&lt;status&gt;</c> for the
        /// default of the player's status. Never empty.
        /// </summary>
        public string PresentationId { get; }

        /// <summary>Whether the backend pushed this state or it is the default for the player's status.</summary>
        public AlmediaButtonStateSource Source { get; }

        /// <summary>The raw ISO 8601 timestamp of the snapshot, or <c>null</c> for a default. For display, use <see cref="BuiltAt"/>.</summary>
        public string Timestamp { get; }

        /// <summary>
        /// The parsed snapshot time as a UTC <see cref="DateTimeOffset"/>. <c>null</c> for a default, or when
        /// <see cref="Timestamp"/> is not valid ISO 8601.
        /// </summary>
        public DateTimeOffset? BuiltAt { get; }

        /// <summary>
        /// The status slot, one of <see cref="AlmediaButtonIndicator"/>, or <c>null</c> for none. The set is open:
        /// leave the slot empty for a value you do not know.
        /// </summary>
        public string Indicator { get; }

        /// <summary>The badge text, such as <c>CLAIM</c>, or <c>null</c> for none.</summary>
        public string Badge { get; }

        /// <summary>The countdown to show next to the badge, or <c>null</c> for none.</summary>
        public AlmediaButtonCountdown Countdown { get; }

        /// <summary>The progress to show around the icon, or <c>null</c> for none.</summary>
        public AlmediaTaskProgress Progress { get; }

        /// <summary>
        /// The action a tap performs, or <c>null</c> for the default: the link popup while the player can link,
        /// the reward hub once linked. Pass the tap to <see cref="Almedia.PerformButtonAction"/> either way.
        /// </summary>
        public AlmediaNotificationAction Action { get; }

        public AlmediaButtonState(string presentationId, AlmediaButtonStateSource source, string timestamp, string indicator,
            string badge, AlmediaButtonCountdown countdown, AlmediaTaskProgress progress, AlmediaNotificationAction action)
        {
            PresentationId = presentationId ?? "";
            Source = source ?? AlmediaButtonStateSource.Snapshot;
            Timestamp = string.IsNullOrEmpty(timestamp) ? null : timestamp;
            BuiltAt = AlmediaNotification.ParseTimestamp(Timestamp);
            Indicator = string.IsNullOrEmpty(indicator) ? null : indicator;
            Badge = string.IsNullOrEmpty(badge) ? null : badge;
            Countdown = countdown;
            Progress = progress;
            Action = action;
        }

        // Throws FormatException on a wire fault: an unknown source, an unreadable countdown, an unusable action.
        internal static AlmediaButtonState FromItem(ButtonStateItem item)
        {
            if (!AlmediaButtonStateSource.TryFromWire(item.source, out var source))
                throw new FormatException($"Unknown button state source '{item.source}'.");

            AlmediaButtonCountdown countdown = null;
            if (item.hasCountdown && item.countdown != null)
            {
                countdown = new AlmediaButtonCountdown(item.countdown.endsAt);
                if (countdown.EndsAt == null)
                    throw new FormatException($"Countdown endsAt '{item.countdown.endsAt}' is not ISO 8601.");
            }

            var progress = item.hasProgress && item.progress != null
                ? new AlmediaTaskProgress(item.progress.value, item.progress.target)
                : null;

            return new AlmediaButtonState(item.presentationId, source, item.timestamp, item.indicator, item.badge,
                countdown, progress, AlmediaNotificationAction.FromWire(item.actionType, item.actionUrl));
        }

        public bool Equals(AlmediaButtonState other)
            => other != null
               && string.Equals(PresentationId, other.PresentationId, StringComparison.Ordinal)
               && Source == other.Source
               && string.Equals(Timestamp, other.Timestamp, StringComparison.Ordinal)
               && string.Equals(Indicator, other.Indicator, StringComparison.Ordinal)
               && string.Equals(Badge, other.Badge, StringComparison.Ordinal)
               && Equals(Countdown, other.Countdown)
               && Equals(Progress, other.Progress)
               && Equals(Action, other.Action);

        public override bool Equals(object obj) => Equals(obj as AlmediaButtonState);

        public override int GetHashCode() => ValueEquality.Hash(PresentationId, Source, Timestamp, Indicator, Badge, Countdown, Progress, Action);

        public static bool operator ==(AlmediaButtonState a, AlmediaButtonState b) => a is null ? b is null : a.Equals(b);

        public static bool operator !=(AlmediaButtonState a, AlmediaButtonState b) => !(a == b);

        public override string ToString()
            => $"{PresentationId} ({Source}, indicator: {Indicator ?? "-"}, badge: {Badge ?? "-"}, " +
               $"countdown: {(Countdown == null ? "-" : Countdown.EndsAtTimestamp)}, progress: {(Progress == null ? "-" : Progress.ToString())}, " +
               $"action: {(Action == null ? "default" : Action.ToString())})";
    }

    /// <summary>Where an <see cref="AlmediaButtonState"/> came from. Compare values with <c>==</c>.</summary>
    public sealed class AlmediaButtonStateSource : IEquatable<AlmediaButtonStateSource>
    {
        /// <summary>The backend pushed the state for this player.</summary>
        public static readonly AlmediaButtonStateSource Snapshot = new AlmediaButtonStateSource("snapshot", nameof(Snapshot));

        /// <summary>The default the backend configured for the player's status.</summary>
        public static readonly AlmediaButtonStateSource Default = new AlmediaButtonStateSource("default", nameof(Default));

        private readonly string _wireName;
        private readonly string _name;

        private AlmediaButtonStateSource(string wireName, string name)
        {
            _wireName = wireName;
            _name = name;
        }

        internal string WireName => _wireName;

        internal static bool TryFromWire(string value, out AlmediaButtonStateSource source)
        {
            switch (value)
            {
                case "snapshot": source = Snapshot; return true;
                case "default": source = Default; return true;
                default: source = null; return false;
            }
        }

        public bool Equals(AlmediaButtonStateSource other)
            => !(other is null) && string.Equals(_wireName, other._wireName, StringComparison.Ordinal);

        public override bool Equals(object obj) => Equals(obj as AlmediaButtonStateSource);

        public override int GetHashCode() => StringComparer.Ordinal.GetHashCode(_wireName);

        public static bool operator ==(AlmediaButtonStateSource a, AlmediaButtonStateSource b) => a is null ? b is null : a.Equals(b);

        public static bool operator !=(AlmediaButtonStateSource a, AlmediaButtonStateSource b) => !(a == b);

        public override string ToString() => _name;
    }

    /// <summary>
    /// A countdown on the Link button. Compute the remaining time from <see cref="EndsAt"/> each time you render
    /// it. Reaching zero changes nothing until the next state arrives.
    /// </summary>
    public sealed class AlmediaButtonCountdown : IEquatable<AlmediaButtonCountdown>
    {
        /// <summary>The raw ISO 8601 end time. For display, use <see cref="EndsAt"/>.</summary>
        public string EndsAtTimestamp { get; }

        /// <summary>The parsed end time as a UTC <see cref="DateTimeOffset"/>, or <c>null</c> when <see cref="EndsAtTimestamp"/> is not valid ISO 8601.</summary>
        public DateTimeOffset? EndsAt { get; }

        public AlmediaButtonCountdown(DateTimeOffset endsAt)
            : this(endsAt.UtcDateTime.ToString("o"))
        {
        }

        internal AlmediaButtonCountdown(string endsAtTimestamp)
        {
            EndsAtTimestamp = endsAtTimestamp ?? "";
            EndsAt = AlmediaNotification.ParseTimestamp(EndsAtTimestamp);
        }

        /// <summary>The time left at <paramref name="now"/>, never negative. Zero when <see cref="EndsAt"/> is <c>null</c>.</summary>
        public TimeSpan RemainingAt(DateTimeOffset now)
        {
            if (EndsAt == null) return TimeSpan.Zero;
            var remaining = EndsAt.Value - now;
            return remaining < TimeSpan.Zero ? TimeSpan.Zero : remaining;
        }

        public bool Equals(AlmediaButtonCountdown other)
            => other != null && string.Equals(EndsAtTimestamp, other.EndsAtTimestamp, StringComparison.Ordinal);

        public override bool Equals(object obj) => Equals(obj as AlmediaButtonCountdown);

        public override int GetHashCode() => StringComparer.Ordinal.GetHashCode(EndsAtTimestamp);

        public static bool operator ==(AlmediaButtonCountdown a, AlmediaButtonCountdown b) => a is null ? b is null : a.Equals(b);

        public static bool operator !=(AlmediaButtonCountdown a, AlmediaButtonCountdown b) => !(a == b);

        public override string ToString() => EndsAtTimestamp;
    }

    /// <summary>The known values of <see cref="AlmediaButtonState.Indicator"/>. The server can add more.</summary>
    public static class AlmediaButtonIndicator
    {
        /// <summary>The player has not linked yet.</summary>
        public const string Lock = "lock";

        /// <summary>Something completed: a link, a claim, a task.</summary>
        public const string Check = "check";

        /// <summary>Something is waiting on the player: an install, an incomplete task.</summary>
        public const string Pending = "pending";
    }
}
