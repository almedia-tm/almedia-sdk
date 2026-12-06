using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AlmediaSDK.UI
{
    [DisallowMultipleComponent]
    public class NotificationRowView : MonoBehaviour
    {
#pragma warning disable CS0169, CS0649
        [SerializeField] private Image _iconImage;
#pragma warning restore CS0169, CS0649
        [SerializeField] private TMP_Text _titleText;
        [SerializeField] private TMP_Text _messageText;
        [SerializeField] private TMP_Text _timestampText;
        [SerializeField] private Button _button;

        private AlmediaNotification _notification;

        private void Awake()
        {
            if (!Application.isPlaying) return;
            if (_button != null)
                _button.onClick.AddListener(HandleClick);
        }

        private void OnDestroy()
        {
            if (!Application.isPlaying) return;
            if (_button != null)
                _button.onClick.RemoveListener(HandleClick);
        }

        /// <summary>Whether the labels of this row can draw the title and the message of <paramref name="notification"/>.</summary>
        internal bool CanShow(AlmediaNotification notification)
            => GlyphCoverage.Covers(_titleText, notification.Title) && GlyphCoverage.Covers(_messageText, notification.Message);

        public void Populate(AlmediaNotification notification)
        {
            _notification = notification;
            if (_titleText != null)
                _titleText.text = notification.Title ?? "";
            if (_messageText != null)
                _messageText.text = notification.Message ?? "";
            if (_timestampText != null)
                _timestampText.text = TimeFormatUtils.FormatRelativeTime(notification.ReceivedAt);
        }

        private void HandleClick()
        {
            if (string.IsNullOrEmpty(_notification?.Id)) return;
            AlmediaUIManager.TapNotification(_notification);
        }
    }
}
