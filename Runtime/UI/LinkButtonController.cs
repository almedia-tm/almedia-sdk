using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace AlmediaSDK.UI
{
    /// <summary>
    /// The component on the bundled Link button prefabs. The SDK decides what the button shows; the prefab
    /// decides how. Every slot is optional: an unassigned slot leaves that part out. A prefab with the two
    /// legacy visual states and no Button slot keeps switching those states and shows no augmentations.
    /// </summary>
    [DisallowMultipleComponent]
    public class LinkButtonController : AlmediaLinkButtonController
    {
        /// <summary>
        /// One of the legacy visual states. Every member tolerates unassigned references so a partially-wired
        /// button degrades instead of throwing.
        /// </summary>
        [System.Serializable]
        private class VisualState
        {
            [Tooltip("The subtree shown while this state is active.")]
            public GameObject Content;

            [Tooltip("The button inside this state's subtree.")]
            public Button Button;

            public bool Exists => Content != null;

            public void SetActive(bool visible)
            {
                if (Content != null) Content.SetActive(visible);
            }

            public void Subscribe(UnityAction onClick)
            {
                if (Button != null) Button.onClick.AddListener(onClick);
            }

            public void Unsubscribe(UnityAction onClick)
            {
                if (Button != null) Button.onClick.RemoveListener(onClick);
            }
        }

        [System.Serializable]
        private class IndicatorSprite
        {
            [Tooltip("The indicator name the backend sends: lock, check or pending.")]
            public string Indicator;
            public Sprite Sprite;
        }

        private enum BubbleSide
        {
            Auto,
            Left,
            Right
        }

        private const float UnlockPopScale = 1.2f;
        private const float SquashAmount = 0.12f;
        private const float GlowRestAlpha = 0.4f;

        [Header("Button")]
        [Tooltip("The tappable icon.")]
        [SerializeField] private Button _button;
        [Tooltip("The icon. Scaled on press, floated while idle, pulsed while a reward is ready, squashed when coins land.")]
        [SerializeField] private RectTransform _icon;

        [Header("Status slot")]
        [SerializeField] private Image _indicator;
        [SerializeField] private IndicatorSprite[] _indicatorSprites;

        [Header("Badge")]
        [SerializeField] private GameObject _badge;
        [SerializeField] private TMP_Text _badgeLabel;

        [Header("Effects")]
        [Tooltip("Shown while the indicator is check; its alpha breathes with the icon pulse.")]
        [SerializeField] private Image _glow;
        [SerializeField] private TMP_Text _floatLabel;
        [Tooltip("Holds the coin images of the coins effect as children, placed where they land.")]
        [SerializeField] private RectTransform _coins;
        [Tooltip("Shown behind the icon while the indicator is check.")]
        [SerializeField] private LinkRaysView _rays;
        [Tooltip("Shown around the icon while the indicator is check.")]
        [SerializeField] private LinkSparklesView _sparkles;
        [Tooltip("A band inside a Mask shaped like the icon. It sweeps across the icon once per shine period.")]
        [SerializeField] private RectTransform _shine;

        [Header("Bubble")]
        [SerializeField] private GameObject _bubble;
        [SerializeField] private CanvasGroup _bubbleGroup;
        [SerializeField] private Button _bubbleButton;
        [Tooltip("The pill behind the bubble. Its tail points at the button.")]
        [SerializeField] private PillImage _bubbleBackground;
        [SerializeField] private LinkMessageView _bubbleMessage;
        [Tooltip("Auto puts the bubble on the side of the button with more room.")]
        [SerializeField] private BubbleSide _bubbleSide = BubbleSide.Auto;
        [Tooltip("The bubble fits its content up to this width, in canvas units (716 is 358 pt at the package's 2x scale). 0: no cap.")]
        [SerializeField] private float _bubbleMaxWidth = 716f;
        [Tooltip("A LayoutElement inside the bubble, usually on the message column. Its preferred width shrinks when the content is wider than the cap.")]
        [SerializeField] private LayoutElement _bubbleWidthLimit;

        [Header("Link popup")]
        [Tooltip("The popup a tap opens while the player can link. Assign a Prefab Variant, or a prefab with your own AlmediaLinkPopupController, to customize it; leave empty to use the one in Almedia > Settings.")]
        [SerializeField] private AlmediaLinkPopupController _linkPopup;

        [Header("Legacy visuals")]
        [Tooltip("Prefabs A to D: the subtree shown while the player can link. Leave both legacy states empty on a button with a Button slot.")]
        [SerializeField] private VisualState _eligible = new VisualState();

        [Tooltip("Prefabs A to D: the subtree shown once the player has linked.")]
        [SerializeField] private VisualState _linked = new VisualState();

        [Header("Motion")]
        [Tooltip("Off: no motion, no loops, no coins; every value changes in place.")]
        [SerializeField] private bool _motionEnabled = true;
        [SerializeField] private UIMotion _press = new UIMotion(0.08f, UITween.EaseOut());
        [Range(0.5f, 1f)]
        [SerializeField] private float _pressScale = 0.92f;
        [Tooltip("Seconds the icon takes to rise, and again to settle, while idle.")]
        [SerializeField] private float _idleFloatSeconds = 3.4f;
        [Tooltip("How far the icon rises while idle.")]
        [SerializeField] private float _idleFloatDistance = 2.2f;
        [Tooltip("Seconds from one shine sweep to the next.")]
        [SerializeField] private float _shinePeriod = 5.6f;
        [SerializeField] private UIMotion _shineSweep = new UIMotion(0.6f, UITween.EaseInOut());
        [Tooltip("The bubble grows from the edge next to the button.")]
        [SerializeField] private UIMotion _bubbleIn = new UIMotion(0.38f, UITween.CubicBezier(0.3f, 1.45f, 0.5f, 1f));
        [SerializeField] private UIMotion _bubbleOut = new UIMotion(0.18f, UITween.Linear());
        [SerializeField] private UIMotion _indicatorIn = new UIMotion(0.35f, UITween.CubicBezier(0.3f, 1.9f, 0.5f, 1f));
        [Tooltip("Seconds from one wiggle of the lock to the next.")]
        [SerializeField] private float _lockPeriod = 3.2f;
        [Tooltip("Degrees the lock turns each way.")]
        [SerializeField] private float _lockAmplitude = 12f;
        [Tooltip("The lock pops when the player links.")]
        [SerializeField] private UIMotion _unlockPop = new UIMotion(0.18f, UITween.EaseOut());
        [Tooltip("Then it drops and fades.")]
        [SerializeField] private UIMotion _unlockDrop = new UIMotion(0.52f, UITween.EaseIn());
        [SerializeField] private float _unlockDropDistance = 40f;
        [SerializeField] private UIMotion _badgePop = new UIMotion(0.25f, UITween.Overshoot());
        [Tooltip("Seconds per pulse of the icon and breath of the glow while a reward is ready.")]
        [SerializeField] private float _readyPulsePeriod = 1.2f;
        [SerializeField] private float _readyPulseScale = 1.07f;
        [Tooltip("Seconds per pulse of the pending indicator.")]
        [SerializeField] private float _pendingPeriod = 1.1f;
        [SerializeField] private float _pendingPulseScale = 1.12f;
        [SerializeField] private UIMotion _coinFlight = new UIMotion(0.64f, UITween.CubicBezier(0.35f, 0f, 0.75f, 1f));
        [Tooltip("Seconds between two coins taking off.")]
        [SerializeField] private float _coinStagger = 0.095f;
        [Tooltip("The icon squashes when the first coin lands.")]
        [SerializeField] private UIMotion _squash = new UIMotion(0.28f, UITween.EaseOut());
        [Tooltip("Seconds the amount takes to rise and fade.")]
        [SerializeField] private float _floatSeconds = 1.1f;
        [Tooltip("How far the amount rises above the icon.")]
        [SerializeField] private float _floatDistance = 60f;

        private string _indicatorShown;
        private string _badgeShown;
        private bool _missingLinkedVisualWarned;
        private bool _missingButtonErrorLogged;
        private bool _celebrating;
        private float _bubbleGap;
        private Vector2[] _coinRestPositions;
        private Vector2 _iconRest;
        private Vector2 _indicatorRest;
        private Color _indicatorColor = Color.white;
        private Color _glowColor = Color.white;
        private float _floatRestY;
        private Color _floatColor = Color.white;
        private float _iconPress = 1f;
        private float _iconPulse = 1f;
        private Vector2 _iconSquash = Vector2.one;
        private Coroutine _pressMotion;
        private Coroutine _indicatorMotion;
        private Coroutine _indicatorLoop;
        private Coroutine _badgeMotion;
        private Coroutine _bubbleMotion;
        private Coroutine _coinsMotion;
        private Coroutine _squashMotion;
        private Coroutine _idleLoop;
        private Coroutine _readyLoop;

        /// <summary>Whether the button animates. Off: no motion, no loops, no coins; every value changes in place.</summary>
        public bool MotionEnabled
        {
            get => _motionEnabled;
            set
            {
                _motionEnabled = value;
                if (_celebrating) ApplyCelebration(true);
            }
        }

        internal override AlmediaLinkPopupController ButtonLinkPopup => _linkPopup;

        internal override bool HasMessageSurface => _bubble != null && _bubbleMessage != null;

        internal override bool CanShowMessage(AlmediaButtonNotification message)
        {
            if (_bubbleMessage != null && !_bubbleMessage.CanShow(message)) return false;
            return message.Reward == null || GlyphCoverage.Covers(_floatLabel, LinkMessageView.FormatReward(message.Reward));
        }

        private bool Legacy => _button == null;

        private bool MotionOn => _motionEnabled && isActiveAndEnabled;

        protected override void Awake()
        {
            if (_button != null) _button.onClick.AddListener(OnButtonTap);
            if (_bubbleButton != null) _bubbleButton.onClick.AddListener(OnBubbleTap);
            _eligible.Subscribe(OnButtonTap);
            _linked.Subscribe(OnButtonTap);
            if (_button == null && _eligible.Button == null && _linked.Button == null && !_missingButtonErrorLogged)
            {
                _missingButtonErrorLogged = true;
                AlmediaLog.Error("LinkButton: no button assigned on the prefab. Button will be inert.");
            }
            if (_bubble != null) _bubbleGap = Mathf.Abs(((RectTransform)_bubble.transform).anchoredPosition.x);
            if (_coins != null)
            {
                _coinRestPositions = new Vector2[_coins.childCount];
                for (int i = 0; i < _coinRestPositions.Length; i++)
                    _coinRestPositions[i] = ((RectTransform)_coins.GetChild(i)).anchoredPosition;
            }
            if (_icon != null) _iconRest = _icon.anchoredPosition;
            if (_indicator != null)
            {
                _indicatorRest = _indicator.rectTransform.anchoredPosition;
                _indicatorColor = _indicator.color;
            }
            if (_glow != null) _glowColor = _glow.color;
            if (_floatLabel != null)
            {
                _floatRestY = _floatLabel.rectTransform.anchoredPosition.y;
                _floatColor = _floatLabel.color;
            }
            if (_shine != null) _shine.gameObject.SetActive(false);

            base.Awake();
        }

        protected override void OnEnable()
        {
            EventSystemCheck.WarnIfMissing(this, "LinkButton");
            base.OnEnable();
            ResumeLoops();
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            StopAllMotion();
        }

        protected override void OnDestroy()
        {
            base.OnDestroy();
            if (_button != null) _button.onClick.RemoveListener(OnButtonTap);
            if (_bubbleButton != null) _bubbleButton.onClick.RemoveListener(OnBubbleTap);
            _eligible.Unsubscribe(OnButtonTap);
            _linked.Unsubscribe(OnButtonTap);
        }

        #region State

        protected override void ApplyState(AlmediaButtonState state)
        {
            if (state == null)
            {
                HideAll();
                return;
            }

            if (Legacy)
            {
                ApplyLegacyVisual();
                return;
            }

            _button.gameObject.SetActive(true);
            _eligible.SetActive(false);
            _linked.SetActive(false);
            var badge = GlyphCoverage.Covers(_badgeLabel, state.Badge) ? state.Badge : null;
            ApplyIndicator(badge == null ? state.Indicator : null);
            ApplyBadge(badge);
            ApplyCelebration(state.Indicator == AlmediaButtonIndicator.Check);
            StartIdle();
        }

        internal override void ShownStateKept()
        {
            if (Legacy) ApplyLegacyVisual();
        }

        private void HideAll()
        {
            StopAllMotion();
            if (_button != null) _button.gameObject.SetActive(false);
            _eligible.SetActive(false);
            _linked.SetActive(false);
            if (_indicator != null) _indicator.gameObject.SetActive(false);
            if (_badge != null) _badge.SetActive(false);
            HideEffects();
            ApplyCelebration(false);
            _indicatorShown = null;
            _badgeShown = null;
        }

        /// <remarks>
        /// Both subtrees are optional. A button assembled by hand may only have the eligible one, and must
        /// still work: it keeps that subtree showing to a linked player rather than swapping to nothing and
        /// leaving an empty, invisible-but-clickable rect.
        /// </remarks>
        private void ApplyLegacyVisual()
        {
            bool linked = !Almedia.Status.CanShowLink;

            _eligible.SetActive(!linked || !_linked.Exists);
            _linked.SetActive(linked);

            if (linked && !_linked.Exists && !_missingLinkedVisualWarned)
            {
                _missingLinkedVisualWarned = true;
                AlmediaLog.Warning(
                    "LinkButton: no linked-state subtree assigned; showing the eligible visual to a linked " +
                    "player. Re-create your Prefab Variant from the updated LinkButton prefab.");
            }
        }

        private void ApplyIndicator(string name)
        {
            if (_indicator == null) return;
            var sprite = FindIndicator(name);
            bool showing = _indicator.gameObject.activeSelf;
            if (string.Equals(name, _indicatorShown, StringComparison.Ordinal) && showing == (sprite != null)) return;

            bool wasLock = showing && _indicatorShown == AlmediaButtonIndicator.Lock;
            _indicatorShown = name;
            StopMotion(ref _indicatorMotion);
            StopMotion(ref _indicatorLoop);
            ResetIndicatorPose();

            if (MotionOn && wasLock)
                _indicatorMotion = StartCoroutine(UnlockThenSwap(sprite, name));
            else
                SwapIndicator(sprite, name, MotionOn);
        }

        private IEnumerator UnlockThenSwap(Sprite sprite, string name)
        {
            var rect = _indicator.rectTransform;
            yield return UITween.Run(_unlockPop, t => rect.localScale = Vector3.one * Mathf.LerpUnclamped(1f, UnlockPopScale, t));
            yield return UITween.Run(_unlockDrop, t =>
            {
                rect.anchoredPosition = _indicatorRest + Vector2.down * (_unlockDropDistance * t);
                rect.localRotation = Quaternion.Euler(0f, 0f, -_lockAmplitude * 2f * t);
                var color = _indicatorColor;
                color.a *= 1f - Mathf.Clamp01(t);
                _indicator.color = color;
            });
            ResetIndicatorPose();
            _indicatorMotion = null;
            SwapIndicator(sprite, name, true);
        }

        private void SwapIndicator(Sprite sprite, string name, bool animate)
        {
            var rect = _indicator.rectTransform;
            if (sprite == null)
            {
                _indicator.gameObject.SetActive(false);
                rect.localScale = Vector3.one;
                return;
            }

            _indicator.sprite = sprite;
            _indicator.gameObject.SetActive(true);
            if (animate)
            {
                rect.localScale = Vector3.zero;
                _indicatorMotion = StartCoroutine(IndicatorIn(rect, name));
            }
            else
            {
                rect.localScale = Vector3.one;
                StartIndicatorLoop(name);
            }
        }

        private IEnumerator IndicatorIn(RectTransform rect, string name)
        {
            yield return UITween.Run(_indicatorIn, t => rect.localScale = Vector3.one * t);
            _indicatorMotion = null;
            StartIndicatorLoop(name);
        }

        private void StartIndicatorLoop(string name)
        {
            if (_indicatorLoop != null || !isActiveAndEnabled) return;
            if (name == AlmediaButtonIndicator.Lock) _indicatorLoop = StartCoroutine(LockWiggle(_indicator.rectTransform));
            else if (name == AlmediaButtonIndicator.Pending) _indicatorLoop = StartCoroutine(PendingPulse(_indicator.rectTransform));
        }

        private void ResetIndicatorPose()
        {
            var rect = _indicator.rectTransform;
            rect.localRotation = Quaternion.identity;
            rect.localScale = Vector3.one;
            rect.anchoredPosition = _indicatorRest;
            _indicator.color = _indicatorColor;
        }

        private Sprite FindIndicator(string name)
        {
            if (string.IsNullOrEmpty(name) || _indicatorSprites == null) return null;
            foreach (var entry in _indicatorSprites)
                if (entry != null && entry.Indicator == name && entry.Sprite != null) return entry.Sprite;
            return null;
        }

        private void ApplyBadge(string text)
        {
            if (_badge == null) return;
            if (text == null)
            {
                StopMotion(ref _badgeMotion);
                _badge.SetActive(false);
                _badgeShown = null;
                return;
            }

            if (_badgeLabel != null)
            {
                _badgeLabel.text = text;
                _badgeLabel.gameObject.SetActive(true);
            }

            bool changed = !_badge.activeSelf || !string.Equals(text, _badgeShown, StringComparison.Ordinal);
            _badgeShown = text;
            _badge.SetActive(true);
            if (!changed) return;

            StopMotion(ref _badgeMotion);
            var rect = (RectTransform)_badge.transform;
            if (MotionOn)
            {
                rect.localScale = Vector3.zero;
                _badgeMotion = StartCoroutine(UITween.Run(_badgePop, t => rect.localScale = Vector3.one * t));
            }
            else
            {
                rect.localScale = Vector3.one;
            }
        }

        private void ApplyCelebration(bool on)
        {
            _celebrating = on;
            if (_rays != null)
            {
                _rays.Rotating = on && MotionOn;
                _rays.gameObject.SetActive(on);
            }
            if (_sparkles != null)
            {
                if (on) _sparkles.Play(MotionOn);
                else _sparkles.Stop();
            }
            if (_glow != null) _glow.gameObject.SetActive(on);

            if (on && isActiveAndEnabled)
            {
                if (_readyLoop == null) _readyLoop = StartCoroutine(ReadyPulse());
            }
            else if (!on)
            {
                StopMotion(ref _readyLoop);
                RestReady();
            }
        }

        #endregion

        #region Messages

        protected override void ShowMessage(AlmediaButtonNotification message)
        {
            if (_bubble == null || _bubbleMessage == null) return;

            _bubbleMessage.Populate(message);
            PlaceBubble();
            _bubble.SetActive(true);
            var rect = (RectTransform)_bubble.transform;
            FitBubble(rect);

            StopMotion(ref _bubbleMotion);
            if (MotionOn)
            {
                rect.localScale = Vector3.zero;
                if (_bubbleGroup != null) _bubbleGroup.alpha = 0f;
                _bubbleMotion = StartCoroutine(UITween.Run(_bubbleIn, t =>
                {
                    rect.localScale = Vector3.one * Mathf.Max(0f, t);
                    if (_bubbleGroup != null) _bubbleGroup.alpha = Mathf.Clamp01(t);
                }));
            }
            else
            {
                rect.localScale = Vector3.one;
                if (_bubbleGroup != null) _bubbleGroup.alpha = 1f;
            }

            if (message.Effect == AlmediaButtonEffect.Coins && MotionOn)
            {
                StopMotion(ref _coinsMotion);
                _coinsMotion = StartCoroutine(CoinsEffect(message));
            }
        }

        protected override void HideMessage()
        {
            if (_bubble == null || !_bubble.activeSelf) return;
            StopMotion(ref _bubbleMotion);
            if (!MotionOn)
            {
                _bubble.SetActive(false);
                _bubble.transform.localScale = Vector3.one;
                return;
            }

            float fromAlpha = _bubbleGroup != null ? _bubbleGroup.alpha : 1f;
            _bubbleMotion = StartCoroutine(HideBubble(fromAlpha));
        }

        private IEnumerator HideBubble(float fromAlpha)
        {
            yield return UITween.Run(_bubbleOut, t =>
            {
                if (_bubbleGroup != null) _bubbleGroup.alpha = Mathf.Lerp(fromAlpha, 0f, Mathf.Clamp01(t));
            });
            _bubbleMotion = null;
            _bubble.SetActive(false);
            _bubble.transform.localScale = Vector3.one;
            if (_bubbleGroup != null) _bubbleGroup.alpha = 1f;
        }

        private void FitBubble(RectTransform rect)
        {
            if (_bubbleWidthLimit != null) _bubbleWidthLimit.preferredWidth = -1f;
            _bubbleMessage.HoldRewardWidths(false);
            LayoutRebuilder.ForceRebuildLayoutImmediate(rect);
            if (_bubbleWidthLimit == null || _bubbleMaxWidth <= 0f) return;

            float excess = rect.rect.width - _bubbleMaxWidth;
            if (excess <= 0f) return;
            _bubbleMessage.HoldRewardWidths(true);
            var limited = (RectTransform)_bubbleWidthLimit.transform;
            _bubbleWidthLimit.preferredWidth = Mathf.Max(0f, limited.rect.width - excess);
            LayoutRebuilder.ForceRebuildLayoutImmediate(rect);
        }

        // The prefab is authored for the left side; the right side mirrors the anchors and the tail.
        private void PlaceBubble()
        {
            var rect = (RectTransform)_bubble.transform;
            bool left = ResolveLeft();

            rect.anchorMin = rect.anchorMax = new Vector2(left ? 0f : 1f, 0.5f);
            rect.pivot = new Vector2(left ? 1f : 0f, 0.5f);
            rect.anchoredPosition = new Vector2(left ? -_bubbleGap : _bubbleGap, rect.anchoredPosition.y);

            if (_bubbleBackground != null) _bubbleBackground.TailOnLeft = !left;
        }

        private bool ResolveLeft()
        {
            if (_bubbleSide == BubbleSide.Left) return true;
            if (_bubbleSide == BubbleSide.Right) return false;

            var canvas = GetComponentInParent<Canvas>();
            var camera = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
            var screenPoint = RectTransformUtility.WorldToScreenPoint(camera, transform.position);
            return screenPoint.x >= Screen.width * 0.5f;
        }

        #endregion

        #region Taps

        private void OnButtonTap()
        {
            if (_icon != null && MotionOn)
            {
                StopMotion(ref _pressMotion);
                _pressMotion = StartCoroutine(Press());
            }
            PerformButtonAction();
        }

        private void OnBubbleTap() => PerformMessageAction();

        private IEnumerator Press()
        {
            var half = new UIMotion(_press.Duration * 0.5f, _press.Curve);
            yield return UITween.Run(half, t => SetIconPress(Mathf.Lerp(1f, _pressScale, t)));
            yield return UITween.Run(half, t => SetIconPress(Mathf.Lerp(_pressScale, 1f, t)));
            SetIconPress(1f);
            _pressMotion = null;
        }

        #endregion

        #region Loops and effects

        private void ResumeLoops()
        {
            if (Legacy || !_button.gameObject.activeSelf) return;
            StartIdle();
            if (_celebrating && _readyLoop == null) _readyLoop = StartCoroutine(ReadyPulse());
            if (_indicator != null && _indicator.gameObject.activeSelf && _indicatorMotion == null) StartIndicatorLoop(_indicatorShown);
        }

        private void StartIdle()
        {
            if (_idleLoop != null || !isActiveAndEnabled || (_icon == null && _shine == null)) return;
            _idleLoop = StartCoroutine(IdleLoop());
        }

        private IEnumerator IdleLoop()
        {
            float start = Time.realtimeSinceStartup;
            while (true)
            {
                if (!_motionEnabled)
                {
                    RestIdle();
                    yield return new WaitForSecondsRealtime(0.5f);
                    continue;
                }

                float elapsed = Time.realtimeSinceStartup - start;
                if (_icon != null)
                {
                    float leg = Mathf.PingPong(elapsed / Mathf.Max(0.1f, _idleFloatSeconds), 1f);
                    _icon.anchoredPosition = _iconRest + Vector2.up * (_idleFloatDistance * Mathf.SmoothStep(0f, 1f, leg));
                }
                if (_shine != null) ApplyShine(elapsed % Mathf.Max(0.1f, _shinePeriod));
                yield return null;
            }
        }

        private void ApplyShine(float sinceSweepStart)
        {
            float duration = _shineSweep.Duration;
            bool sweeping = duration > 0f && sinceSweepStart < duration;
            if (_shine.gameObject.activeSelf != sweeping) _shine.gameObject.SetActive(sweeping);
            if (!sweeping) return;

            float angle = _shine.localEulerAngles.z * Mathf.Deg2Rad;
            var size = _shine.rect.size;
            float reach = 0.5f * (Mathf.Abs(Mathf.Cos(angle)) * size.x + Mathf.Abs(Mathf.Sin(angle)) * size.y);
            var area = _shine.parent as RectTransform;
            float travel = (area != null ? area.rect.width * 0.5f : 0f) + reach;
            float x = Mathf.LerpUnclamped(-travel, travel, _shineSweep.Evaluate(sinceSweepStart / duration));
            _shine.anchoredPosition = new Vector2(x, _shine.anchoredPosition.y);
        }

        private void RestIdle()
        {
            if (_icon != null) _icon.anchoredPosition = _iconRest;
            if (_shine != null) _shine.gameObject.SetActive(false);
        }

        private IEnumerator ReadyPulse()
        {
            float start = Time.realtimeSinceStartup;
            while (true)
            {
                if (!_motionEnabled)
                {
                    RestReady();
                    yield return new WaitForSecondsRealtime(0.5f);
                    continue;
                }

                float cycle = (Time.realtimeSinceStartup - start) / Mathf.Max(0.1f, _readyPulsePeriod);
                float wave = 0.5f - 0.5f * Mathf.Cos(cycle * 2f * Mathf.PI);
                _iconPulse = Mathf.LerpUnclamped(1f, _readyPulseScale, wave);
                ApplyIconScale();
                if (_glow != null)
                {
                    var color = _glowColor;
                    color.a *= Mathf.Lerp(GlowRestAlpha, 1f, wave);
                    _glow.color = color;
                }
                yield return null;
            }
        }

        private void RestReady()
        {
            _iconPulse = 1f;
            ApplyIconScale();
            if (_glow != null) _glow.color = _glowColor;
        }

        private void SetIconPress(float scale)
        {
            _iconPress = scale;
            ApplyIconScale();
        }

        private void ApplyIconScale()
        {
            if (_icon == null) return;
            float uniform = _iconPress * _iconPulse;
            _icon.localScale = new Vector3(uniform * _iconSquash.x, uniform * _iconSquash.y, 1f);
        }

        private IEnumerator LockWiggle(RectTransform target)
        {
            const float wiggleSeconds = 0.5f;
            while (true)
            {
                yield return new WaitForSecondsRealtime(Mathf.Max(0.1f, _lockPeriod - wiggleSeconds));
                if (!_motionEnabled) continue;

                float start = Time.realtimeSinceStartup;
                float elapsed = 0f;
                while (elapsed < wiggleSeconds)
                {
                    float t = elapsed / wiggleSeconds;
                    target.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t * Mathf.PI * 3f) * _lockAmplitude * (1f - t));
                    yield return null;
                    elapsed = Time.realtimeSinceStartup - start;
                }
                target.localRotation = Quaternion.identity;
            }
        }

        private IEnumerator PendingPulse(RectTransform target)
        {
            float start = Time.realtimeSinceStartup;
            while (true)
            {
                if (!_motionEnabled)
                {
                    target.localScale = Vector3.one;
                    yield return new WaitForSecondsRealtime(0.5f);
                    start = Time.realtimeSinceStartup;
                    continue;
                }
                float cycle = (Time.realtimeSinceStartup - start) / Mathf.Max(0.1f, _pendingPeriod);
                float wave = 0.5f - 0.5f * Mathf.Cos(cycle * 2f * Mathf.PI);
                target.localScale = Vector3.one * Mathf.LerpUnclamped(1f, _pendingPulseScale, wave);
                yield return null;
            }
        }

        private IEnumerator CoinsEffect(AlmediaButtonNotification message)
        {
            int count = _coins != null ? _coins.childCount : 0;
            bool showAmount = _floatLabel != null && message.Reward != null;
            if (count == 0 && !showAmount) yield break;

            Vector2 start = Vector2.zero;
            if (count > 0)
            {
                var origin = _bubbleMessage != null && _bubbleMessage.Icon != null ? _bubbleMessage.Icon.position : _bubble.transform.position;
                start = _coins.InverseTransformPoint(origin);
                _coins.gameObject.SetActive(true);
                for (int i = 0; i < count; i++)
                {
                    var coin = (RectTransform)_coins.GetChild(i);
                    coin.anchoredPosition = start;
                    coin.gameObject.SetActive(false);
                }
            }

            if (showAmount)
            {
                _floatLabel.text = LinkMessageView.FormatReward(message.Reward);
                _floatLabel.gameObject.SetActive(true);
            }

            float flight = Mathf.Max(0.01f, _coinFlight.Duration);
            float coinsTotal = count > 0 ? flight + Mathf.Max(0f, _coinStagger) * (count - 1) : 0f;
            float amountTotal = showAmount ? Mathf.Max(0.01f, _floatSeconds) : 0f;
            float total = Mathf.Max(coinsTotal, amountTotal);
            float arc = Mathf.Max(20f, start.magnitude * 0.3f);
            bool squashed = false;
            float startTime = Time.realtimeSinceStartup;
            float elapsed = 0f;
            while (elapsed < total)
            {
                for (int i = 0; i < count; i++)
                {
                    var coin = (RectTransform)_coins.GetChild(i);
                    float t = Mathf.Clamp01((elapsed - i * _coinStagger) / flight);
                    coin.gameObject.SetActive(t > 0f && t < 1f);
                    float eased = _coinFlight.Evaluate(t);
                    coin.anchoredPosition = Vector2.LerpUnclamped(start, _coinRestPositions[i], eased) + Vector2.up * (Mathf.Sin(t * Mathf.PI) * arc);
                    coin.localScale = Vector3.one * (t < 0.7f ? 1f : Mathf.Lerp(1f, 0.4f, (t - 0.7f) / 0.3f));
                }

                if (!squashed && count > 0 && elapsed >= flight && _icon != null)
                {
                    squashed = true;
                    StopMotion(ref _squashMotion);
                    _squashMotion = StartCoroutine(Squash());
                }

                if (showAmount)
                {
                    float rise = Mathf.Clamp01(elapsed / amountTotal);
                    _floatLabel.rectTransform.anchoredPosition = new Vector2(_floatLabel.rectTransform.anchoredPosition.x, _floatRestY + rise * _floatDistance);
                    var color = _floatColor;
                    color.a *= 1f - rise;
                    _floatLabel.color = color;
                }

                yield return null;
                elapsed = Time.realtimeSinceStartup - startTime;
            }

            _coinsMotion = null;
            HideEffects();
        }

        private IEnumerator Squash()
        {
            yield return UITween.Run(_squash, t =>
            {
                float amount = Mathf.Sin(Mathf.Clamp01(t) * Mathf.PI) * SquashAmount;
                _iconSquash = new Vector2(1f + amount, 1f - amount);
                ApplyIconScale();
            });
            _iconSquash = Vector2.one;
            ApplyIconScale();
            _squashMotion = null;
        }

        private void HideEffects()
        {
            if (_coins != null)
            {
                for (int i = 0; i < _coins.childCount && _coinRestPositions != null && i < _coinRestPositions.Length; i++)
                {
                    var coin = (RectTransform)_coins.GetChild(i);
                    coin.anchoredPosition = _coinRestPositions[i];
                    coin.localScale = Vector3.one;
                    coin.gameObject.SetActive(true);
                }
                _coins.gameObject.SetActive(false);
            }
            if (_floatLabel != null)
            {
                _floatLabel.gameObject.SetActive(false);
                _floatLabel.rectTransform.anchoredPosition = new Vector2(_floatLabel.rectTransform.anchoredPosition.x, _floatRestY);
                _floatLabel.color = _floatColor;
            }
        }

        private void StopAllMotion()
        {
            StopMotion(ref _pressMotion);
            StopMotion(ref _indicatorMotion);
            StopMotion(ref _indicatorLoop);
            StopMotion(ref _badgeMotion);
            StopMotion(ref _bubbleMotion);
            StopMotion(ref _coinsMotion);
            StopMotion(ref _squashMotion);
            StopMotion(ref _idleLoop);
            StopMotion(ref _readyLoop);
            _iconPress = 1f;
            _iconSquash = Vector2.one;
            RestReady();
            RestIdle();
            HideEffects();
            if (_indicator != null) ResetIndicatorPose();
            if (_badge != null) _badge.transform.localScale = Vector3.one;
            if (_bubble != null)
            {
                _bubble.SetActive(false);
                _bubble.transform.localScale = Vector3.one;
            }
            if (_bubbleGroup != null) _bubbleGroup.alpha = 1f;
        }

        private void StopMotion(ref Coroutine motion)
        {
            if (motion == null) return;
            StopCoroutine(motion);
            motion = null;
        }

        #endregion

