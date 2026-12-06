using System;
using System.Collections;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AlmediaSDK.UI
{
    /// <summary>
    /// The bundled link popup. It holds one layout per orientation and shows the one that matches the
    /// screen. With one layout assigned, it shows that one in both orientations. The game icon, the
    /// game name and the in-game currency come from Almedia > Settings.
    /// </summary>
    [DisallowMultipleComponent]
    public class LinkPopupController : AlmediaLinkPopupController
    {
        [Serializable]
        private class Layout
        {
            [Tooltip("The object that holds this layout. Active only in its orientation.")]
            public RectTransform Root;
            [Tooltip("The card. Centred in the safe area and scaled down when it does not fit.")]
            public RectTransform Card;
            public Button CtaButton;
            public Button CloseButton;

            [Header("Game")]
            [Tooltip("Shown while a game icon is set.")]
            public GameObject IconPair;
            [Tooltip("Shown while no game icon is set.")]
            public GameObject IconSolo;
            public Image GameIcon;

            [Header("In-Game Currency")]
            public GameObject CurrencyRow;
            public Image CurrencyIcon;
            public TMP_Text CurrencyTitle;
            public TMP_Text CurrencySubtitle;
            public GameObject CurrencyBadge;
            public Image CurrencyBadgeIcon;
            public TMP_Text CurrencyBadgeLabel;
        }

        private const float HiddenScale = 0.92f;

        private static readonly Vector2 PortraitReference = new Vector2(780f, 1688f);
        private static readonly Vector2 LandscapeReference = new Vector2(1688f, 780f);

        [SerializeField] private CanvasScaler _canvasScaler;
        [Tooltip("On the root. Fades the scrim and the card together.")]
        [SerializeField] private CanvasGroup _canvasGroup;
        [SerializeField] private Layout _portrait = new Layout();
        [SerializeField] private Layout _landscape = new Layout();

        [Tooltip("Free space, in canvas units, kept between the card and the safe area.")]
        [Min(0f)]
        [SerializeField] private float _margin = 16f;

        [SerializeField] private UIMotion _showMotion = new UIMotion(0.22f, UITween.EaseOut());
        [SerializeField] private UIMotion _hideMotion = new UIMotion(0.15f, UITween.EaseIn());

        /// <summary>
        /// When false, the SDK does not apply the game and currency values from Almedia > Settings to
        /// this instance. True for the SDK's built-in prefabs.
        /// </summary>
        [Tooltip("Apply the game and currency values from Almedia > Settings to this instance. Untick on a Prefab Variant you have fully authored yourself.")]
        [SerializeField] internal bool ApplyHostSettings = true;

        private Layout _current;
        private Coroutine _motion;
        private bool _presenting;
        private float _progress = 1f;
        private float _fitScale = 1f;
        private int _screenWidth;
        private int _screenHeight;
        private Rect _safeArea;

        internal Button CtaButton => Current.CtaButton;
        internal Button CloseButton => Current.CloseButton;

        private Layout Current => _current ?? (_current = PickLayout());

        private void Awake()
        {
            if (!Application.isPlaying) return;

            Wire(_portrait);
            Wire(_landscape);
            if (!_presenting) gameObject.SetActive(false);
        }

        private void OnEnable()
        {
            EventSystemCheck.WarnIfMissing(this, "LinkPopup");
        }

        private void OnDestroy()
        {
            if (!Application.isPlaying) return;

            Unwire(_portrait);
            Unwire(_landscape);
        }

        private void LateUpdate()
        {
            if (Screen.width == _screenWidth && Screen.height == _screenHeight && Screen.safeArea == _safeArea) return;

            SelectLayout();
            FitCard();
        }

        [Obsolete("Use Almedia.ShowLink(). It opens the popup assigned to Link Popup in Almedia > Settings.", true)]
        public void Show()
        {
            AlmediaLog.Warning("LinkPopupController.Show is no longer supported. Use Almedia.ShowLink().");
        }

        [Obsolete("Use Almedia.ShowLink(source). It opens the popup assigned to Link Popup in Almedia > Settings.", true)]
        public void Show(AlmediaLinkSource source)
        {
            AlmediaLog.Warning("LinkPopupController.Show is no longer supported. Use Almedia.ShowLink(source).");
        }

        protected override void ShowPopup()
        {
            StopMotion();
            SelectLayout();
            if (!IsWired(_current))
                throw new InvalidOperationException(
                    $"{name} has no layout assigned. Rebuild it as a Prefab Variant of the LinkPopup prefab.");

            ApplySettings();
            if (_canvasGroup != null) _canvasGroup.interactable = true;
            SetProgress(0f);
            _presenting = true;
            gameObject.SetActive(true);
            _presenting = false;
            FitCard();
            _motion = StartCoroutine(Appear());
        }

        protected override void HidePopup()
        {
            StopMotion();
            if (!gameObject.activeInHierarchy) return;

            if (_canvasGroup != null) _canvasGroup.interactable = false;
            _motion = StartCoroutine(Disappear());
        }

        private IEnumerator Appear()
        {
            yield return UITween.Run(_showMotion, SetProgress);
            _motion = null;
        }

        private IEnumerator Disappear()
        {
            float from = _progress;
            yield return UITween.Run(_hideMotion, t => SetProgress(from * (1f - t)));
            _motion = null;
            gameObject.SetActive(false);
        }

        private void StopMotion()
        {
            if (_motion != null) StopCoroutine(_motion);
            _motion = null;
        }

        private void SetProgress(float progress)
        {
            _progress = progress;
            if (_canvasGroup != null) _canvasGroup.alpha = Mathf.Clamp01(progress);
            ApplyCardScale();
        }

        private void ApplyCardScale()
        {
            if (_current == null || _current.Card == null) return;
            float scale = _fitScale * Mathf.LerpUnclamped(HiddenScale, 1f, _progress);
            _current.Card.localScale = new Vector3(scale, scale, 1f);
        }

        private static bool IsLandscape() => Screen.width > Screen.height;

        private static bool IsWired(Layout layout) => layout.Root != null && layout.CtaButton != null;

        private Layout PickLayout()
        {
            bool landscape = IsLandscape();
            var layout = landscape ? _landscape : _portrait;
            var other = landscape ? _portrait : _landscape;
            return !IsWired(layout) && IsWired(other) ? other : layout;
        }

        private void SelectLayout()
        {
            _screenWidth = Screen.width;
            _screenHeight = Screen.height;
            _safeArea = Screen.safeArea;

            _current = PickLayout();
            if (_canvasScaler != null)
                _canvasScaler.referenceResolution = IsLandscape() ? LandscapeReference : PortraitReference;

            SetActive(_portrait.Root, _current == _portrait);
            SetActive(_landscape.Root, _current == _landscape);
        }

        private void FitCard()
        {
            var root = _current.Root;
            var card = _current.Card;
            if (root == null || card == null || _screenWidth <= 0 || _screenHeight <= 0) return;

            root.anchorMin = new Vector2(_safeArea.xMin / _screenWidth, _safeArea.yMin / _screenHeight);
            root.anchorMax = new Vector2(_safeArea.xMax / _screenWidth, _safeArea.yMax / _screenHeight);
            root.offsetMin = Vector2.zero;
            root.offsetMax = Vector2.zero;

            LayoutRebuilder.ForceRebuildLayoutImmediate(card);
            Vector2 size = card.rect.size;

            var reference = IsLandscape() ? LandscapeReference : PortraitReference;
            float canvasScale = Mathf.Min(_screenWidth / reference.x, _screenHeight / reference.y);
            float freeWidth = _safeArea.width / canvasScale - 2f * _margin;
            float freeHeight = _safeArea.height / canvasScale - 2f * _margin;

            _fitScale = 1f;
            if (size.x > 0f && size.y > 0f && freeWidth > 0f && freeHeight > 0f)
                _fitScale = Mathf.Min(1f, freeWidth / size.x, freeHeight / size.y);
            ApplyCardScale();
        }

        private void ApplySettings()
        {
            if (!ApplyHostSettings) return;

            var settings = AlmediaSettings.Load();
            Apply(_portrait, settings);
            Apply(_landscape, settings);
        }

        private void Apply(Layout layout, AlmediaSettings settings)
        {
            Sprite gameIcon = settings != null ? settings.GameIcon : null;
            SetActive(layout.IconPair, gameIcon != null);
            SetActive(layout.IconSolo, gameIcon == null);
            if (layout.GameIcon != null) layout.GameIcon.sprite = gameIcon;

            bool hasCurrency = settings != null && settings.HasCurrency;
            SetActive(layout.CurrencyRow, hasCurrency);
            SetActive(layout.CurrencyBadge, hasCurrency);
            if (!hasCurrency) return;

            bool report = layout == _current;
            string amount = settings.CurrencyAmount.ToString("N0", CultureInfo.InvariantCulture);
            string currencyName = Drawable(layout.CurrencyTitle, settings.CurrencyName, "Currency Name", report);
            string gameName = Drawable(layout.CurrencySubtitle, settings.GameName, "Game Name", report);

            if (layout.CurrencyIcon != null) layout.CurrencyIcon.sprite = settings.CurrencyIcon;
            if (layout.CurrencyBadgeIcon != null) layout.CurrencyBadgeIcon.sprite = settings.CurrencyIcon;
            if (layout.CurrencyTitle != null)
                layout.CurrencyTitle.text = currencyName.Length > 0 ? $"+{amount} {currencyName}" : $"+{amount}";
            if (layout.CurrencyBadgeLabel != null) layout.CurrencyBadgeLabel.text = $"+{amount}";
            if (layout.CurrencySubtitle != null)
            {
                layout.CurrencySubtitle.gameObject.SetActive(gameName.Length > 0);
                layout.CurrencySubtitle.text = $"Instantly in {gameName}";
            }
        }

        /// <summary>
        /// The text, or an empty string when the label's font and its fallback fonts lack one of its
        /// characters.
        /// </summary>
        private static string Drawable(TMP_Text label, string text, string setting, bool report)
        {
            if (string.IsNullOrEmpty(text)) return string.Empty;
            if (GlyphCoverage.Covers(label, text)) return text;

            if (report)
                AlmediaLog.Warning(
                    $"The link popup leaves out {setting} \"{text}\": its font has no glyph for some of the characters. " +
                    "Add a TextMesh Pro fallback font that has them.");
            return string.Empty;
        }

        private void Wire(Layout layout)
        {
            if (layout.CtaButton != null) layout.CtaButton.onClick.AddListener(StartLinking);
            if (layout.CloseButton != null) layout.CloseButton.onClick.AddListener(Dismiss);
        }

        private void Unwire(Layout layout)
        {
            if (layout.CtaButton != null) layout.CtaButton.onClick.RemoveListener(StartLinking);
            if (layout.CloseButton != null) layout.CloseButton.onClick.RemoveListener(Dismiss);
        }

        private static void SetActive(Component target, bool active)
        {
            if (target != null) SetActive(target.gameObject, active);
        }

        private static void SetActive(GameObject target, bool active)
        {
            if (target != null && target.activeSelf != active) target.SetActive(active);
        }
    }
}
