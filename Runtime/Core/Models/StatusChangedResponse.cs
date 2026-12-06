namespace AlmediaSDK
{
    [System.Serializable]
    internal class StatusChangedResponse
    {
        public string status = "";

        // Optional on the wire; the initializers are the compatibility defaults for an
        // older native plugin that omits the fields. Screen availability stays fail-open.
        public string reason = "";
        public bool canShowRewardHub = true;
        public bool canShowOffer = true;

        // Bundled natives always send it.
        public bool canShowLink;
        public bool canShowBoost;
    }
}
