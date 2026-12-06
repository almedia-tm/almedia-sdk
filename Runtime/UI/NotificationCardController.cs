using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace AlmediaSDK.UI
{
    [DisallowMultipleComponent]
    public class NotificationCardController : AlmediaNotificationsController
    {
        private const int MaxDisplayedNotifications = 3;

        [Header("References")]
        [SerializeField] private NotificationRowView _rowView;
        [SerializeField] private GameObject _stackedIndicator;
        [SerializeField] private Button _button;

        [Header("Colors")]
        [SerializeField] private Image _backgroundImage;

        [Header("Timing")]
        [SerializeField] private float _animationDuration = 0.5f;
        [SerializeField] private float _dismissDelay = 4f;

        [Header("Layout")]
        [Tooltip("Extra padding below the card for stacked indicator")]
        [SerializeField] private float _bottomPadding = 30f;

        internal static event Action<List<AlmediaNotification>> OnStackedCardTapped;

        private RectTransform _rectTransform;
        private float _restingY;
        private readonly List<AlmediaNotification> _notifications = new List<AlmediaNotification>();
        private bool _isVisible;
        private Coroutine _dismissCoroutine;
        private Coroutine _activeAnimation;
        private float _safeAreaTopOffset;
        private float _offScreenY;
        private Rect _lastSafeArea;
        private int _lastScreenWidth;
        private int _lastScreenHeight;

        /// <summary>
        /// When false, the SDK does not apply the text and colors from Almedia > Settings to this
        /// instance. True for the SDK's built-in prefabs.
        /// </summary>
        [Tooltip("Apply text and color values from Almedia > Settings to this instance. Untick on a Prefab Variant you have fully authored yourself.")]
        [SerializeField] internal bool ApplyHostSettings = true;

        private void Awake()
        {
            if (!Application.isPlaying) return;

            _rectTransform = GetComponent<RectTransform>();
            _restingY = _rectTransform.anchoredPosition.y;
            if (_button != null)
                _button.onClick.AddListener(HandleCardTap);
            if (_stackedIndicator != null)
                _stackedIndicator.SetActive(false);
            gameObject.SetActive(false);
        }

        private void OnEnable()
        {
            ApplySettings();
            EventSystemCheck.WarnIfMissing(this, "NotificationCard");
        }

        private void OnDestroy()
        {
            if (!Application.isPlaying) return;

            if (_button != null)
                _button.onClick.RemoveListener(HandleCardTap);
        }

        private void LateUpdate()
        {
            if (!Application.isPlaying) return;
            if (!_isVisible || _activeAnimation != null) return;

            bool sizeChanged = Screen.width != _lastScreenWidth || Screen.height != _lastScreenHeight;
            bool safeAreaChanged = Screen.safeArea != _lastSafeArea;
            if (!sizeChanged && !safeAreaChanged) return;

            CalculateSafeAreaOffset();
            _rectTransform.anchoredPosition = new Vector2(
                _rectTransform.anchoredPosition.x,
                _restingY - _safeAreaTopOffset);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnDomainReload()
        {
            OnStackedCardTapped = null;
        }

        [Obsolete("The SDK shows notifications itself. For your own notification UI, derive from AlmediaNotificationsController.", true)]
        public void ShowNotifications(List<AlmediaNotification> notifications)
        {
            AlmediaLog.Warning("NotificationCardController.ShowNotifications is no longer supported. The SDK shows notifications itself.");
        }

        protected override void ShowNotifications(IReadOnlyList<AlmediaNotification> notifications)
        {
            var drawable = new List<AlmediaNotification>(notifications.Count);
            foreach (var notification in notifications)
            {
                if (_rowView == null || _rowView.CanShow(notification)) drawable.Add(notification);
                else AlmediaLog.Warning($"Dropping notification '{notification.Id}': no font of the card can draw its text");
            }
            if (drawable.Count == 0) return;

            _notifications.Clear();
            int first = Math.Max(0, drawable.Count - MaxDisplayedNotifications);
            for (int i = first; i < drawable.Count; i++)
                _notifications.Add(drawable[i]);

            UpdateCardContent(_notifications[_notifications.Count - 1]);
            UpdateStackedState();

            TrackNotificationsShown(_notifications);

            if (_isVisible)
            {
                ResetDismissTimer();
            }
            else
            {
                Show();
            }
        }

        private void ApplySettings()
        {
            var settings = AlmediaSettings.Load();
            if (settings == null) return;

            if (!Application.isPlaying || !ApplyHostSettings) return;

            if (_backgroundImage != null)
                _backgroundImage.color = settings.NotificationBackgroundColor;
        }

        private void UpdateCardContent(AlmediaNotification notification)
        {
            if (_rowView == null) return;
            _rowView.Populate(notification);
        }

        private void UpdateStackedState()
        {
            bool isStacked = _notifications.Count > 1;
            if (_stackedIndicator != null)
                _stackedIndicator.SetActive(isStacked);
        }

        private void HandleCardTap()
        {
            if (_notifications.Count == 0) return;
            var latest = _notifications[_notifications.Count - 1];
            if (_notifications.Count > 1)
            {
                if (latest.Action == null) PerformNotificationAction(latest);
                OnStackedCardTapped?.Invoke(new List<AlmediaNotification>(_notifications));
                DismissInstantly();
                return;
            }

            if (PerformNotificationAction(latest)) DismissInstantly();
        }

        private void DismissInstantly()
        {
            _isVisible = false;
            StopDismissTimer();
            StopActiveAnimation();
            gameObject.SetActive(false);
        }

        #region Show / Hide

        private void Show()
        {
            _isVisible = true;
            gameObject.SetActive(true);
            CalculateSafeAreaOffset();

            Canvas.ForceUpdateCanvases();

            _offScreenY = _rectTransform.rect.height + _bottomPadding;
            _rectTransform.anchoredPosition = new Vector2(_rectTransform.anchoredPosition.x, _offScreenY);

            StopActiveAnimation();
            _activeAnimation = StartCoroutine(SlideIn());
            ResetDismissTimer();
        }

        private void Hide()
        {
            _isVisible = false;
            StopDismissTimer();
            StopActiveAnimation();
            _activeAnimation = StartCoroutine(SlideOut());
        }

        private void StopActiveAnimation()
        {
            if (_activeAnimation != null)
            {
                StopCoroutine(_activeAnimation);
                _activeAnimation = null;
            }
        }

        #endregion

        #region Animation

        private IEnumerator SlideIn()
        {
            float x = _rectTransform.anchoredPosition.x;
            var from = new Vector2(x, _offScreenY);
            var to = new Vector2(x, _restingY - _safeAreaTopOffset);

            float startTime = Time.realtimeSinceStartup;
            float endTime = startTime + _animationDuration;

            while (Time.realtimeSinceStartup < endTime)
            {
                float t = (Time.realtimeSinceStartup - startTime) / _animationDuration;
                float eased = EaseOutCubic(t);
                _rectTransform.anchoredPosition = Vector2.LerpUnclamped(from, to, eased);
                yield return null;
            }

            _rectTransform.anchoredPosition = to;
            _activeAnimation = null;
        }

        private IEnumerator SlideOut()
        {
            var from = _rectTransform.anchoredPosition;
            var to = new Vector2(_rectTransform.anchoredPosition.x, _offScreenY);

            float startTime = Time.realtimeSinceStartup;
            float endTime = startTime + _animationDuration;

            while (Time.realtimeSinceStartup < endTime)
            {
                float t = (Time.realtimeSinceStartup - startTime) / _animationDuration;
                float eased = EaseOutCubic(t);
                _rectTransform.anchoredPosition = Vector2.LerpUnclamped(from, to, eased);
                yield return null;
            }

            _rectTransform.anchoredPosition = to;
            _activeAnimation = null;
            gameObject.SetActive(false);
        }

        private static float EaseOutCubic(float t)
        {
            float t1 = t - 1f;
            return t1 * t1 * t1 + 1f;
        }

        #endregion

        #region Dismiss Timer

        private void ResetDismissTimer()
        {
            StopDismissTimer();
            _dismissCoroutine = StartCoroutine(DismissAfterDelay());
        }

        private void StopDismissTimer()
        {
            if (_dismissCoroutine != null)
            {
                StopCoroutine(_dismissCoroutine);
                _dismissCoroutine = null;
            }
        }

        private IEnumerator DismissAfterDelay()
        {
            yield return new WaitForSecondsRealtime(_dismissDelay);
            _dismissCoroutine = null;
            Hide();
        }

        #endregion

        #region Safe Area

        private void CalculateSafeAreaOffset()
        {
            _safeAreaTopOffset = SafeAreaInsets.Top(this);
            _lastSafeArea = Screen.safeArea;
            _lastScreenWidth = Screen.width;
            _lastScreenHeight = Screen.height;
        }

        #endregion
    }
}
