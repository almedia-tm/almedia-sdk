using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace AlmediaSDK
{
    // AppsFlyer's event and ad revenue values as Almedia events, shared by every AppsFlyer version's capture.
    internal static class AppsFlyerEventMapping
    {
        internal const string Source = "appsflyer_auto";

        internal static AlmediaEvent ToAdImpression(string network, string mediation, string currency, double revenue,
            Dictionary<string, string> additionalParameters)
        {
            var extra = new Dictionary<string, string>(additionalParameters ?? new Dictionary<string, string>());
            string Take(string key)
            {
                if (!extra.TryGetValue(key, out var value)) return null;
                extra.Remove(key);
                return string.IsNullOrWhiteSpace(value) ? null : value;
            }

            var e = AlmediaEvent.AdImpression(
                network, revenue, currency,
                mediation: mediation,
                adUnitId: Take("ad_unit"),
                placement: Take("placement"),
                adType: Take("ad_type"));
            foreach (var pair in extra.OrderBy(p => p.Key, StringComparer.Ordinal))
                e = e.Param(pair.Key, pair.Value);
            return e;
        }

        internal static AlmediaEvent ToEvent(string eventName, Dictionary<string, string> eventValues)
        {
            var properties = new Dictionary<string, string>(eventValues ?? new Dictionary<string, string>());
            var e = TakeRevenue(properties, out var revenue, out var currency)
                ? AlmediaEvent.Custom(eventName, revenue, currency)
                : AlmediaEvent.Custom(eventName);
            return WithParams(e, properties);
        }

        // Without a price from the call (AppsFlyer 7, and 6.x from 6.17.5) it is a standard purchase only when the host
        // adds af_revenue and af_currency; otherwise it is the af_purchase AppsFlyer itself logs after validating.
        internal static AlmediaEvent ToValidatedPurchase(string productId, string transactionId, string purchaseToken,
            bool subscription, Dictionary<string, string> additionalParameters,
            string price = null, string currency = null, string signature = null)
        {
            var properties = new Dictionary<string, string>(additionalParameters ?? new Dictionary<string, string>());
            if (!Blank(price) && !Blank(currency))
            {
                properties["af_revenue"] = price;
                properties["af_currency"] = currency;
            }
            var id = Blank(transactionId) ? purchaseToken : transactionId;
            if (!Blank(productId) && !Blank(id) && id.Length <= MaxFieldLength &&
                TakeRevenue(properties, out var revenue, out var revenueCurrency))
            {
                var receipt = Blank(purchaseToken) ? null : new AlmediaStoreReceipt(purchaseToken, Blank(signature) ? null : signature);
                var purchase = subscription
                    ? AlmediaEvent.SubscriptionStarted(productId, revenue, revenueCurrency, id, receipt)
                    : AlmediaEvent.Purchase(productId, revenue, revenueCurrency, id, receipt: receipt);
                return WithParams(purchase, properties);
            }

            void Put(string key, string value)
            {
                if (!Blank(value) && !properties.ContainsKey(key)) properties[key] = value;
            }
            Put("af_content_id", productId);
            Put("purchase_type", subscription ? "subscription" : "one_time_purchase");
            Put("transaction_id", transactionId);
            Put("purchase_token", purchaseToken);
            return ToEvent("af_purchase", properties);
        }

        // The native limit for a text field such as transaction_id.
        private const int MaxFieldLength = 256;

        // Revenue moves out of the params only as a pair the event validation accepts; anything else stays a param.
        private static bool TakeRevenue(Dictionary<string, string> properties, out double revenue, out string currency)
        {
            currency = null;
            if (!properties.TryGetValue("af_revenue", out var rawRevenue) ||
                !double.TryParse(rawRevenue, NumberStyles.Float, CultureInfo.InvariantCulture, out revenue) ||
                double.IsNaN(revenue) || double.IsInfinity(revenue) || revenue < 0 ||
                !properties.TryGetValue("af_currency", out var rawCurrency) || !IsCurrencyCode(rawCurrency, out currency))
            {
                revenue = 0;
                return false;
            }
            properties.Remove("af_revenue");
            properties.Remove("af_currency");
            return true;
        }

        private static AlmediaEvent WithParams(AlmediaEvent e, Dictionary<string, string> properties)
        {
            foreach (var pair in properties.OrderBy(p => p.Key, StringComparer.Ordinal))
                e = e.Param(pair.Key, pair.Value);
            return e;
        }

        private static bool Blank(string value) => string.IsNullOrWhiteSpace(value);

        private static bool IsCurrencyCode(string raw, out string code)
        {
            code = raw?.Trim().ToUpperInvariant() ?? "";
            return code.Length == 3 && code.All(c => c >= 'A' && c <= 'Z');
        }
    }
}
