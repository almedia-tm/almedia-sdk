namespace AlmediaSDK
{
    /// <summary>
    /// What the player completed for a boost, passed to <see cref="Almedia.ShowBoost"/>.
    /// </summary>
    /// <example>
    /// <code>
    /// Almedia.ShowBoost(new AlmediaBoostRequest("applovin", 0.012) { Reward = "50 coins" });
    /// </code>
    /// </example>
    public sealed class AlmediaBoostRequest
    {
        /// <param name="network">The ad network that served the impression, e.g. <c>applovin</c>.</param>
        /// <param name="revenue">Your revenue for the impression, in <see cref="Currency"/>. A negative value, such as an ad network's -1 for an unknown amount, is sent as given.</param>
        public AlmediaBoostRequest(string network, double revenue)
        {
            Network = network;
            Revenue = revenue;
        }

        /// <summary>The ad network that served the impression, e.g. <c>applovin</c>.</summary>
        public string Network { get; }

        /// <summary>Your revenue for the impression, in <see cref="Currency"/>.</summary>
        public double Revenue { get; }

        /// <summary>The currency of <see cref="Revenue"/>. <c>USD</c> by default; any code is sent as given.</summary>
        public string Currency { get; set; } = "USD";

        /// <summary>What the player got in the game, e.g. <c>50 coins</c>. Optional.</summary>
        public string Reward { get; set; }

        public override string ToString()
            => $"AlmediaBoostRequest(network: {Network}, revenue: {Revenue}, currency: {Currency}, reward: {Reward})";
    }
}
