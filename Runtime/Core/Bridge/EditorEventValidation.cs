#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using UnityEngine;

namespace AlmediaSDK.Bridge
{
    // The native SDKs' event checks and warnings (BridgeEvents.swift, EventValidation.swift), so the Editor drops what a device would.
    internal class EditorEventValidation
    {
        private const int MaxNameLength = 100;
        private const int MaxTextLength = 256;
        private const int MaxParams = 25;
        private const int MaxKeyLength = 40;
        private const int MaxValueLength = 1000;
        private const int MaxGlobalParams = 10;
        private const int MaxPluginVersionLength = 32;
        private const int MaxLoggedSourceLength = 40;
        private const double MaxRevenue = 1_000_000_000d;
        private const long MaxQuantity = 1_000;
        private const long MaxLevel = 1_000_000_000;
        private const string ReservedPrefix = "alm_";
        private const NumberStyles DecimalStyle = NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint | NumberStyles.AllowExponent;

        private static readonly HashSet<string> StandardNames = new HashSet<string>
        {
            "level_achieved", "tutorial_completed", "achievement_unlocked", "purchase", "refund",
            "subscription_started", "trial_started", "ad_impression", "virtual_currency_earned",
            "virtual_currency_spent", "registration", "login",
        };

        private static readonly HashSet<string> Sources = new HashSet<string> { "api", "adjust_auto", "appsflyer_auto" };

        private readonly Dictionary<string, object> _globals = new Dictionary<string, object>();

        private enum Rule { Text, OptionalText, NonNegative, Count, Number, Flag }

        private struct Field
        {
            public string Key;
            public object Value;
            public Rule Rule;
            public long Max;
        }

        private class Draft
        {
            public string Name;
            public bool IsCustom;
            public Field[] Fields = new Field[0];
            public double? Revenue;
            public string Currency;
            public bool Negate;
            public bool Positive;
            public string ReceiptToken;
            public string ReceiptSignature;
            public readonly List<KeyValuePair<string, object>> Params = new List<KeyValuePair<string, object>>();
            public string Dedup;
        }

        internal void SetGlobal(string key, string type, string value)
        {
            var typed = Typed(type, value);
            if (typed == null)
            {
                AlmediaLog.Warning($"Global event param '{key}' ignored - '{value}' is not a {type}");
                return;
            }
            var cleanKey = CleanKey(key, typed);
            if (cleanKey == null)
            {
                AlmediaLog.Warning($"Global event param '{key}' ignored - invalid key or value");
                return;
            }
            if (!_globals.ContainsKey(cleanKey) && _globals.Count >= MaxGlobalParams)
            {
                AlmediaLog.Warning($"Global event param '{cleanKey}' ignored - at most {MaxGlobalParams}");
                return;
            }
            _globals[cleanKey] = typed;
        }

        internal void RemoveGlobal(string key) => _globals.Remove((key ?? "").Trim());

        internal void ClearGlobals() => _globals.Clear();

        /// <summary>The event a device would send, without its seq, id and timestamp; null when it would drop it.</summary>
        internal Dictionary<string, object> Track(string json)
        {
            EventRequest request = null;
            try
            {
                request = JsonUtility.FromJson<EventRequest>(json);
            }
            catch (ArgumentException)
            {
            }
            if (request?.type == null)
            {
                AlmediaLog.Error("Failed to parse event");
                return null;
            }

            var type = request.type;
            double? amount = null;
            var revenue = request.revenue ?? "";
            if (revenue.Length > 0)
            {
                if (!double.TryParse(revenue, DecimalStyle, CultureInfo.InvariantCulture, out var parsed))
                    return Drop($"Event '{type}' rejected - unparseable revenue '{revenue}'");
                amount = parsed;
            }
            var draft = Describe(request, amount);
            if (draft == null) return Drop($"Event '{type}' rejected - missing or malformed fields");
            var source = string.IsNullOrEmpty(request.source) ? "api" : request.source;
            if (!Sources.Contains(source)) return Drop($"Event '{type}' rejected - unknown source '{Prefix(source, MaxLoggedSourceLength)}'");
            foreach (var param in request.@params ?? new EventValue[0])
            {
                if (Typed(param.type, param.value) == null)
                    AlmediaLog.Warning($"Event '{type}' param '{param.key}' dropped - '{param.value}' is not a {param.type}");
            }
            var version = (request.mmpPluginVersion ?? "").Trim();
            var versionFits = Fits(version, MaxPluginVersionLength);
            if (!versionFits)
                AlmediaLog.Warning($"Event '{type}' plugin version dropped - over {MaxPluginVersionLength} characters");
            return Validate(draft, source, versionFits && version.Length > 0 ? version : null);
        }

