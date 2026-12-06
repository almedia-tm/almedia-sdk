using System;
using System.Collections.Generic;
using AppsFlyerSDK;
using UnityEngine;

namespace AlmediaSDK.AppsFlyerIntegration
{
    /// <summary>
    /// Wraps the host's <see cref="IAppsFlyerNativeBridge"/> so every AppsFlyer in-app event is
    /// forwarded untouched to the real bridge and also copied to Almedia as a custom event, and every
    /// <c>logAdRevenue</c> as an <c>ad_impression</c>, and every <c>validateAndSendInAppPurchase</c> as a purchase.
    /// Every other member delegates straight through, so the
    /// host's AppsFlyer integration behaves exactly as before.
    ///
    /// The pass-through surface mirrors plugins 6.15.1-6.18.3 member for member - a plugin version that
    /// changes the interface breaks this assembly at compile time (deliberately visible, never
    /// a silent event loss), which is why the asmdef pins the supported version range.
    /// </summary>
    internal class AlmediaAppsFlyerBridgeDecorator : IAppsFlyerNativeBridge
    {
        private readonly IAppsFlyerNativeBridge _inner;
        private readonly string _pluginVersion;

        internal AlmediaAppsFlyerBridgeDecorator(IAppsFlyerNativeBridge inner, string pluginVersion)
        {
            _inner = inner;
            _pluginVersion = pluginVersion;
        }

        internal IAppsFlyerNativeBridge Inner => _inner;

        // AppsFlyer reaches platform-only calls through `instance is IAppsFlyerAndroidBridge` / `IAppsFlyerIOSBridge`.
        internal static AlmediaAppsFlyerBridgeDecorator Wrap(IAppsFlyerNativeBridge inner, string pluginVersion)
        {
            if (inner is IAppsFlyerAndroidBridge android) return new AndroidBridgeDecorator(android, pluginVersion);
            if (inner is IAppsFlyerIOSBridge ios) return new IOSBridgeDecorator(ios, pluginVersion);
            return new AlmediaAppsFlyerBridgeDecorator(inner, pluginVersion);
        }

        public void sendEvent(string eventName, Dictionary<string, string> eventValues, bool onInAppResponse, string CallBackObjectName)
        {
            // The host's attribution flow comes first and must never be affected by our copy.
            _inner.sendEvent(eventName, eventValues, onInAppResponse, CallBackObjectName);
            Capture(() => ToEvent(eventName, eventValues));
        }

        public void logAdRevenue(AFAdRevenueData adRevenueData, Dictionary<string, string> additionalParameters)
        {
            _inner.logAdRevenue(adRevenueData, additionalParameters);
            if (adRevenueData != null) Capture(() => ToAdImpression(adRevenueData, additionalParameters));
        }

        protected void Capture(Func<AlmediaEvent> read)
        {
            try
            {
                // stopSDK(true) is AppsFlyer's opt-out: it sends nothing, so neither do we.
                if (_inner.isSDKStopped()) return;
                var e = read();
                if (e != null) Almedia.RecordEvent(e, AppsFlyerEventMapping.Source, _pluginVersion);
            }
            catch
            {
                // Swallow: a failure copying the event to Almedia must not break AppsFlyer.
            }
        }

        internal static AlmediaEvent ToAdImpression(AFAdRevenueData data, Dictionary<string, string> additionalParameters)
            => AppsFlyerEventMapping.ToAdImpression(data.monetizationNetwork, data.mediationNetwork.ToString(),
                data.currencyIso4217Code, data.eventRevenue, additionalParameters);

        internal static AlmediaEvent ToEvent(string eventName, Dictionary<string, string> eventValues)
            => AppsFlyerEventMapping.ToEvent(eventName, eventValues);

        // Pass-throughs, in the interface's declaration order.

        public bool isInit
        {
            get => _inner.isInit;
            set => _inner.isInit = value;
        }

        public void startSDK(bool onRequestResponse, string CallBackObjectName) => _inner.startSDK(onRequestResponse, CallBackObjectName);

        public void stopSDK(bool isSDKStopped) => _inner.stopSDK(isSDKStopped);

        public bool isSDKStopped() => _inner.isSDKStopped();

        public string getSdkVersion() => _inner.getSdkVersion();

        public void setCustomerUserId(string id) => _inner.setCustomerUserId(id);

