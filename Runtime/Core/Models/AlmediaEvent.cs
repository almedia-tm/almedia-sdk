using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace AlmediaSDK
{
    /// <summary>
    /// A player event for <see cref="Almedia.Track"/>. Built with one of the factories; <c>Param</c> and
    /// <see cref="DedupId"/> return a copy, so an event can be kept and reused.
    /// </summary>
    public sealed class AlmediaEvent
    {
        internal readonly string Type;
        internal readonly string Name;
        internal readonly double? Revenue;
        internal readonly string Currency;
        internal readonly IReadOnlyList<EventValue> Fields;
        internal readonly IReadOnlyList<EventValue> Params;
        internal readonly string Dedup;
        internal readonly AlmediaStoreReceipt Receipt;

        private AlmediaEvent(
            string type,
            string name,
            double? revenue,
            string currency,
            IReadOnlyList<EventValue> fields,
            AlmediaStoreReceipt receipt = null,
            IReadOnlyList<EventValue> parameters = null,
            string dedup = null)
        {
            Type = type;
            Name = name;
            Revenue = revenue;
            Currency = currency;
            Fields = fields;
            Receipt = receipt;
            Params = parameters ?? new EventValue[0];
            Dedup = dedup;
        }

        /// <summary>Adds a custom parameter. A key the event already sets as a standard field is ignored.</summary>
        public AlmediaEvent Param(string key, string value) => WithParam(Text(key, value));

        public AlmediaEvent Param(string key, long value) => WithParam(Integer(key, value));

        public AlmediaEvent Param(string key, double value) => WithParam(Number(key, value));

        public AlmediaEvent Param(string key, bool value) => WithParam(Flag(key, value));

        /// <summary>The backend counts events with the same <paramref name="id"/> once.</summary>
        public AlmediaEvent DedupId(string id) => new AlmediaEvent(Type, Name, Revenue, Currency, Fields, Receipt, Params, id);

        public static AlmediaEvent LevelAchieved(int level, long? score = null)
            => Standard("level_achieved", Integer("level", level), Integer("score", score));

        public static AlmediaEvent TutorialCompleted(string tutorialId = null, bool? success = null)
            => Standard("tutorial_completed", Text("tutorial_id", tutorialId), Flag("success", success));

        public static AlmediaEvent AchievementUnlocked(string achievementId)
            => Standard("achievement_unlocked", Text("achievement_id", achievementId));

        public static AlmediaEvent Purchase(
            string sku, double revenue, string currency, string transactionId, int quantity = 1, AlmediaStoreReceipt receipt = null)
            => Standard("purchase", revenue, currency, receipt,
                Text("sku", sku), Text("transaction_id", transactionId), Integer("quantity", quantity));

        /// <summary><paramref name="revenue"/> is the refunded amount, not negated: the SDK sends it as negative revenue.</summary>
        public static AlmediaEvent Refund(string sku, double revenue, string currency, string transactionId)
            => Standard("refund", revenue, currency, null, Text("sku", sku), Text("transaction_id", transactionId));

        public static AlmediaEvent SubscriptionStarted(
            string sku, double revenue, string currency, string transactionId, AlmediaStoreReceipt receipt = null)
            => Standard("subscription_started", revenue, currency, receipt, Text("sku", sku), Text("transaction_id", transactionId));

        public static AlmediaEvent TrialStarted(string sku) => Standard("trial_started", Text("sku", sku));

        /// <summary>One ad impression's revenue, as reported by the mediation SDK's impression callback.</summary>
        public static AlmediaEvent AdImpression(
            string network,
            double revenue,
            string currency,
            string mediation = null,
            string adUnitId = null,
            string placement = null,
            string adType = null,
            string precision = null,
            string impressionId = null)
            => Standard("ad_impression", revenue, currency, null,
                Text("network", network), Text("mediation", mediation), Text("ad_unit_id", adUnitId),
                Text("placement", placement), Text("ad_type", adType), Text("precision", precision),
                Text("impression_id", impressionId));

        public static AlmediaEvent VirtualCurrencyEarned(string currencyName, long amount, string itemId = null)
            => Standard("virtual_currency_earned",
                Text("virtual_currency_name", currencyName), Integer("amount", amount), Text("item_id", itemId));

        public static AlmediaEvent VirtualCurrencySpent(string currencyName, long amount, string itemId = null)
            => Standard("virtual_currency_spent",
                Text("virtual_currency_name", currencyName), Integer("amount", amount), Text("item_id", itemId));

        public static AlmediaEvent Registration(string method = null) => Standard("registration", Text("method", method));

        public static AlmediaEvent Login() => Standard("login");

        /// <summary>Any other event. <paramref name="name"/> must not be a standard event's name or start with <c>alm_</c>.</summary>
        public static AlmediaEvent Custom(string name) => new AlmediaEvent("custom", name, null, null, new EventValue[0]);

        public static AlmediaEvent Custom(string name, double revenue, string currency)
            => new AlmediaEvent("custom", name, revenue, currency, new EventValue[0]);

        internal EventRequest ToRequest(string source, string mmpPluginVersion) => new EventRequest
        {
            type = Type,
            name = Name ?? "",
            revenue = Revenue?.ToString("R", CultureInfo.InvariantCulture) ?? "",
            currency = Currency ?? "",
            fields = Fields.ToArray(),
            @params = Params.ToArray(),
            dedupId = Dedup ?? "",
            receiptToken = Receipt?.Token ?? "",
            receiptSignature = Receipt?.Signature ?? "",
            source = source,
            mmpPluginVersion = mmpPluginVersion ?? "",
        };

        private AlmediaEvent WithParam(EventValue value)
            => value == null ? this : new AlmediaEvent(Type, Name, Revenue, Currency, Fields, Receipt, Params.Append(value).ToList(), Dedup);

        private static AlmediaEvent Standard(string type, params EventValue[] fields) => Standard(type, null, null, null, fields);

        private static AlmediaEvent Standard(
            string type, double? revenue, string currency, AlmediaStoreReceipt receipt, params EventValue[] fields)
            => new AlmediaEvent(type, type, revenue, currency, fields.Where(f => f != null).ToArray(), receipt);

        // Absent optional fields are left out; native treats a missing key as unset.
        internal static EventValue Text(string key, string value)
            => value == null ? null : new EventValue { key = key ?? "", type = "string", value = value };

        internal static EventValue Integer(string key, long? value)
            => value == null ? null : new EventValue { key = key ?? "", type = "long", value = value.Value.ToString(CultureInfo.InvariantCulture) };

        internal static EventValue Number(string key, double value)
            => new EventValue { key = key ?? "", type = "double", value = value.ToString("R", CultureInfo.InvariantCulture) };

        internal static EventValue Flag(string key, bool? value)
            => value == null ? null : new EventValue { key = key ?? "", type = "bool", value = value.Value ? "true" : "false" };
    }

    /// <summary>
    /// The store's proof of a purchase, for server-side verification: on Google Play the purchase token
    /// with its signature, on the App Store the signed transaction (JWS).
    /// </summary>
    public sealed class AlmediaStoreReceipt
    {
        public AlmediaStoreReceipt(string token, string signature = null)
        {
            Token = token;
            Signature = signature;
        }

        public string Token { get; }

        public string Signature { get; }
    }
}