        // The event the request describes, or null when a field the factory needs is missing or malformed.
        private static Draft Describe(EventRequest request, double? amount)
        {
            var byKey = new Dictionary<string, EventValue>();
            foreach (var field in request.fields ?? new EventValue[0]) byKey[field.key ?? ""] = field;
            var malformed = false;

            object Present(string key)
            {
                if (!byKey.TryGetValue(key, out var entry)) return null;
                var value = Typed(entry.type, entry.value);
                if (value == null) malformed = true;
                return value;
            }
            string Text(string key)
            {
                var value = Present(key);
                if (value != null && !(value is string)) malformed = true;
                return value as string;
            }
            long? Long(string key)
            {
                var value = Present(key);
                if (value != null && !(value is long)) malformed = true;
                return value as long?;
            }
            bool? Flag(string key)
            {
                var value = Present(key);
                if (value != null && !(value is bool)) malformed = true;
                return value as bool?;
            }
            Field F(string key, object value, Rule rule, long max = long.MaxValue)
                => new Field { Key = key, Value = value, Rule = rule, Max = max };

            var sku = Text("sku");
            var transactionId = Text("transaction_id");
            var draft = new Draft { Name = request.type, Currency = request.currency ?? "" };
            var hasReceipt = false;
            switch (request.type)
            {
                case "level_achieved":
                    var level = Long("level");
                    if (level == null) return null;
                    draft.Fields = new[] { F("level", level, Rule.NonNegative, MaxLevel), F("score", Long("score"), Rule.Number) };
                    break;
                case "tutorial_completed":
                    draft.Fields = new[] { F("tutorial_id", Text("tutorial_id"), Rule.OptionalText), F("success", Flag("success"), Rule.Flag) };
                    break;
                case "achievement_unlocked":
                    var achievementId = Text("achievement_id");
                    if (achievementId == null) return null;
                    draft.Fields = new[] { F("achievement_id", achievementId, Rule.Text) };
                    break;
                case "purchase":
                case "refund":
                case "subscription_started":
                    if (sku == null || amount == null || transactionId == null) return null;
                    var fields = new List<Field> { F("sku", sku, Rule.Text), F("transaction_id", transactionId, Rule.Text) };
                    if (request.type == "purchase") fields.Add(F("quantity", Long("quantity") ?? 1, Rule.Count, MaxQuantity));
                    draft.Fields = fields.ToArray();
                    draft.Revenue = amount;
                    draft.Negate = request.type == "refund";
                    hasReceipt = request.type != "refund";
                    break;
                case "trial_started":
                    if (sku == null) return null;
                    draft.Fields = new[] { F("sku", sku, Rule.Text) };
                    break;
                case "ad_impression":
                    var network = Text("network");
                    if (network == null || amount == null) return null;
                    draft.Fields = new[] { F("network", network, Rule.Text) }
                        .Concat(new[] { "mediation", "ad_unit_id", "placement", "ad_type", "precision", "impression_id" }
                            .Select(key => F(key, Text(key), Rule.OptionalText)))
                        .ToArray();
                    draft.Revenue = amount;
                    draft.Positive = true;
                    break;
                case "virtual_currency_earned":
                case "virtual_currency_spent":
                    var currencyName = Text("virtual_currency_name");
                    var units = Long("amount");
                    if (currencyName == null || units == null) return null;
                    draft.Fields = new[]
                    {
                        F("virtual_currency_name", currencyName, Rule.Text), F("amount", units, Rule.NonNegative),
                        F("item_id", Text("item_id"), Rule.OptionalText),
                    };
                    break;
                case "registration":
                    draft.Fields = new[] { F("method", Text("method"), Rule.OptionalText) };
                    break;
                case "login":
                    break;
                case "custom":
                    draft.Name = request.name ?? "";
                    draft.IsCustom = true;
                    draft.Revenue = amount;
                    break;
                default:
                    return null;
            }
            if (hasReceipt && !string.IsNullOrEmpty(request.receiptToken))
            {
                draft.ReceiptToken = request.receiptToken;
                draft.ReceiptSignature = string.IsNullOrEmpty(request.receiptSignature) ? null : request.receiptSignature;
            }
            foreach (var param in request.@params ?? new EventValue[0])
            {
                var value = Typed(param.type, param.value);
                if (value != null) draft.Params.Add(new KeyValuePair<string, object>(param.key ?? "", value));
            }
            if (malformed) return null;
            draft.Dedup = string.IsNullOrEmpty(request.dedupId) ? null : request.dedupId;
            return draft;
        }

