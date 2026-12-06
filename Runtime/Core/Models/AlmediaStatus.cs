using System;

namespace AlmediaSDK
{
    /// <summary>
    /// The player's status. Each case carries its own data, and every case tells what can open. Read it from <see cref="Almedia.Status"/> and observe changes through
    /// <see cref="Almedia.OnStatusChanged"/>. Keep a default branch when you switch on it: a later
    /// version can add cases.
    /// </summary>
    /// <example>
    /// <code>
    /// var status = Almedia.Status;
    /// linkButton.SetActive(status.CanShowLink);
    /// rewardsButton.SetActive(status.CanShowRewardHub);
    /// offerButton.SetActive(status.CanShowOffer);
    /// boostButton.SetActive(status.CanShowBoost);
    /// </code>
    /// </example>
    public abstract class AlmediaStatus : IEquatable<AlmediaStatus>
    {
        private AlmediaStatus() { }

        /// <summary>
        /// Whether <see cref="Almedia.ShowLink()"/> and <see cref="Almedia.StartLinking()"/> can open
        /// linking right now, whatever the status. It does not promise the linking succeeds. A change
        /// to it arrives through <see cref="Almedia.OnStatusChanged"/>.
        /// </summary>
        public bool CanShowLink { get; private set; }

        /// <summary>
        /// Whether <see cref="Almedia.ShowRewardHub"/> can present a screen right now, whatever the
        /// status. A change to it arrives through <see cref="Almedia.OnStatusChanged"/>.
        /// </summary>
        public bool CanShowRewardHub { get; private set; }

        /// <summary>
        /// Whether <see cref="Almedia.ShowOffer"/> can present a screen right now, whatever the
        /// status. A change to it arrives through <see cref="Almedia.OnStatusChanged"/>.
        /// </summary>
        public bool CanShowOffer { get; private set; }

        /// <summary>
        /// Whether <see cref="Almedia.ShowBoost"/> can present a screen right now, whatever the
        /// status. A change to it arrives through <see cref="Almedia.OnStatusChanged"/>.
        /// </summary>
        public bool CanShowBoost { get; private set; }

        private void SetScreens(bool canShowLink, bool canShowRewardHub, bool canShowOffer, bool canShowBoost = false)
        {
            CanShowLink = canShowLink;
            CanShowRewardHub = canShowRewardHub;
            CanShowOffer = canShowOffer;
            CanShowBoost = canShowBoost;
        }

        private bool HasSameScreensAs(AlmediaStatus other)
            => CanShowLink == other.CanShowLink
               && CanShowRewardHub == other.CanShowRewardHub
               && CanShowOffer == other.CanShowOffer
               && CanShowBoost == other.CanShowBoost;

        /// <summary>Before <see cref="Almedia.Initialize"/> resolves the first status.</summary>
        public sealed class NotInitialized : AlmediaStatus
        {
            public NotInitialized() { }
        }

        /// <summary>Linking is off for everyone: the server kill switch. Only re-initialization leaves it.</summary>
        public sealed class Disabled : AlmediaStatus
        {
            public Disabled() { }
        }

        /// <summary>The player can link. <see cref="Almedia.ShowLink()"/> presents the link popup.</summary>
        public sealed class Eligible : AlmediaStatus
        {
            // Eligible meant "can link" before the flags existed.
            public Eligible() => SetScreens(true, false, false);

            public Eligible(bool canShowLink, bool canShowRewardHub, bool canShowOffer)
                => SetScreens(canShowLink, canShowRewardHub, canShowOffer);

            public Eligible(bool canShowLink, bool canShowRewardHub, bool canShowOffer, bool canShowBoost)
                => SetScreens(canShowLink, canShowRewardHub, canShowOffer, canShowBoost);
        }

        /// <summary>The player has linked their account.</summary>
        public sealed class Linked : AlmediaStatus
        {
            public Linked(bool canShowRewardHub, bool canShowOffer)
                => SetScreens(false, canShowRewardHub, canShowOffer);

            public Linked(bool canShowLink, bool canShowRewardHub, bool canShowOffer)
                => SetScreens(canShowLink, canShowRewardHub, canShowOffer);

            public Linked(bool canShowLink, bool canShowRewardHub, bool canShowOffer, bool canShowBoost)
                => SetScreens(canShowLink, canShowRewardHub, canShowOffer, canShowBoost);
        }

        /// <summary>Linking is not available to this player. Hide the entry point, whatever the reason.</summary>
        public sealed class NotAvailable : AlmediaStatus
        {
            /// <param name="rawReason">The reason as the server sent it. <see cref="Reason"/> is parsed from it.</param>
            public NotAvailable(string rawReason)
            {
                RawReason = rawReason ?? "";
                Reason = AlmediaNotAvailableReason.FromWire(RawReason);
            }

            public NotAvailable(string rawReason, bool canShowLink, bool canShowRewardHub, bool canShowOffer)
                : this(rawReason)
                => SetScreens(canShowLink, canShowRewardHub, canShowOffer);

