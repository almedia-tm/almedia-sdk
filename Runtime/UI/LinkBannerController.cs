using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace AlmediaSDK.UI
{
    /// <summary>
    /// The bundled banner for Link button messages. Shows one message at a time at the top of the screen, as wide
    /// as its message up to a maximum: the logo pops in at the centre and flips into the message icon, the icon
    /// glides into place while the pill grows out behind it, the message holds, then the banner slides away.
    /// Every slot is optional.
    /// </summary>
    [DisallowMultipleComponent]
    public class LinkBannerController : AlmediaLinkBannerController
    {
        private const float TextFadeStart = 0.85f;

        [Header("References")]
        [SerializeField] private CanvasGroup _group;
        [SerializeField] private Button _button;
        [Tooltip("The pill. Scaled on X during the entrance, around its own pivot.")]
        [SerializeField] private RectTransform _background;
        [Tooltip("The logo that pops in and flips into the message icon. Place it where the icon sits.")]
        [SerializeField] private RectTransform _logo;
        [SerializeField] private LinkMessageView _message;
        [Tooltip("Faded in as the pill grows. Usually a CanvasGroup on the Message object.")]
        [SerializeField] private CanvasGroup _messageGroup;

        [Header("Size")]
        [Tooltip("The banner fits its message up to this width, in canvas units (716 is 358 pt at the package's 2x scale). 0: no cap.")]
        [SerializeField] private float _maxWidth = 716f;

        [Header("Timing")]
        [Tooltip("Seconds the banner stays before it leaves.")]
        [Min(1f)]
        [SerializeField] private float _holdSeconds = 3.4f;

        [Header("Motion")]
        [Tooltip("Off: the banner appears and disappears in place.")]
        [SerializeField] private bool _motionEnabled = true;
        [Tooltip("The logo pops in alone at the centre.")]
        [SerializeField] private UIMotion _pop = new UIMotion(0.165f, UITween.Overshoot());
        [Tooltip("The logo's half turn in place; past edge-on it shows the message icon.")]
        [SerializeField] private UIMotion _flip = new UIMotion(0.26f, UITween.EaseInOut());
        [Tooltip("The icon glides to its place while the pill grows out from behind it.")]
        [SerializeField] private UIMotion _grow = new UIMotion(0.395f, UITween.CubicBezier(0.2f, 0.9f, 0.25f, 1f));
        [SerializeField] private UIMotion _out = new UIMotion(0.24f, UITween.EaseOut());

        private readonly Queue<(AlmediaButtonNotification message, float queuedAt)> _queue = new Queue<(AlmediaButtonNotification, float)>();
        private float _maxWaitSeconds = AlmediaLinkButtonController.MessageWaitSeconds;
        private AlmediaButtonNotification _current;
        private Coroutine _lifecycle;
        private RectTransform _rect;
        private float _restingY;
        private Image _logoImage;
        private Sprite _logoSprite;
        private Vector2 _logoRestPosition;
        private Vector2 _logoRestSize;
        private Rect _lastSafeArea;
        private int _lastScreenWidth;
        private int _lastScreenHeight;
        private float _safeAreaTopOffset;

        /// <summary>Whether the entrance and exit animate. Off: the banner appears and disappears in place.</summary>
        public bool MotionEnabled
        {
            get => _motionEnabled;
            set => _motionEnabled = value;
        }

        private void Awake()
        {
            if (!Application.isPlaying) return;

            _rect = GetComponent<RectTransform>();
            _restingY = _rect.anchoredPosition.y;
            if (_logo != null)
            {
                _logoImage = _logo.GetComponent<Image>();
                _logoSprite = _logoImage != null ? _logoImage.sprite : null;
                _logoRestPosition = _logo.anchoredPosition;
                _logoRestSize = _logo.sizeDelta;
            }
            if (_button != null)
                _button.onClick.AddListener(HandleTap);
            gameObject.SetActive(false);
        }

        private void OnEnable()
        {
            EventSystemCheck.WarnIfMissing(this, "LinkBanner");
        }

        private void OnDestroy()
        {
            if (!Application.isPlaying) return;

            if (_button != null)
                _button.onClick.RemoveListener(HandleTap);
        }

        private void LateUpdate()
        {
            if (!Application.isPlaying || _current == null) return;

            bool sizeChanged = Screen.width != _lastScreenWidth || Screen.height != _lastScreenHeight;
            bool safeAreaChanged = Screen.safeArea != _lastSafeArea;
            if (!sizeChanged && !safeAreaChanged) return;

            CalculateSafeAreaOffset();
            _rect.anchoredPosition = new Vector2(_rect.anchoredPosition.x, _restingY - _safeAreaTopOffset);
        }

        protected override void ShowButtonNotifications(IReadOnlyList<AlmediaButtonNotification> notifications)
        {
            float now = Time.realtimeSinceStartup;
            foreach (var notification in notifications)
                _queue.Enqueue((notification, now));
            if (_current == null) ShowNext();
        }

        private void ShowNext()
        {
            float now = Time.realtimeSinceStartup;
            while (_queue.Count > 0)
            {
                var (message, queuedAt) = _queue.Dequeue();
                if (now - queuedAt > _maxWaitSeconds)
                {
                    AlmediaLog.Debug($"Dropping banner '{message.Id}': it waited more than {_maxWaitSeconds} s behind others");
                    continue;
                }
                if (_message != null && !_message.CanShow(message))
                {
                    AlmediaLog.Warning($"Dropping banner '{message.Id}': no font of the banner can draw its text");
                    continue;
                }
                _current = message;
                break;
            }
            if (_current == null) return;

            if (_message != null) _message.Populate(_current);
            gameObject.SetActive(true);
            FitSize();
            CalculateSafeAreaOffset();
            _rect.anchoredPosition = new Vector2(_rect.anchoredPosition.x, _restingY - _safeAreaTopOffset);
            Canvas.ForceUpdateCanvases();

            TrackButtonNotificationShown(_current);
            _lifecycle = StartCoroutine(Lifecycle());
        }

        private IEnumerator Lifecycle()
        {
            yield return Entrance();
            yield return UITween.Wait(_holdSeconds);
            yield return Exit();
            Finish();
        }

        private void Finish()
        {
            _lifecycle = null;
            _current = null;
            gameObject.SetActive(false);
            ShowNext();
        }

        private void HandleTap()
        {
            if (_current == null) return;
            if (!PerformButtonNotificationAction(_current)) return;

            if (_lifecycle != null) StopCoroutine(_lifecycle);
            Finish();
        }

        #region Motion

        private IEnumerator Entrance()
        {
            var icon = _message != null ? _message.Icon : null;
            if (!_motionEnabled)
            {
                SetSettled(icon);
                yield break;
            }

            var iconGraphic = icon != null ? icon.GetComponent<Graphic>() : null;
            ResetLogo();
            if (_group != null) _group.alpha = 1f;
            if (_messageGroup != null) _messageGroup.alpha = 0f;
            if (iconGraphic != null) iconGraphic.canvasRenderer.SetAlpha(0f);

            Vector3 slot = icon != null ? _rect.InverseTransformPoint(icon.position) : (Vector3)_rect.rect.center;
            var centre = new Vector3(_rect.rect.center.x, slot.y, 0f);
            var startScale = Vector3.zero;
            if (_background != null)
            {
                var hidden = icon != null ? icon.rect.size : Vector2.zero;
                var full = _background.rect.size;
                startScale = new Vector3(Mathf.Clamp01(hidden.x / Mathf.Max(1f, full.x)), Mathf.Clamp01(hidden.y / Mathf.Max(1f, full.y)), 1f);
                _background.localScale = Vector3.zero;
            }

            if (_logo != null)
            {
                _logo.gameObject.SetActive(true);
                _logo.localPosition = centre;
                _logo.localScale = Vector3.zero;
                yield return UITween.Run(_pop, t => _logo.localScale = Vector3.one * t);

                var iconImage = iconGraphic as Image;
                yield return UITween.Run(_flip, t =>
                {
                    float angle = 180f * Mathf.Clamp01(t);
                    if (angle >= 90f && _logoImage != null && iconImage != null && iconImage.sprite != null) _logoImage.sprite = iconImage.sprite;
                    _logo.localRotation = Quaternion.Euler(0f, angle < 90f ? angle : angle - 180f, 0f);
                });
                _logo.localRotation = Quaternion.identity;
            }

            Vector2 fromSize = _logo != null ? _logo.sizeDelta : Vector2.zero;
            Vector2 toSize = icon != null ? icon.rect.size : fromSize;
            yield return UITween.Run(_grow, t =>
            {
                if (_logo != null)
                {
                    _logo.localPosition = Vector3.LerpUnclamped(centre, slot, t);
                    _logo.sizeDelta = Vector2.LerpUnclamped(fromSize, toSize, t);
                }
                if (_background != null) _background.localScale = Vector3.LerpUnclamped(startScale, Vector3.one, t);
                if (_messageGroup != null) _messageGroup.alpha = Mathf.Clamp01((t - TextFadeStart) / (1f - TextFadeStart));
            });
            SetSettled(icon);
        }

        private void ResetLogo()
        {
            if (_logo == null) return;
            _logo.gameObject.SetActive(false);
            _logo.localRotation = Quaternion.identity;
            _logo.localScale = Vector3.one;
            _logo.anchoredPosition = _logoRestPosition;
            _logo.sizeDelta = _logoRestSize;
            if (_logoImage != null) _logoImage.sprite = _logoSprite;
        }

        private void SetSettled(RectTransform icon)
        {
            if (_group != null) _group.alpha = 1f;
            if (_background != null) _background.localScale = Vector3.one;
            if (_messageGroup != null) _messageGroup.alpha = 1f;
            ResetLogo();
            var iconGraphic = icon != null ? icon.GetComponent<Graphic>() : null;
            if (iconGraphic != null) iconGraphic.canvasRenderer.SetAlpha(1f);
            _rect.anchoredPosition = new Vector2(_rect.anchoredPosition.x, _restingY - _safeAreaTopOffset);
        }

        private void FitSize()
        {
            if (_message == null) return;
            var content = (RectTransform)_message.transform;
            _message.HoldRewardWidths(false);
            LayoutRebuilder.ForceRebuildLayoutImmediate(content);
            float width = LayoutUtility.GetPreferredWidth(content);
            _rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);
            _rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, LayoutUtility.GetPreferredHeight(content));
            LayoutRebuilder.ForceRebuildLayoutImmediate(content);
            if (_maxWidth <= 0f || width <= _maxWidth) return;

            _message.HoldRewardWidths(true);
            _rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, _maxWidth);
            LayoutRebuilder.ForceRebuildLayoutImmediate(content);
        }

        private IEnumerator Exit()
        {
            if (!_motionEnabled) yield break;

            float fromY = _rect.anchoredPosition.y;
            float toY = fromY + _rect.rect.height;
            float x = _rect.anchoredPosition.x;
            yield return UITween.Run(_out, t =>
            {
                _rect.anchoredPosition = new Vector2(x, Mathf.LerpUnclamped(fromY, toY, t));
                if (_group != null) _group.alpha = 1f - Mathf.Clamp01(t);
            });
        }

        #endregion

        private void CalculateSafeAreaOffset()
        {
            _safeAreaTopOffset = SafeAreaInsets.Top(this);
            _lastSafeArea = Screen.safeArea;
            _lastScreenWidth = Screen.width;
            _lastScreenHeight = Screen.height;
        }
    }
}