        public void setAppInviteOneLinkID(string oneLinkId) => _inner.setAppInviteOneLinkID(oneLinkId);

        public void setAdditionalData(Dictionary<string, string> customData) => _inner.setAdditionalData(customData);

        public void setDeepLinkTimeout(long deepLinkTimeout) => _inner.setDeepLinkTimeout(deepLinkTimeout);

        public void setResolveDeepLinkURLs(params string[] urls) => _inner.setResolveDeepLinkURLs(urls);

        public void setOneLinkCustomDomain(params string[] domains) => _inner.setOneLinkCustomDomain(domains);

        public void setCurrencyCode(string currencyCode) => _inner.setCurrencyCode(currencyCode);

        public void recordLocation(double latitude, double longitude) => _inner.recordLocation(latitude, longitude);

        public void anonymizeUser(bool shouldAnonymizeUser) => _inner.anonymizeUser(shouldAnonymizeUser);

        public string getAppsFlyerId() => _inner.getAppsFlyerId();

        public void enableTCFDataCollection(bool shouldCollectTcfData) => _inner.enableTCFDataCollection(shouldCollectTcfData);

        public void setConsentData(AppsFlyerConsent appsFlyerConsent) => _inner.setConsentData(appsFlyerConsent);

        public void setMinTimeBetweenSessions(int seconds) => _inner.setMinTimeBetweenSessions(seconds);

        public void setHost(string hostPrefixName, string hostName) => _inner.setHost(hostPrefixName, hostName);

        public void setPhoneNumber(string phoneNumber) => _inner.setPhoneNumber(phoneNumber);

        public void setSharingFilterForAllPartners() => _inner.setSharingFilterForAllPartners();

        public void setSharingFilter(params string[] partners) => _inner.setSharingFilter(partners);

        public void getConversionData(string objectName) => _inner.getConversionData(objectName);

        public void attributeAndOpenStore(string appID, string campaign, Dictionary<string, string> userParams, MonoBehaviour gameObject) =>
            _inner.attributeAndOpenStore(appID, campaign, userParams, gameObject);

        public void recordCrossPromoteImpression(string appID, string campaign, Dictionary<string, string> parameters) =>
            _inner.recordCrossPromoteImpression(appID, campaign, parameters);

        public void generateUserInviteLink(Dictionary<string, string> parameters, MonoBehaviour gameObject) =>
            _inner.generateUserInviteLink(parameters, gameObject);

        public void addPushNotificationDeepLinkPath(params string[] paths) => _inner.addPushNotificationDeepLinkPath(paths);

        public void setUserEmails(EmailCryptType cryptType, params string[] userEmails) => _inner.setUserEmails(cryptType, userEmails);

        public void subscribeForDeepLink(string objectName) => _inner.subscribeForDeepLink(objectName);

        public void setIsDebug(bool shouldEnable) => _inner.setIsDebug(shouldEnable);

        public void setPartnerData(string partnerId, Dictionary<string, string> partnerInfo) => _inner.setPartnerData(partnerId, partnerInfo);
    }

    internal sealed class AndroidBridgeDecorator : AlmediaAppsFlyerBridgeDecorator, IAppsFlyerAndroidBridge
    {
        private readonly IAppsFlyerAndroidBridge _android;

        internal AndroidBridgeDecorator(IAppsFlyerAndroidBridge inner, string pluginVersion) : base(inner, pluginVersion)
        {
            _android = inner;
        }

        public void updateServerUninstallToken(string token) => _android.updateServerUninstallToken(token);

        public void setImeiData(string imei) => _android.setImeiData(imei);

        public void setAndroidIdData(string androidId) => _android.setAndroidIdData(androidId);

        public void waitForCustomerUserId(bool wait) => _android.waitForCustomerUserId(wait);

        public void setCustomerIdAndStartSDK(string id) => _android.setCustomerIdAndStartSDK(id);

        public string getOutOfStore() => _android.getOutOfStore();

        public void setOutOfStore(string sourceName) => _android.setOutOfStore(sourceName);

        public void setCollectAndroidID(bool isCollect) => _android.setCollectAndroidID(isCollect);

        public void setCollectIMEI(bool isCollect) => _android.setCollectIMEI(isCollect);

        public void setIsUpdate(bool isUpdate) => _android.setIsUpdate(isUpdate);

