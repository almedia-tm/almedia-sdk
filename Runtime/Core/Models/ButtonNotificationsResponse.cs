using System;

namespace AlmediaSDK
{
    /// <summary>Wire payload for <c>OnButtonNotifications</c>: one batch per poll that carried any, in server order.</summary>
    [Serializable]
    internal class ButtonNotificationsResponse
    {
        public ButtonNotificationItem[] notifications = Array.Empty<ButtonNotificationItem>();
    }

    /// <summary>One message inside <see cref="ButtonNotificationsResponse"/>. Native omits an absent string, so "" means none.</summary>
    [Serializable]
    internal class ButtonNotificationItem
    {
        public string id = "";
        public string timestamp = "";
        public string display = "";
        public string icon = "";
        public string headline = "";
        public string bodyTemplate = "";
        public bool hasReward;
        public RewardPointsItem reward = new RewardPointsItem();
        public bool hasInGameReward;
        public InGameRewardItem inGameReward = new InGameRewardItem();
        public string effect = "";
        public string actionType = "";
        public string actionUrl = "";
    }
}
