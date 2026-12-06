using System;
using System.Collections;
using System.Collections.Generic;
using AlmediaSDK.UI;
using UnityEngine;

namespace AlmediaSDK
{
    /// <summary>
    /// The component that drives a Link button. The SDK decides what the button shows from
    /// <see cref="Almedia.ButtonState"/> and the player's status, activates the GameObject while there is
    /// something to show, hands it temporary messages one at a time and records impressions. Derive from it
    /// for your own button: implement <see cref="ApplyState"/>, <see cref="ShowMessage"/> and
    /// <see cref="HideMessage"/> with your visuals, and wire your taps to <see cref="PerformButtonAction"/>
    /// and <see cref="PerformMessageAction"/>. An override of <see cref="Awake"/>, <see cref="OnEnable"/>,
    /// <see cref="OnDisable"/> or <see cref="OnDestroy"/> calls the base implementation. To hide the button
    /// yourself, use <see cref="PresentationEnabled"/>, not the GameObject's active state.
    /// </summary>
    public abstract class AlmediaLinkButtonController : MonoBehaviour
    {
        // A message waits this long for a button that can show it, then the SDK drops it.
        internal const float MessageWaitSeconds = 10f;

        // After a status event the button waits this long, and at least StatePairFrames frames, for the
        // button-state event of the same change before it hides or reports a hidden impression.
        internal const float StatePairSeconds = 0.25f;
        internal const int StatePairFrames = 2;

        private static readonly List<AlmediaLinkButtonController> Registered = new List<AlmediaLinkButtonController>();
        private static readonly List<AlmediaLinkButtonController> Settling = new List<AlmediaLinkButtonController>();
        private static bool _settleHooked;

        [Header("Publisher controls")]
        [Tooltip("Off: the button shows nothing, keeps the latest state and records no impression. Toggle it from code with PresentationEnabled, for example to hide the button during gameplay.")]
        [SerializeField] private bool _presentationEnabled = true;

        [Tooltip("Off: temporary messages never show on this button; the button itself still does. Toggle it from code with MessagesEnabled.")]
        [SerializeField] private bool _messagesEnabled = true;

        [Tooltip("Seconds a message stays on the button before the next one shows.")]
        [Min(1f)]
        [SerializeField] private float _messageHoldSeconds = 3f;

        [Tooltip("The name the link popup opened by this button reports as its source, through the AlmediaLinkPopupController events. Give each button its own name, for example home_screen or shop.")]
        [SerializeField] private string _sourceName = AlmediaLinkSource.DefaultLinkButtonName;

        private AlmediaButtonState _shown;
        private bool _applied;
        private bool _refreshing;
        private float _settleAt;
        private int _settleFrame;
        private string _reportedPresentation;
        private AlmediaButtonNotification _message;
        private Coroutine _messageHold;

        /// <summary>
        /// Whether the button may show anything. While false it shows nothing, keeps the latest state and
        /// records no impression; turning it back on shows what is valid then.
        /// </summary>
        public bool PresentationEnabled
        {
            get => _presentationEnabled;
            set
            {
                if (_presentationEnabled == value) return;
                _presentationEnabled = value;
                Refresh(settled: true);
            }
        }

        /// <summary>
        /// Whether temporary messages may show on this button. Turning it off hides the current message;
        /// messages that arrive meanwhile wait for another button, then expire.
        /// </summary>
        public bool MessagesEnabled
        {
            get => _messagesEnabled;
            set
            {
                if (_messagesEnabled == value) return;
                _messagesEnabled = value;
                if (value) OfferMessages();
                else DropMessage();
            }
        }

        /// <summary>The message the button shows right now, or <c>null</c>.</summary>
        protected AlmediaButtonNotification CurrentMessage => _message;

        /// <summary>
        /// Renders <paramref name="state"/>, or hides every part of the button when it is <c>null</c>. Called
        /// once from <see cref="Awake"/>, and again whenever the state to show changes. The GameObject is active
        /// while a state is applied and is deactivated after <c>null</c>. The same state is never applied twice
        /// in a row.
        /// </summary>
        protected abstract void ApplyState(AlmediaButtonState state);

        /// <summary>Shows <paramref name="message"/> next to the button. One message shows at a time.</summary>
        protected abstract void ShowMessage(AlmediaButtonNotification message);

