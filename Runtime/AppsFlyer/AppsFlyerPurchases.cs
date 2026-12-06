using System;
using System.Collections.Generic;
using AppsFlyerSDK;
using UnityEngine;

namespace AlmediaSDK.AppsFlyerIntegration
{
    // The details types change members inside 6.15.1-6.18.3 (price and currency until 6.17.1, purchaseType from 6.17.5),
    // so those are read by name.
    internal static class AppsFlyerPurchases
    {
        internal static AlmediaEvent FromAndroid(AFPurchaseDetailsAndroid details, Dictionary<string, string> additionalParameters)
            => details == null ? null : AppsFlyerEventMapping.ToValidatedPurchase(details.productId, null, details.purchaseToken,
                IsSubscription(details), additionalParameters, Text(details, "price"), Text(details, "currency"));

        internal static AlmediaEvent FromIOS(AFSDKPurchaseDetailsIOS details, Dictionary<string, string> additionalParameters)
            => details == null ? null : AppsFlyerEventMapping.ToValidatedPurchase(details.productId, details.transactionId, null,
                IsSubscription(details), additionalParameters, Text(details, "price"), Text(details, "currency"));

        // purchaseData is the Google Play purchase JSON, which the signature signs.
        internal static AlmediaEvent FromLegacyAndroid(string signature, string purchaseData, string price, string currency,
            Dictionary<string, string> additionalParameters)
        {
            var purchase = PlayPurchase.Parse(purchaseData);
            if (purchase == null) return null;
            var productId = string.IsNullOrWhiteSpace(purchase.productId) && purchase.productIds?.Length > 0
                ? purchase.productIds[0]
                : purchase.productId;
            return AppsFlyerEventMapping.ToValidatedPurchase(productId, purchase.orderId, purchase.purchaseToken, false,
                additionalParameters, price, currency, signature);
        }

        private static string Text(object details, string property)
            => details.GetType().GetProperty(property)?.GetValue(details) as string;

        private static bool IsSubscription(object details)
            => details.GetType().GetProperty("purchaseType")?.GetValue(details)?.ToString() == "Subscription";

        [Serializable]
        internal class PlayPurchase
        {
            public string orderId;
            public string productId;
            public string[] productIds;
            public string purchaseToken;

            internal static PlayPurchase Parse(string json)
            {
                if (string.IsNullOrWhiteSpace(json)) return null;
                try
                {
                    return JsonUtility.FromJson<PlayPurchase>(json);
                }
                catch (Exception)
                {
                    return null;
                }
            }
        }
    }
}