            public NotAvailable(string rawReason, bool canShowLink, bool canShowRewardHub, bool canShowOffer, bool canShowBoost)
                : this(rawReason)
                => SetScreens(canShowLink, canShowRewardHub, canShowOffer, canShowBoost);

            /// <summary>The recognized reason, or <see cref="AlmediaNotAvailableReason.Unknown"/>.</summary>
            public AlmediaNotAvailableReason Reason { get; }

            /// <summary>Exactly what the server sent. Empty when it sent no reason.</summary>
            public string RawReason { get; }
        }

        /// <summary>The player is blocked. Unlike <see cref="NotAvailable"/>, retrying does not help.</summary>
        public sealed class Blocked : AlmediaStatus
        {
            public Blocked() { }

            public Blocked(bool canShowLink, bool canShowRewardHub, bool canShowOffer)
                => SetScreens(canShowLink, canShowRewardHub, canShowOffer);

            public Blocked(bool canShowLink, bool canShowRewardHub, bool canShowOffer, bool canShowBoost)
                => SetScreens(canShowLink, canShowRewardHub, canShowOffer, canShowBoost);
        }

        public bool Equals(AlmediaStatus other)
        {
            if (other is null || other.GetType() != GetType()) return false;
            if (!HasSameScreensAs(other)) return false;
            switch (this)
            {
                case NotAvailable notAvailable:
                    return string.Equals(notAvailable.RawReason, ((NotAvailable)other).RawReason, StringComparison.Ordinal);
                default:
                    return true;
            }
        }

        public override bool Equals(object obj) => Equals(obj as AlmediaStatus);

        public override int GetHashCode()
        {
            switch (this)
            {
                case NotAvailable notAvailable:
                    return ValueEquality.Hash(GetType().Name, CanShowLink, CanShowRewardHub, CanShowOffer, CanShowBoost, notAvailable.RawReason);
                default:
                    return ValueEquality.Hash(GetType().Name, CanShowLink, CanShowRewardHub, CanShowOffer, CanShowBoost);
            }
        }

        public static bool operator ==(AlmediaStatus a, AlmediaStatus b) => a is null ? b is null : a.Equals(b);

        public static bool operator !=(AlmediaStatus a, AlmediaStatus b) => !(a == b);

        // Must agree with isEquivalent on iOS and isEquivalentTo on Android.
        internal bool IsEquivalentTo(AlmediaStatus other)
            => Equals(other)
               || (this is NotAvailable a && a.Reason == AlmediaNotAvailableReason.Unknown
                   && other is NotAvailable b && b.Reason == AlmediaNotAvailableReason.Unknown
                   && a.HasSameScreensAs(b));

        public override string ToString()
        {
            var screens = $"canShowLink: {CanShowLink}, canShowRewardHub: {CanShowRewardHub}, canShowOffer: {CanShowOffer}, canShowBoost: {CanShowBoost}";
            switch (this)
            {
                case NotAvailable notAvailable:
                    return $"NotAvailable(reason: {notAvailable.Reason}, rawReason: {notAvailable.RawReason}, {screens})";
                default:
                    return $"{GetType().Name}({screens})";
            }
        }

        internal static AlmediaStatus FromWire(StatusChangedResponse response, out bool recognized)
        {
            recognized = true;
            switch (response.status)
            {
                case "notInitialized": return new NotInitialized();
                case "disabled": return new Disabled();
                case "eligible": return new Eligible(response.canShowLink, response.canShowRewardHub, response.canShowOffer, response.canShowBoost);
                case "linked": return new Linked(response.canShowLink, response.canShowRewardHub, response.canShowOffer, response.canShowBoost);
                case "notAvailable":
                    return new NotAvailable(response.reason, response.canShowLink, response.canShowRewardHub, response.canShowOffer, response.canShowBoost);
                case "blocked": return new Blocked(response.canShowLink, response.canShowRewardHub, response.canShowOffer, response.canShowBoost);
                default:
                    recognized = false;
                    return new NotInitialized();
            }
        }

        internal StatusChangedResponse ToWire()
        {
            var response = new StatusChangedResponse
            {
                reason = null,
                canShowLink = CanShowLink,
                canShowRewardHub = CanShowRewardHub,
                canShowOffer = CanShowOffer,
                canShowBoost = CanShowBoost,
            };
            switch (this)
            {
                case Linked _:
                    response.status = "linked";
                    break;
                case NotAvailable notAvailable:
                    response.status = "notAvailable";
                    response.reason = notAvailable.RawReason;
                    break;
                case Eligible _:
                    response.status = "eligible";
                    break;
                case Blocked _:
                    response.status = "blocked";
                    break;
                case Disabled _:
                    response.status = "disabled";
                    break;
                default:
                    response.status = "notInitialized";
                    break;
            }
            return response;
        }
    }
}