        /// <summary>
        /// Hides the message. Called when its time is up, when the player taps it, when the button hides, and
        /// when messages are turned off. Can run while the GameObject is being deactivated.
        /// </summary>
        protected abstract void HideMessage();

        /// <summary>
        /// Call when the player taps the button. Performs the action of the state it shows, as
        /// <see cref="Almedia.PerformButtonAction"/> does, and records the tap.
        /// </summary>
        protected void PerformButtonAction()
        {
            if (_shown == null)
            {
                AlmediaLog.Debug("Tap on a Link button that shows nothing; ignoring it.");
                return;
            }
            Almedia.PerformButtonActionCore(ButtonLinkPopup, _sourceName);
        }

        /// <summary>
        /// Call when the player taps the message. Performs its action, as
        /// <see cref="Almedia.PerformAction(AlmediaButtonNotification)"/> does, and hides the message. Returns false
        /// when nothing was sent, as before the SDK is ready.
        /// </summary>
        protected bool PerformMessageAction()
        {
            var message = _message;
            if (message == null)
            {
                AlmediaLog.Debug("Tap on a Link button message that is not showing; ignoring it.");
                return false;
            }
            bool sent = Almedia.PerformButtonNotificationActionCore(message, ButtonLinkPopup);
            if (sent)
            {
                DropMessage();
                OfferMessages();
            }
            return sent;
        }

        internal virtual AlmediaLinkPopupController ButtonLinkPopup => null;

        internal virtual bool HasMessageSurface => true;

        internal virtual bool CanShowMessage(AlmediaButtonNotification message) => true;

        // Called when a refresh keeps the state the button shows. The status can have changed.
        internal virtual void ShownStateKept() { }

        protected virtual void Awake()
        {
            Almedia.InitializeIfNeeded();
            Almedia.OnStatusChanged += HandleStatusChanged;
            Almedia.OnButtonStateChanged += HandleButtonStateChanged;
            Registered.Add(this);
            Refresh(settled: true);
        }

        protected virtual void OnEnable()
        {
            if (_refreshing) return;
            OfferMessages();
        }

        protected virtual void OnDisable()
        {
            DropMessage();
        }

        protected virtual void OnDestroy()
        {
            Almedia.OnStatusChanged -= HandleStatusChanged;
            Almedia.OnButtonStateChanged -= HandleButtonStateChanged;
            Registered.Remove(this);
            Settling.Remove(this);
        }

