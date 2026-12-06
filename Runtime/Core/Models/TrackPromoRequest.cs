using System;

namespace AlmediaSDK
{
    /// <summary>
    /// The argument of the native <c>trackPromoLoad</c> call. <c>state</c> is the legacy value (<c>eligible</c>,
    /// <c>linked</c>, <c>hidden</c>); the other fields name the presentation.
    /// </summary>
    [Serializable]
    internal class TrackPromoRequest
    {
        public string state = "";
        public string presentationId = "";
        public string source = "";
        public string actionType = "";

        /// <param name="shown">The state the button shows, or null while it shows nothing.</param>
        internal static TrackPromoRequest For(AlmediaButtonState shown, AlmediaStatus status)
        {
            if (shown == null) return new TrackPromoRequest { state = PromoState.Hidden.ToNativeString() };

            var promo = status.CanShowLink ? PromoState.Eligible : PromoState.Linked;
            return new TrackPromoRequest
            {
                state = promo.ToNativeString(),
                presentationId = shown.PresentationId,
                source = shown.Source.WireName,
                actionType = shown.Action?.WireType ?? ""
            };
        }
    }
}
