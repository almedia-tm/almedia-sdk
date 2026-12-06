using System;

namespace AlmediaSDK
{
    /// <summary>
    /// Wire payload for <c>OnButtonStateChanged</c>. Native sends <c>hasState</c> false and no <c>state</c> key
    /// when there is nothing to show; JsonUtility cannot carry null, so the flag is the discriminator, as for
    /// progress.
    /// </summary>
    [Serializable]
    internal class ButtonStateChangedResponse
    {
        public bool hasState;
        public ButtonStateItem state = new ButtonStateItem();
    }

    /// <summary>The state inside <see cref="ButtonStateChangedResponse"/>. Native omits an absent string, so "" means none.</summary>
    [Serializable]
    internal class ButtonStateItem
    {
        public string presentationId = "";
        public string source = "";
        public string timestamp = "";
        public string indicator = "";
        public string badge = "";
        public bool hasCountdown;
        public CountdownItem countdown = new CountdownItem();
        public bool hasProgress;
        public TaskProgressItem progress = new TaskProgressItem();
        public string actionType = "";
        public string actionUrl = "";
    }

    [Serializable]
    internal class CountdownItem
    {
        public string endsAt = "";
    }
}