        internal static void OfferMessagesToEnabled()
        {
            for (int i = Registered.Count - 1; i >= 0; i--)
            {
                if (Registered[i] == null) Registered.RemoveAt(i);
                else Registered[i].OfferMessages();
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnDomainReload()
        {
            Registered.Clear();
            Settling.Clear();
            if (_settleHooked) Canvas.willRenderCanvases -= SettleAll;
            _settleHooked = false;
        }

        // Only an action the player's status allows is shown.
        internal static bool IsActionable(AlmediaButtonState state, AlmediaStatus status)
        {
            switch (state.Action)
            {
                case null: return status.CanShowLink || status.CanShowRewardHub;
                case AlmediaNotificationAction.ShowLink _: return status.CanShowLink;
                case AlmediaNotificationAction.ShowRewardHub _: return status.CanShowRewardHub;
                case AlmediaNotificationAction.ShowOffer _: return status.CanShowOffer;
                case AlmediaNotificationAction.OpenWebview _:
                case AlmediaNotificationAction.OpenBrowser _:
                    return !(status is AlmediaStatus.NotInitialized || status is AlmediaStatus.Disabled);
                default: return false;
            }
        }

        private void HandleStatusChanged(AlmediaStatus status) => Refresh(settled: false, awaitsState: true);

        private void HandleButtonStateChanged(AlmediaButtonState state) => Refresh(settled: false);

        // Holds the last visual through the NotInitialized reset of a re-initialization. A status and the
        // state it selects arrive as two events, at times in different frames; the button neither hides nor
        // reports an impression between them.
        private void Refresh(bool settled, bool awaitsState = false)
        {
            bool initialized = !(Almedia.Status is AlmediaStatus.NotInitialized);
            if (!initialized && _applied) return;

            var state = Almedia.ButtonState;
            bool visible = _presentationEnabled && state != null && IsActionable(state, Almedia.Status);
            var next = visible ? state : null;
            if (next == null && _applied && !settled)
            {
                if (awaitsState) SettleAfter(StatePairSeconds, StatePairFrames);
                else SettleAfter(0f, 0);
                return;
            }

            Settling.Remove(this);
            _refreshing = true;
            try
            {
                if (!_applied || next != _shown)
                {
                    _applied = true;
                    _shown = next;
                    if (next != null) gameObject.SetActive(true);
                    try
                    {
                        ApplyState(next);
                    }
                    catch (Exception e)
                    {
                        Report("ApplyState", e);
                    }
                }
                else if (next != null)
                {
                    ShownStateKept();
                }

                if (next == null)
                {
                    DropMessage();
                    gameObject.SetActive(false);
                }
            }
            finally
            {
                _refreshing = false;
            }

            if (initialized) ReportImpression(next);
            OfferMessages();
        }

        // A pending settle keeps the earlier of its own time and the new one.
        private void SettleAfter(float seconds, int frames)
        {
            float at = Time.realtimeSinceStartup + seconds;
            int frame = Time.frameCount + frames;
            if (Settling.Contains(this))
            {
                _settleAt = Mathf.Min(_settleAt, at);
                _settleFrame = Mathf.Min(_settleFrame, frame);
            }
            else
            {
                Settling.Add(this);
                _settleAt = at;
                _settleFrame = frame;
            }

            if (_settleHooked) return;
            _settleHooked = true;
            Canvas.willRenderCanvases += SettleAll;
        }

        private static void SettleAll()
        {
            float now = Time.realtimeSinceStartup;
            int frame = Time.frameCount;
            List<AlmediaLinkButtonController> due = null;
            for (int i = Settling.Count - 1; i >= 0; i--)
            {
                var button = Settling[i];
                if (button != null && (now < button._settleAt || frame < button._settleFrame)) continue;
                Settling.RemoveAt(i);
                if (button == null) continue;
                if (due == null) due = new List<AlmediaLinkButtonController>();
                due.Add(button);
            }

            if (Settling.Count == 0)
            {
                Canvas.willRenderCanvases -= SettleAll;
                _settleHooked = false;
            }

            if (due == null) return;
            foreach (var button in due)
                if (button != null) button.Refresh(settled: true);
        }

        private void ReportImpression(AlmediaButtonState shown)
        {
            var presentation = shown == null ? "" : shown.PresentationId;
            if (presentation == _reportedPresentation) return;
            _reportedPresentation = presentation;
            Almedia.TrackPromoLoad(TrackPromoRequest.For(shown, Almedia.Status));
        }

        #region Messages

        private void OfferMessages()
        {
            if (!isActiveAndEnabled || !_messagesEnabled || !HasMessageSurface || _shown == null || _message != null) return;

            AlmediaButtonNotification message;
            while (true)
            {
                if (!AlmediaUIManager.TryTakeButtonMessage(out message)) return;
                if (CanShowMessage(message)) break;
                AlmediaLog.Warning($"Dropping button notification '{message.Id}': no font of the button can draw its text");
            }

            _message = message;
            try
            {
                ShowMessage(message);
            }
            catch (Exception e)
            {
                Report("ShowMessage", e);
                _message = null;
                return;
            }
            Almedia.TrackButtonNotificationShown(message.Id);
            _messageHold = StartCoroutine(HoldMessage());
        }

        private IEnumerator HoldMessage()
        {
            yield return new WaitForSecondsRealtime(_messageHoldSeconds);
            _messageHold = null;
            EndMessage();
            OfferMessages();
        }

        private void DropMessage()
        {
            if (_message == null) return;
            if (_messageHold != null)
            {
                StopCoroutine(_messageHold);
                _messageHold = null;
            }
            EndMessage();
        }

        private void EndMessage()
        {
            _message = null;
            try
            {
                HideMessage();
            }
            catch (Exception e)
            {
                Report("HideMessage", e);
            }
        }

        #endregion

        private void Report(string method, Exception e)
            => AlmediaLog.Error($"{GetType().Name}.{method} failed: {e.GetType().Name}: {e.Message}");
    }
}
