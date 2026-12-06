using System;

namespace AlmediaSDK
{
    /// <summary>
    /// Bridge payload for <see cref="Almedia.Track"/>: the factory type and its arguments. JsonUtility
    /// has no dictionaries or nullable numbers, so values travel as typed key/value entries in
    /// invariant-culture text and an empty string means absent. Native validates and answers with a
    /// result code.
    /// </summary>
    [Serializable]
    internal class EventRequest
    {
        public string type;
        public string name;
        public string revenue;
        public string currency;
        public EventValue[] fields;
        public EventValue[] @params;
        public string dedupId;
        public string receiptToken;
        public string receiptSignature;
        public string source;
        public string mmpPluginVersion;
    }

    /// <summary><c>type</c> is <c>string</c>, <c>long</c>, <c>double</c> or <c>bool</c>.</summary>
    [Serializable]
    internal class EventValue
    {
        public string key;
        public string type;
        public string value;
    }
}