        private Dictionary<string, object> Validate(Draft draft, string source, string pluginVersion)
        {
            var name = draft.Name.Trim();
            if (draft.IsCustom)
            {
                if (name.Length == 0 || !Fits(name, MaxNameLength))
                    return Reject(draft, $"name must be 1..{MaxNameLength} chars");
                if (StandardNames.Contains(name) || name.ToLowerInvariant().StartsWith(ReservedPrefix, StringComparison.Ordinal))
                    return Reject(draft, $"'{name}' is reserved - use the matching AlmediaEvent factory");
            }

            var fields = new Dictionary<string, object>();
            foreach (var field in draft.Fields)
            {
                if (!Clean(field, out var value)) return Reject(draft, $"invalid {field.Key}");
                if (value != null) fields[field.Key] = value;
            }

            double? revenue = null;
            string currency = null;
            if (draft.Revenue is double amount)
            {
                if (double.IsNaN(amount) || double.IsInfinity(amount) || amount < 0 || (draft.Positive && amount == 0))
                    return Reject(draft, $"revenue must be a finite number {(draft.Positive ? "above" : "of at least")} 0");
                if (amount > MaxRevenue) return Reject(draft, $"revenue must be at most {(long)MaxRevenue}");
                currency = draft.Currency.Trim().ToUpperInvariant();
                if (currency.Length != 3 || currency.Any(c => c < 'A' || c > 'Z')) return Reject(draft, "currency must be a 3-letter code");
                revenue = draft.Negate ? -amount : amount;
            }

            Dictionary<string, object> receipt = null;
            if (draft.ReceiptToken != null)
            {
                var token = draft.ReceiptToken.Trim();
                if (token.Length == 0) return Reject(draft, "invalid receipt token");
                receipt = new Dictionary<string, object> { ["token"] = token };
                var signature = draft.ReceiptSignature?.Trim();
                if (!string.IsNullOrEmpty(signature)) receipt["signature"] = signature;
            }

            var properties = new Dictionary<string, object>(_globals);
            foreach (var param in CleanParams(draft, fields, name)) properties[param.Key] = param.Value;
            foreach (var field in fields) properties[field.Key] = field.Value;

            var payload = new Dictionary<string, object> { ["name"] = name, ["source"] = source, ["properties"] = properties };
            if (revenue != null)
            {
                payload["revenue"] = revenue.Value;
                payload["currency"] = currency;
            }
            if (draft.Dedup != null)
            {
                var dedup = draft.Dedup.Trim();
                if (dedup.Length > 0 && Fits(dedup, MaxTextLength)) payload["dedup_id"] = dedup;
                else AlmediaLog.Warning($"Event '{name}': invalid dedupId dropped");
            }
            if (receipt != null) payload["receipt"] = receipt;
            if (pluginVersion != null) payload["mmp_plugin_version"] = pluginVersion;

            // A store receipt is a purchase credential: never in a log, as on device.
            var logged = payload.Where(entry => entry.Key != "receipt").ToDictionary(entry => entry.Key, entry => entry.Value);
            AlmediaLog.Debug($"Editor mock: event '{name}' accepted {ToJson(logged)}");
            return new Dictionary<string, object> { ["eventType"] = draft.IsCustom ? "custom" : name, ["payload"] = payload };
        }

        // Last write per key wins; the cap keeps the lowest keys, in code point order, as every platform does.
        private static IEnumerable<KeyValuePair<string, object>> CleanParams(Draft draft, Dictionary<string, object> fields, string name)
        {
            var valid = new Dictionary<string, object>();
            var dropped = 0;
            foreach (var param in draft.Params)
            {
                var key = CleanKey(param.Key, param.Value);
                if (key == null || fields.ContainsKey(key)) dropped++;
                else valid[key] = param.Value;
            }
            var kept = valid.OrderBy(entry => entry.Key, Comparer<string>.Create(CompareCodePoints)).Take(MaxParams).ToList();
            dropped += valid.Count - kept.Count;
            if (dropped > 0) AlmediaLog.Warning($"Event '{name}': dropped {dropped} invalid or excess params");
            return kept;
        }

