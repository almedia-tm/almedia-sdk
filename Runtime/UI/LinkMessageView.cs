using System.Collections.Generic;
using System.Globalization;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AlmediaSDK.UI
{
    /// <summary>
    /// The content of a Link button message: an icon, a headline and a one-line body with reward pills. The
    /// bubble and the banner share it.
    /// </summary>
    [DisallowMultipleComponent]
    public class LinkMessageView : MonoBehaviour
    {
        internal const string RewardPlaceholder = "{reward}";
        internal const string InGameRewardPlaceholder = "{inGameReward}";

        [System.Serializable]
        private class IconSprite
        {
            [Tooltip("The icon name the backend sends: link or coin.")]
            public string Icon;
            public Sprite Sprite;
        }

        [Header("Icon")]
        [SerializeField] private Image _icon;
        [SerializeField] private IconSprite[] _iconSprites;
        [Tooltip("Shown when the message names no icon, or one that is not in the list.")]
        [SerializeField] private Sprite _defaultIcon;

        [Header("Text")]
        [SerializeField] private TMP_Text _headline;
        [Tooltip("The body line. The view clones the text template into it per message, and the reward pills unless a reward group holds them.")]
        [SerializeField] private RectTransform _body;
        [SerializeField] private TMP_Text _textTemplate;
        [SerializeField] private RewardPillView _rewardPillTemplate;
        [SerializeField] private RewardPillView _inGameRewardPillTemplate;

        [Header("Reward group")]
        [Tooltip("Optional. One pill, a child of the body, that holds both reward pills, as [+$0.20 | 1,000]. With it assigned, the two reward pills above are the ones inside it, filled in place.")]
        [SerializeField] private RectTransform _rewardGroup;
        [Tooltip("Inside the reward group, between the two pills. Shown only while both show.")]
        [SerializeField] private GameObject _rewardDivider;

        private readonly List<GameObject> _segments = new List<GameObject>();

        internal RectTransform Icon => _icon != null ? _icon.rectTransform : null;

        /// <summary>
        /// Holds every shown reward pill, and the reward group, at its current width; a narrower body then
        /// shrinks only the text runs. Call it after a layout pass that gave them their preferred width.
        /// </summary>
        internal void HoldRewardWidths(bool hold)
        {
            if (_rewardGroup != null && _rewardGroup.gameObject.activeSelf) HoldWidth(_rewardGroup, hold);
            foreach (var segment in _segments)
                if (segment != null && segment.GetComponent<RewardPillView>() != null) HoldWidth((RectTransform)segment.transform, hold);
        }

        private static void HoldWidth(RectTransform element, bool hold)
        {
            var layout = element.GetComponent<LayoutElement>();
            if (layout == null)
            {
                if (!hold) return;
                layout = element.gameObject.AddComponent<LayoutElement>();
            }
            layout.minWidth = hold ? element.rect.width : -1f;
        }

        /// <summary>
        /// Whether the labels of this view can draw every text <see cref="Populate"/> would give them for
        /// <paramref name="message"/>.
        /// </summary>
        internal bool CanShow(AlmediaButtonNotification message)
        {
            if (message == null) return true;
            if (!GlyphCoverage.Covers(_headline, message.Headline)) return false;

            foreach (var (placeholder, text) in Split(message.BodyTemplate))
            {
                if (placeholder == null)
                {
                    if (!GlyphCoverage.Covers(_textTemplate, text)) return false;
                }
                else if (placeholder == RewardPlaceholder)
                {
                    if (message.Reward != null && _rewardPillTemplate != null && !_rewardPillTemplate.CanShow(FormatReward(message.Reward))) return false;
                }
                else if (message.InGameReward != null && _inGameRewardPillTemplate != null
                         && !_inGameRewardPillTemplate.CanShow(FormatInGameReward(message.InGameReward)))
                {
                    return false;
                }
            }
            return true;
        }

        public void Populate(AlmediaButtonNotification message)
        {
            if (message == null) return;

            if (_icon != null)
            {
                var sprite = FindIcon(message.Icon) ?? _defaultIcon;
                _icon.sprite = sprite;
                _icon.enabled = sprite != null;
            }
            if (_headline != null) _headline.text = message.Headline;
            BuildBody(message);
        }

        private Sprite FindIcon(string name)
        {
            if (string.IsNullOrEmpty(name) || _iconSprites == null) return null;
            foreach (var entry in _iconSprites)
                if (entry != null && entry.Icon == name && entry.Sprite != null) return entry.Sprite;
            return null;
        }

        private void BuildBody(AlmediaButtonNotification message)
        {
            foreach (var segment in _segments)
            {
                if (segment == null) continue;
                segment.SetActive(false);
                Destroy(segment);
            }
            _segments.Clear();
            HideTemplates();
            if (_body == null) return;

            var parts = Split(message.BodyTemplate);
            bool grouped = false;
            for (int i = 0; i < parts.Count; i++)
            {
                var placeholder = parts[i].placeholder;
                if (placeholder == null)
                {
                    AddText(parts[i].text);
                    continue;
                }

                if (_rewardGroup != null && !grouped)
                {
                    bool cash = false, coins = false;
                    for (; i < parts.Count && parts[i].placeholder != null; i++)
                    {
                        cash |= parts[i].placeholder == RewardPlaceholder;
                        coins |= parts[i].placeholder == InGameRewardPlaceholder;
                    }
                    i--;
                    grouped = ShowGroup(message, cash, coins);
                    continue;
                }

                if (placeholder == RewardPlaceholder && message.Reward != null)
                    AddPill(_rewardPillTemplate, FormatReward(message.Reward));
                else if (placeholder == InGameRewardPlaceholder && message.InGameReward != null)
                    AddPill(_inGameRewardPillTemplate, FormatInGameReward(message.InGameReward));
            }
        }

        private void HideTemplates()
        {
            if (_textTemplate != null) _textTemplate.gameObject.SetActive(false);
            if (_rewardGroup != null)
            {
                _rewardGroup.gameObject.SetActive(false);
                return;
            }
            if (_rewardPillTemplate != null) _rewardPillTemplate.gameObject.SetActive(false);
            if (_inGameRewardPillTemplate != null) _inGameRewardPillTemplate.gameObject.SetActive(false);
        }

        private bool ShowGroup(AlmediaButtonNotification message, bool cash, bool coins)
        {
            bool showCash = cash && message.Reward != null && _rewardPillTemplate != null;
            bool showCoins = coins && message.InGameReward != null && _inGameRewardPillTemplate != null;
            if (!showCash && !showCoins) return false;

            if (showCash) _rewardPillTemplate.Show(FormatReward(message.Reward));
            else if (_rewardPillTemplate != null) _rewardPillTemplate.gameObject.SetActive(false);
            if (showCoins) _inGameRewardPillTemplate.Show(FormatInGameReward(message.InGameReward));
            else if (_inGameRewardPillTemplate != null) _inGameRewardPillTemplate.gameObject.SetActive(false);
            if (_rewardDivider != null) _rewardDivider.SetActive(showCash && showCoins);

            _rewardGroup.gameObject.SetActive(true);
            _rewardGroup.SetAsLastSibling();
            return true;
        }

        private void AddText(string text)
        {
            if (_textTemplate == null) return;
            var clone = Instantiate(_textTemplate, _body);
            clone.text = text;
            clone.gameObject.SetActive(true);
            _segments.Add(clone.gameObject);
        }

        private void AddPill(RewardPillView template, string value)
        {
            if (template == null) return;
            var clone = Instantiate(template, _body);
            clone.Show(value);
            _segments.Add(clone.gameObject);
        }

        /// <summary>
        /// Splits a body template into trimmed text runs (placeholder null) and the two known placeholders.
        /// An unknown <c>{name}</c> renders as nothing. A brace that opens no placeholder stays text.
        /// </summary>
        internal static List<(string placeholder, string text)> Split(string template)
        {
            var parts = new List<(string placeholder, string text)>();
            if (string.IsNullOrEmpty(template)) return parts;

            var run = new StringBuilder();
            int index = 0;
            while (index < template.Length)
            {
                int open = template.IndexOf('{', index);
                int close = open < 0 ? -1 : template.IndexOf('}', open + 1);
                if (close < 0)
                {
                    run.Append(template, index, template.Length - index);
                    break;
                }

                var token = template.Substring(open, close - open + 1);
                if (IsPlaceholder(token))
                {
                    run.Append(template, index, open - index);
                    Flush(parts, run);
                    if (token == RewardPlaceholder || token == InGameRewardPlaceholder) parts.Add((token, null));
                }
                else
                {
                    run.Append(template, index, close + 1 - index);
                }
                index = close + 1;
            }
            Flush(parts, run);
            return parts;
        }

        private static bool IsPlaceholder(string token)
        {
            if (token.Length < 3) return false;
            for (int i = 1; i < token.Length - 1; i++)
                if (!char.IsLetterOrDigit(token[i]) && token[i] != '_') return false;
            return true;
        }

        private static void Flush(List<(string placeholder, string text)> parts, StringBuilder run)
        {
            var text = run.ToString().Trim();
            run.Clear();
            if (text.Length > 0) parts.Add((null, text));
        }

        internal static string FormatReward(AlmediaRewardPoints reward)
        {
            var money = reward.InPlayerCurrency ?? reward.InUsd;
            if (money == null) return "+" + reward.Coins.ToString(CultureInfo.InvariantCulture);

            var amount = money.Amount.ToString(CultureInfo.InvariantCulture);
            switch (money.Currency)
            {
                case "USD": return "+$" + amount;
                case "EUR": return "+€" + amount;
                case "GBP": return "+£" + amount;
                default: return $"+{amount} {money.Currency}";
            }
        }

        internal static string FormatInGameReward(AlmediaInGameReward reward)
            => $"{reward.Amount.ToString("0.##", CultureInfo.InvariantCulture)} {reward.Code}".TrimEnd();
    }
}
