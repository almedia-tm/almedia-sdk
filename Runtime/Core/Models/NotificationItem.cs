namespace AlmediaSDK
{
    [System.Serializable]
    internal class NotificationItem
    {
        public string id = "";
        public string title = "";
        public string message = "";
        public string timestamp = "";

        // Presentation hint, "popup" or "tray"; native maps unrecognized server
        // values to "popup" before building this payload.
        public string type = "";

        // Optional on the wire: native omits the key entirely when absent, which
        // JsonUtility reads as this default. "" therefore means "no icon".
        public string iconUrl = "";

        // "openWebview", "openBrowser", "showRewardHub", "showOffer" or "showLink". Native
        // omits both keys for an informational notification, and actionUrl for an action
        // without a URL.
        public string actionType = "";
        public string actionUrl = "";
    }
}