        private static string CleanKey(string key, object value)
        {
            var clean = (key ?? "").Trim();
            if (clean.Length == 0 || !Fits(clean, MaxKeyLength)) return null;
            if (value is string text && !Fits(text, MaxValueLength)) return null;
            return clean;
        }

        // False: invalid. True with a null value: an absent optional field.
        private static bool Clean(Field field, out object value)
        {
            value = null;
            switch (field.Rule)
            {
                case Rule.Text:
                case Rule.OptionalText:
                    var text = (field.Value as string)?.Trim();
                    if (string.IsNullOrEmpty(text)) return field.Rule == Rule.OptionalText;
                    if (!Fits(text, MaxTextLength)) return false;
                    value = text;
                    return true;
                case Rule.NonNegative:
                case Rule.Count:
                    var number = (long)field.Value;
                    if (number < (field.Rule == Rule.Count ? 1 : 0) || number > field.Max) return false;
                    value = number;
                    return true;
                default:
                    value = field.Value;
                    return true;
            }
        }

        private Dictionary<string, object> Reject(Draft draft, string message) => Drop($"Event '{draft.Name}' rejected - {message}");

        private static Dictionary<string, object> Drop(string warning)
        {
            AlmediaLog.Warning(warning);
            return null;
        }

        private static object Typed(string type, string value)
        {
            value = value ?? "";
            switch (type)
            {
                case "string":
                    return value;
                case "long":
                    return long.TryParse(value, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var integer) ? integer : (object)null;
                case "double":
                    return double.TryParse(value, DecimalStyle, CultureInfo.InvariantCulture, out var number) && !double.IsNaN(number) && !double.IsInfinity(number)
                        ? number
                        : (object)null;
                case "bool":
                    return value == "true" ? true : value == "false" ? false : (object)null;
                default:
                    return null;
            }
        }

        // Counts characters as a player sees them, as the native SDKs do.
        private static bool Fits(string text, int limit) => text.Length <= limit || new StringInfo(text).LengthInTextElements <= limit;

        private static string Prefix(string text, int length)
        {
            var info = new StringInfo(text);
            return info.LengthInTextElements <= length ? text : info.SubstringByTextElements(0, length);
        }

        private static int CompareCodePoints(string a, string b)
        {
            var i = 0;
            while (i < a.Length && i < b.Length)
            {
                var x = char.IsSurrogatePair(a, i) ? char.ConvertToUtf32(a[i], a[i + 1]) : a[i];
                var y = char.IsSurrogatePair(b, i) ? char.ConvertToUtf32(b[i], b[i + 1]) : b[i];
                if (x != y) return x.CompareTo(y);
                i += x > 0xFFFF ? 2 : 1;
            }
            return a.Length.CompareTo(b.Length);
        }

        /// <summary>Compact JSON with ordinally sorted keys, so equal events read the same.</summary>
        internal static string ToJson(object value)
        {
            var json = new StringBuilder();
            Write(json, value);
            return json.ToString();
        }

        private static void Write(StringBuilder json, object value)
        {
            switch (value)
            {
                case null:
                    json.Append("null");
                    break;
                case string text:
                    json.Append('"');
                    foreach (var c in text)
                    {
                        if (c == '"' || c == '\\') json.Append('\\').Append(c);
                        else if (c < ' ') json.Append("\\u").Append(((int)c).ToString("x4"));
                        else json.Append(c);
                    }
                    json.Append('"');
                    break;
                case bool flag:
                    json.Append(flag ? "true" : "false");
                    break;
                case double number:
                    json.Append(number.ToString("R", CultureInfo.InvariantCulture));
                    break;
                case IDictionary<string, object> map:
                    json.Append('{');
                    var first = true;
                    foreach (var key in map.Keys.OrderBy(k => k, StringComparer.Ordinal))
                    {
                        if (!first) json.Append(',');
                        first = false;
                        Write(json, key);
                        json.Append(':');
                        Write(json, map[key]);
                    }
                    json.Append('}');
                    break;
                case IEnumerable<object> list:
                    json.Append('[');
                    var firstItem = true;
                    foreach (var item in list)
                    {
                        if (!firstItem) json.Append(',');
                        firstItem = false;
                        Write(json, item);
                    }
                    json.Append(']');
                    break;
                default:
                    json.Append(Convert.ToString(value, CultureInfo.InvariantCulture));
                    break;
            }
        }
    }
}
#endif