        public void setPreinstallAttribution(string mediaSource, string campaign, string siteId) =>
            _android.setPreinstallAttribution(mediaSource, campaign, siteId);

        public bool isPreInstalledApp() => _android.isPreInstalledApp();

        public string getAttributionId() => _android.getAttributionId();

        public void handlePushNotifications() => _android.handlePushNotifications();

        public void validateAndSendInAppPurchase(string publicKey, string signature, string purchaseData, string price,
            string currency, Dictionary<string, string> additionalParameters, MonoBehaviour gameObject)
        {
            _android.validateAndSendInAppPurchase(publicKey, signature, purchaseData, price, currency, additionalParameters, gameObject);
            Capture(() => AppsFlyerPurchases.FromLegacyAndroid(signature, purchaseData, price, currency, additionalParameters));
        }

        public void validateAndSendInAppPurchase(AFPurchaseDetailsAndroid details, Dictionary<string, string> purchaseAdditionalDetails,
            MonoBehaviour gameObject)
        {
            _android.validateAndSendInAppPurchase(details, purchaseAdditionalDetails, gameObject);
            Capture(() => AppsFlyerPurchases.FromAndroid(details, purchaseAdditionalDetails));
        }

        public void setCollectOaid(bool isCollect) => _android.setCollectOaid(isCollect);

        public void setDisableAdvertisingIdentifiers(bool disable) => _android.setDisableAdvertisingIdentifiers(disable);

        public void setDisableNetworkData(bool disable) => _android.setDisableNetworkData(disable);
    }

    internal sealed class IOSBridgeDecorator : AlmediaAppsFlyerBridgeDecorator, IAppsFlyerIOSBridge
    {
        private readonly IAppsFlyerIOSBridge _ios;

        internal IOSBridgeDecorator(IAppsFlyerIOSBridge inner, string pluginVersion) : base(inner, pluginVersion)
        {
            _ios = inner;
        }

        public void setDisableCollectAppleAdSupport(bool disable) => _ios.setDisableCollectAppleAdSupport(disable);

        public void setShouldCollectDeviceName(bool shouldCollectDeviceName) => _ios.setShouldCollectDeviceName(shouldCollectDeviceName);

        public void setDisableCollectIAd(bool disableCollectIAd) => _ios.setDisableCollectIAd(disableCollectIAd);

        public void setUseReceiptValidationSandbox(bool useReceiptValidationSandbox) =>
            _ios.setUseReceiptValidationSandbox(useReceiptValidationSandbox);

        public void setUseUninstallSandbox(bool useUninstallSandbox) => _ios.setUseUninstallSandbox(useUninstallSandbox);

        public void validateAndSendInAppPurchase(string productIdentifier, string price, string currency, string transactionId,
            Dictionary<string, string> additionalParameters, MonoBehaviour gameObject)
        {
            _ios.validateAndSendInAppPurchase(productIdentifier, price, currency, transactionId, additionalParameters, gameObject);
            Capture(() => AppsFlyerEventMapping.ToValidatedPurchase(productIdentifier, transactionId, null, false,
                additionalParameters, price, currency));
        }

        public void validateAndSendInAppPurchase(AFSDKPurchaseDetailsIOS details, Dictionary<string, string> purchaseAdditionalDetails,
            MonoBehaviour gameObject)
        {
            _ios.validateAndSendInAppPurchase(details, purchaseAdditionalDetails, gameObject);
            Capture(() => AppsFlyerPurchases.FromIOS(details, purchaseAdditionalDetails));
        }

        public void registerUninstall(byte[] deviceToken) => _ios.registerUninstall(deviceToken);

        public void handleOpenUrl(string url, string sourceApplication, string annotation) =>
            _ios.handleOpenUrl(url, sourceApplication, annotation);

        public void waitForATTUserAuthorizationWithTimeoutInterval(int timeoutInterval) =>
            _ios.waitForATTUserAuthorizationWithTimeoutInterval(timeoutInterval);

        public void setCurrentDeviceLanguage(string language) => _ios.setCurrentDeviceLanguage(language);

        public void disableSKAdNetwork(bool isDisabled) => _ios.disableSKAdNetwork(isDisabled);

        public void disableIDFVCollection(bool isDisabled) => _ios.disableIDFVCollection(isDisabled);
    }
}