#if UNITY_EDITOR
        private static int _previews;

        [ContextMenu("Preview/Not linked")]
        private void PreviewNotLinked()
            => Preview(new AlmediaStatus.Eligible(), new ButtonStateItem
            {
                presentationId = $"preview-{++_previews}",
                source = AlmediaButtonStateSource.Default.WireName,
                indicator = AlmediaButtonIndicator.Lock,
                actionType = "showLink"
            }, null);

        [ContextMenu("Preview/Reward ready")]
        private void PreviewRewardReady()
            => Preview(new AlmediaStatus.Linked(true, true), new ButtonStateItem
            {
                presentationId = $"preview-{++_previews}",
                source = AlmediaButtonStateSource.Snapshot.WireName,
                timestamp = DateTime.UtcNow.ToString("o"),
                indicator = AlmediaButtonIndicator.Check,
                badge = "CLAIM",
                actionType = "showRewardHub"
            }, PreviewMessage(AlmediaButtonDisplay.Bubble, "Reward ready", "{reward} {inGameReward} ready to claim", AlmediaButtonIcon.Coin, AlmediaButtonEffect.Coins));

        [ContextMenu("Preview/Pending install")]
        private void PreviewPendingInstall()
            => Preview(new AlmediaStatus.Linked(true, true), new ButtonStateItem
            {
                presentationId = $"preview-{++_previews}",
                source = AlmediaButtonStateSource.Snapshot.WireName,
                timestamp = DateTime.UtcNow.ToString("o"),
                indicator = AlmediaButtonIndicator.Pending,
                actionType = "showOffer"
            }, PreviewMessage(AlmediaButtonDisplay.Bubble, "Install Royal Match", "Earn {reward} for level 5", AlmediaButtonIcon.Link, ""));

        [ContextMenu("Preview/Banner")]
        private void PreviewBanner()
            => Preview(null, null, PreviewMessage(AlmediaButtonDisplay.Banner, "Welcome back", "{reward} are waiting for you", AlmediaButtonIcon.Link, ""));

        [ContextMenu("Preview/Nothing to show")]
        private void PreviewNothing() => Preview(null, null, null);

        private static ButtonNotificationItem PreviewMessage(string display, string headline, string body, string icon, string effect) => new ButtonNotificationItem
        {
            id = $"preview-message-{++_previews}",
            timestamp = DateTime.UtcNow.ToString("o"),
            display = display,
            icon = icon,
            headline = headline,
            bodyTemplate = body,
            hasReward = true,
            reward = new RewardPointsItem { coins = 20, inPlayerCurrency = new MoneyItem { amount = "0.20", currency = "USD" }, inUsd = new MoneyItem { amount = "0.20", currency = "USD" } },
            hasInGameReward = true,
            inGameReward = new InGameRewardItem { amount = 1000, code = "coins" },
            effect = effect,
            actionType = "showRewardHub"
        };

        private static void Preview(AlmediaStatus status, ButtonStateItem state, ButtonNotificationItem message)
        {
            if (!Application.isPlaying)
            {
                Debug.LogWarning("LinkButton preview runs in Play Mode.");
                return;
            }
            var mock = Bridge.NativeBridgeFactory.ActiveMock;
            if (mock == null)
            {
                Debug.LogWarning("LinkButton preview: initialize the SDK first, with Auto-Initialize From Prefabs or Almedia.Initialize.");
                return;
            }
            mock.CancelPending();
            if (status != null) mock.EmitStatus(status);
            if (status != null || message == null) mock.EmitButtonState(state);
            if (message != null) mock.EmitButtonNotifications(new[] { message });
        }
#endif
    }
}
