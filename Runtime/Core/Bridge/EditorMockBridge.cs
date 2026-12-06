#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace AlmediaSDK.Bridge
{
    internal class EditorMockBridge : INativeBridge
    {
        private const float StatusTransitionDelay = 0.1f;
        private const float LinkFlowDelay = 0.5f;
        private const float PollDelay = 0.2f;
        private const float ScreenCloseDelay = 0.3f;
        private const float ShowLinkRequestWindow = 1f;

        private readonly List<Coroutine> _scheduled = new List<Coroutine>();
        private readonly EditorEventValidation _events = new EditorEventValidation();
        private bool _manualMode;

        // Models the native "only one in-app screen at a time" guard so the arbitration is
        // exercisable in the editor. Auto-sim only; manual-mode tests drive closes directly.
        private bool _screenOpen;

        private readonly Dictionary<string, AlmediaNotificationAction> _actionable = new Dictionary<string, AlmediaNotificationAction>();
        private readonly Dictionary<string, AlmediaNotificationAction> _buttonMessages = new Dictionary<string, AlmediaNotificationAction>();
        private bool _notificationsDisabled;
        private bool _linkButtonDisabled;
        private float _lastShowLinkRequestAt = -1f;
        private int _polls;
        private int _buttonStates;
        private bool _rewardClaimed;

        // The last status the mock emitted; the notification action gate reads it.
        private AlmediaStatus _lastStatus = new AlmediaStatus.NotInitialized();

        // The resolved button state native would hold; null while there is nothing to show.
        private ButtonStateItem _lastButtonState;

        // Flips the bridge into manual mode for the rest of the run. After this, every
        // auto-simulate entry point (Initialize/StartLinking/FetchNotifications/...) is a no-op
        // so test-driven Emit* calls can't be clobbered by stale canned coroutines. Idempotent;
        // the first call also cancels any pending auto-simulate scheduled before the flip
        // (e.g. the SimulateInitialize started by an Almedia.Initialize call that
        // immediately precedes a facade Emit*).
        internal void EnterManualMode()
        {
            if (_manualMode) return;
            _manualMode = true;
            CancelPending();
        }

        public void Initialize(string json)
        {
            AlmediaLog.Debug("Editor mock: Initialize");
            var disabled = string.IsNullOrEmpty(json) ? null : JsonUtility.FromJson<InitializeRequest>(json)?.disabledFeatures;
            _notificationsDisabled = disabled != null && Array.IndexOf(disabled, AlmediaFeature.Notifications.WireName) >= 0;
            _linkButtonDisabled = disabled != null && Array.IndexOf(disabled, AlmediaFeature.LinkButton.WireName) >= 0;
            _lastButtonState = null;
            _rewardClaimed = false;
            if (_manualMode) { AlmediaLog.Debug("Editor mock: manual mode — Initialize is a no-op"); return; }

            Schedule(SimulateInitialize());
        }

        public void StartLinking(AlmediaPlacementType placement)
        {
            AlmediaLog.Debug($"Editor mock: StartLinking (placement={placement.WireName})");
            if (_manualMode) { AlmediaLog.Debug("Editor mock: manual mode — StartLinking is a no-op"); return; }
            if (_screenOpen) { AlmediaLog.Debug("Editor mock: an in-app screen is already open — StartLinking is a no-op"); return; }
            _screenOpen = true;
            AlmediaLinkBridge.Dispatch("OnScreenPresented", BuildScreenPresentedJson(AlmediaScreen.Linking));
            Schedule(SimulateLinkFlow());
        }

        public void ShowRewardHub()
        {
            AlmediaLog.Debug("Editor mock: ShowRewardHub");
            if (_manualMode) { AlmediaLog.Debug("Editor mock: manual mode — ShowRewardHub is a no-op"); return; }
            if (_screenOpen) { AlmediaLog.Debug("Editor mock: an in-app screen is already open — ShowRewardHub is a no-op"); return; }
            SimulateScreenLifecycle(AlmediaScreen.RewardHub);
        }

        public void ShowOffer()
        {
            AlmediaLog.Debug("Editor mock: ShowOffer");
            if (_manualMode) { AlmediaLog.Debug("Editor mock: manual mode — ShowOffer is a no-op"); return; }
            if (_screenOpen) { AlmediaLog.Debug("Editor mock: an in-app screen is already open — ShowOffer is a no-op"); return; }
            SimulateScreenLifecycle(AlmediaScreen.Offer);
        }

        public void ShowBoost(string network, double revenue, string currency, string reward)
        {
            AlmediaLog.Debug($"Editor mock: ShowBoost (network={network}, revenue={revenue}, currency={currency}, reward={reward})");
            if (_manualMode) { AlmediaLog.Debug("Editor mock: manual mode — ShowBoost is a no-op"); return; }
            if (_screenOpen) { AlmediaLog.Debug("Editor mock: an in-app screen is already open — ShowBoost is a no-op"); return; }
            SimulateScreenLifecycle(AlmediaScreen.Boost);
        }

        // Simulates native's matched-pair contract: OnScreenPresented synchronously (native
        // commits to presenting before the page loads) and exactly one OnScreenDismissed after
        // ScreenCloseDelay. Callers emit neither for guarded/no-op calls - they must return
        // before reaching this.
        private void SimulateScreenLifecycle(AlmediaScreen screen)
        {
            _screenOpen = true;
            AlmediaLinkBridge.Dispatch("OnScreenPresented", BuildScreenPresentedJson(screen));
            Schedule(SimulateScreenDismiss(screen));
        }

        public void FetchNotifications()
        {
            AlmediaLog.Debug("Editor mock: FetchNotifications");
            if (_manualMode) { AlmediaLog.Debug("Editor mock: manual mode — FetchNotifications is a no-op"); return; }
            Schedule(SimulatePollNotifications());
        }

        public void StartNotificationPolling()
        {
            AlmediaLog.Debug("Editor mock: StartNotificationPolling");
        }

        public void StopNotificationPolling()
        {
            AlmediaLog.Debug("Editor mock: StopNotificationPolling");
        }

        public void TrackPromoLoad(string promoJson) => AlmediaLog.Debug($"Editor mock: TrackPromoLoad {promoJson}");
        public void TrackPopupShow(string popup) => AlmediaLog.Debug($"Editor mock: TrackPopupShow (popup={popup})");
        public void TrackPopupDismiss(string popup) => AlmediaLog.Debug($"Editor mock: TrackPopupDismiss (popup={popup})");
        public void TrackPopupCtaClick(string popup) => AlmediaLog.Debug($"Editor mock: TrackPopupCtaClick (popup={popup})");
        public void TrackNotificationsShow(string notificationIdsJson) => AlmediaLog.Debug($"Editor mock: TrackNotificationsShow {notificationIdsJson}");
        public void TrackNotificationClick(string notificationId) => AlmediaLog.Debug($"Editor mock: TrackNotificationClick id={notificationId}");
        public void TrackButtonNotificationsShow(string notificationIdsJson) => AlmediaLog.Debug($"Editor mock: TrackButtonNotificationsShow {notificationIdsJson}");
        public void Track(string json)
        {
            AlmediaLog.Debug($"Editor mock: Track {WithoutReceipt(json)}");
            Validate("an event", () => _events.Track(json));
        }

        private static void Validate(string what, Action validation)
        {
            try
            {
                validation();
            }
            catch (Exception failure)
            {
                FailureReport.Bug($"Editor mock: dropping {what} the Editor validation failed on", failure);
            }
        }

        // A store receipt is a purchase credential: never in a log, as on device.
        private static string WithoutReceipt(string json)
        {
            EventRequest request;
            try { request = JsonUtility.FromJson<EventRequest>(json); }
            catch (ArgumentException) { return json; }
            if (request == null || (string.IsNullOrEmpty(request.receiptToken) && string.IsNullOrEmpty(request.receiptSignature))) return json;
            if (!string.IsNullOrEmpty(request.receiptToken)) request.receiptToken = "<redacted>";
            if (!string.IsNullOrEmpty(request.receiptSignature)) request.receiptSignature = "<redacted>";
            return JsonUtility.ToJson(request);
        }

        public void SetGlobalEventParam(string key, string type, string value)
        {
            AlmediaLog.Debug($"Editor mock: SetGlobalEventParam {key}={value} ({type})");
            Validate("a global param", () => _events.SetGlobal(key, type, value));
        }

        public void RemoveGlobalEventParam(string key)
        {
            AlmediaLog.Debug($"Editor mock: RemoveGlobalEventParam {key}");
            _events.RemoveGlobal(key);
        }

        public void ClearGlobalEventParams()
        {
            AlmediaLog.Debug("Editor mock: ClearGlobalEventParams");
            _events.ClearGlobals();
        }

        public void ActivateAdjustAutoCapture() => AlmediaLog.Info("Editor mock: native Adjust capture runs on device builds only - nothing is captured in the Editor.");

        public void PerformNotificationAction(string notificationId)
        {
            AlmediaLog.Debug($"Editor mock: PerformNotificationAction id={notificationId}");
            if (_manualMode) { AlmediaLog.Debug("Editor mock: manual mode — PerformNotificationAction is a no-op"); return; }
            if (notificationId == null || !_actionable.TryGetValue(notificationId, out var action))
            {
                AlmediaLog.Warning($"Editor mock: PerformNotificationAction ignored - no actionable notification '{notificationId}'");
                return;
            }
            if (_notificationsDisabled) { AlmediaLog.Debug("Editor mock: notifications are disabled — PerformNotificationAction is a no-op"); return; }
            RouteAction(action, "PerformNotificationAction");
        }

        public void PerformButtonAction(string presentationId)
        {
            AlmediaLog.Debug($"Editor mock: PerformButtonAction id={presentationId}");
            if (_manualMode) { AlmediaLog.Debug("Editor mock: manual mode — PerformButtonAction is a no-op"); return; }
            if (_lastButtonState == null)
            {
                AlmediaLog.Warning("Editor mock: PerformButtonAction ignored - the button has no state");
                return;
            }
            if (presentationId != _lastButtonState.presentationId)
                AlmediaLog.Debug($"Editor mock: PerformButtonAction for '{presentationId}' while holding '{_lastButtonState.presentationId}' — performing the held state");
            if (_linkButtonDisabled) { AlmediaLog.Debug("Editor mock: the link button is disabled — PerformButtonAction is a no-op"); return; }
            if (_lastStatus is AlmediaStatus.NotInitialized || _lastStatus is AlmediaStatus.Disabled)
            {
                AlmediaLog.Debug($"Editor mock: no Link button in status {_lastStatus} — PerformButtonAction is a no-op");
                return;
            }

            var action = AlmediaNotificationAction.FromWire(_lastButtonState.actionType, _lastButtonState.actionUrl) ?? DefaultButtonAction();
            RouteAction(action, "PerformButtonAction");
        }

        public void PerformButtonNotificationAction(string notificationId)
        {
            AlmediaLog.Debug($"Editor mock: PerformButtonNotificationAction id={notificationId}");
            if (_manualMode) { AlmediaLog.Debug("Editor mock: manual mode — PerformButtonNotificationAction is a no-op"); return; }
            if (notificationId == null || !_buttonMessages.TryGetValue(notificationId, out var action))
            {
                AlmediaLog.Warning($"Editor mock: PerformButtonNotificationAction ignored - no button notification '{notificationId}'");
                return;
            }
            if (_linkButtonDisabled) { AlmediaLog.Debug("Editor mock: the link button is disabled — PerformButtonNotificationAction is a no-op"); return; }
            RouteAction(action ?? DefaultButtonAction(), "PerformButtonNotificationAction");
        }

        private AlmediaNotificationAction DefaultButtonAction()
        {
            if (_lastStatus == null) return null;
            if (_lastStatus.CanShowLink) return new AlmediaNotificationAction.ShowLink();
            if (_lastStatus.CanShowRewardHub) return new AlmediaNotificationAction.ShowRewardHub();
            return null;
        }

        // Stands in for native's routing with its guards.
        private void RouteAction(AlmediaNotificationAction action, string call)
        {
            if (action == null) { AlmediaLog.Debug($"Editor mock: {call} has nothing to do in status {_lastStatus}"); return; }
            if (_screenOpen) { AlmediaLog.Debug($"Editor mock: an in-app screen is already open — {call} is a no-op"); return; }
            switch (action)
            {
                case AlmediaNotificationAction.ShowRewardHub _:
                    if (_lastStatus != null && _lastStatus.CanShowRewardHub) SimulateScreenLifecycle(AlmediaScreen.RewardHub);
                    else AlmediaLog.Debug($"Editor mock: {action} requires the reward hub, current status is {_lastStatus} — no-op");
                    return;
                case AlmediaNotificationAction.ShowOffer _:
                    if (_lastStatus != null && _lastStatus.CanShowOffer) SimulateScreenLifecycle(AlmediaScreen.Offer);
                    else AlmediaLog.Debug($"Editor mock: {action} requires an offer, current status is {_lastStatus} — no-op");
                    return;
                case AlmediaNotificationAction.ShowLink _:
                    RequestShowLink(action);
                    return;
            }
            // Any status but Disabled, as on native: the backend decides who gets a page action.
            if (_lastStatus is AlmediaStatus.Disabled) { AlmediaLog.Debug($"Editor mock: {call} while the SDK is disabled — no-op"); return; }
            if (action is AlmediaNotificationAction.OpenBrowser)
            {
                AlmediaLog.Debug($"Editor mock: {action} would be handed to the system");
                return;
            }
            SimulateScreenLifecycle(AlmediaScreen.Notification);
        }

        // Native has no popup: it gates and counts the tap, then asks Unity for the popup. A second
        // request within the window is the double tap native swallows.
        private void RequestShowLink(AlmediaNotificationAction action)
        {
            if (!(_lastStatus is AlmediaStatus.Eligible))
            {
                AlmediaLog.Debug($"Editor mock: {action} requires an eligible status, current status is {_lastStatus} — no-op");
                return;
            }
            float now = Time.realtimeSinceStartup;
            if (_lastShowLinkRequestAt >= 0 && now - _lastShowLinkRequestAt < ShowLinkRequestWindow)
            {
                AlmediaLog.Debug($"Editor mock: {action} requested again within {ShowLinkRequestWindow}s — no-op");
                return;
            }
            _lastShowLinkRequestAt = now;
            AlmediaLog.Debug($"Editor mock: {action} counts the tap and asks Unity for the link popup");
            AlmediaLinkBridge.Dispatch("OnShowLinkRequested", "{}");
        }

        public void TrackInGameRewardGrantDelivered(string grantId) => AlmediaLog.Debug($"Editor mock: TrackInGameRewardGrantDelivered id={grantId}");
        public void TrackProgressDelivered(string progressId) => AlmediaLog.Debug($"Editor mock: TrackProgressDelivered id={progressId}");
        public void TrackTaskCompletedDelivered(string completionId) => AlmediaLog.Debug($"Editor mock: TrackTaskCompletedDelivered id={completionId}");
        public void TrackBalanceChangedDelivered(string changeId) => AlmediaLog.Debug($"Editor mock: TrackBalanceChangedDelivered id={changeId}");
        public void NotifyPlayerQuitting() => AlmediaLog.Debug("Editor mock: NotifyPlayerQuitting");
        public bool ReportFailure(string kind, string tag, string message, string errorClass, string detail) => false;

        // === Emit primitives — test hooks reachable via AlmediaEditorMock ===
        // Each builds the JSON shape the native plugin would send and dispatches it
        // synchronously through AlmediaLinkBridge.Dispatch, where native callbacks arrive.

        internal void EmitStatus(AlmediaStatus status)
            => SendStatusChanged(status ?? new AlmediaStatus.NotInitialized());

        internal void EmitError(AlmediaErrorCode code, string message)
        {
            var json = JsonUtility.ToJson(new ErrorCallbackResponse
            {
                code = (code ?? AlmediaErrorCode.Unknown).WireName,
                message = message ?? ""
            });
            AlmediaLinkBridge.Dispatch("OnError", json);
        }

        internal void EmitLinkCompleted()
        {
            var json = JsonUtility.ToJson(new LinkCompletedResponse
            {
                linkedAt = DateTime.UtcNow.ToString("o")
            });
            AlmediaLinkBridge.Dispatch("OnLinkCompleted", json);
        }

        internal void EmitNotifications(NotificationItem[] items)
        {
            items = items ?? Array.Empty<NotificationItem>();
            foreach (var item in items)
            {
                if (item == null || string.IsNullOrEmpty(item.id)) continue;
                AlmediaNotificationAction action = null;
                try
                {
                    action = AlmediaNotificationAction.FromWire(item.actionType, item.actionUrl);
                }
                catch (FormatException)
                {
                }
                if (action != null) _actionable[item.id] = action;
            }
            var json = JsonUtility.ToJson(new NotificationsReceivedResponse { notifications = items });
            AlmediaLinkBridge.Dispatch("OnNotifications", json);
        }

        // A null state is the clear: the wire carries no state key.
        internal void EmitButtonState(ButtonStateItem state)
        {
            _lastButtonState = state;
            var json = state == null
                ? "{\"hasState\":false}"
                : JsonUtility.ToJson(new ButtonStateChangedResponse { hasState = true, state = state });
            AlmediaLinkBridge.Dispatch("OnButtonStateChanged", json);
        }

        internal void EmitButtonNotifications(ButtonNotificationItem[] items)
        {
            items = items ?? Array.Empty<ButtonNotificationItem>();
            foreach (var item in items)
            {
                if (item == null || string.IsNullOrEmpty(item.id)) continue;
                try
                {
                    _buttonMessages[item.id] = AlmediaNotificationAction.FromWire(item.actionType, item.actionUrl);
                }
                catch (FormatException)
                {
                }
            }
            var json = JsonUtility.ToJson(new ButtonNotificationsResponse { notifications = items });
            AlmediaLinkBridge.Dispatch("OnButtonNotifications", json);
        }

        internal void EmitInGameRewardGrant(InGameRewardGrantResponse response)
        {
            AlmediaLinkBridge.Dispatch("OnInGameRewardGrantRequested", JsonUtility.ToJson(response));
        }

        // A null snapshot is the clear. Hand-built so the wire matches native exactly: no progress key.
        internal void EmitProgress(ProgressResponse snapshot)
        {
            var json = snapshot == null
                ? "{\"hasProgress\":false}"
                : JsonUtility.ToJson(new ProgressUpdatedResponse { hasProgress = true, progress = snapshot });
            AlmediaLinkBridge.Dispatch("OnProgressUpdated", json);
        }

        internal void EmitTaskCompleted(TaskCompletedResponse response)
        {
            AlmediaLinkBridge.Dispatch("OnTaskCompleted", JsonUtility.ToJson(response));
        }

        internal void EmitBalanceChanged(BalanceChangedResponse response)
        {
            AlmediaLinkBridge.Dispatch("OnBalanceChanged", JsonUtility.ToJson(response));
        }

        internal void EmitScreenPresented(AlmediaScreen screen)
        {
            AlmediaLinkBridge.Dispatch("OnScreenPresented", BuildScreenPresentedJson(screen));
        }

        internal void EmitScreenDismissed(AlmediaScreen screen, AlmediaInAppScreenResult result)
        {
            AlmediaLinkBridge.Dispatch("OnScreenDismissed", BuildScreenDismissedJson(screen, result));
        }

        internal void EmitNativeLog(AlmediaLogLevel level, string message)
        {
            var json = JsonUtility.ToJson(new NativeLogResponse
            {
                level = (level ?? AlmediaLogLevel.Debug).WireName,
                message = message ?? ""
            });
            AlmediaLinkBridge.Dispatch("OnNativeLog", json);
        }

        // === Coroutine scheduling with safe cleanup ===
        // The Wrap() coroutine IS the handle tracked in _scheduled — StopCoroutine on it
        // disposes the iterator and runs the finally, so cancellation and natural completion
        // both go through the same cleanup path. Exceptions inside inner also propagate
        // through the finally, so a throwing simulate-routine cannot leak the handle.
        // CancelPending snapshots before iterating so a coroutine that re-enters (e.g. a
        // status callback that calls CancelPending) cannot mutate the live list mid-loop.
        // The `completed` flag closes a narrow race where Wrap finishes synchronously
        // (no yields) and removeSelf runs before _scheduled.Add — preventing a stale handle
        // from sticking around forever.

        private void Schedule(IEnumerator routine)
        {
            Coroutine handle = null;
            bool completed = false;
            Action removeSelf = () =>
            {
                completed = true;
                if (handle != null) _scheduled.Remove(handle);
            };
            handle = CoroutineRunner.Run(Wrap(routine, removeSelf));
            if (!completed) _scheduled.Add(handle);
        }

        private static IEnumerator Wrap(IEnumerator inner, Action onComplete)
        {
            try
            {
                while (inner.MoveNext()) yield return inner.Current;
            }
            finally
            {
                onComplete();
            }
        }

        internal void CancelPending()
        {
            var snapshot = _scheduled.ToArray();
            _scheduled.Clear();
            foreach (var c in snapshot)
                CoroutineRunner.Stop(c);
        }

        private IEnumerator SimulateInitialize()
        {
            yield return new WaitForSecondsRealtime(StatusTransitionDelay);
            SendStatusChanged(new AlmediaStatus.Eligible());
        }

        private IEnumerator SimulateScreenDismiss(AlmediaScreen screen)
        {
            bool claims = screen == AlmediaScreen.RewardHub && IsRewardReady(_lastButtonState);
            yield return new WaitForSecondsRealtime(ScreenCloseDelay);
            _screenOpen = false;
            AlmediaLinkBridge.Dispatch("OnScreenDismissed",
                BuildScreenDismissedJson(screen, new AlmediaInAppScreenResult.Completed()));
            if (claims) yield return SimulateClaim();
        }

        // The player claims the ready reward in the reward hub; the poll after the hub closes
        // brings what the backend answers: Reward received, the next goal, and a state without CLAIM.
        private IEnumerator SimulateClaim()
        {
            yield return new WaitForSecondsRealtime(PollDelay);
            _rewardClaimed = true;
            if (_linkButtonDisabled || !(_lastStatus is AlmediaStatus.Linked)) yield break;
            _polls++;
            EmitButtonState(MockNextGoalState());
            EmitButtonNotifications(new[]
            {
                MockBubble(_polls, "Reward received", "{reward} {inGameReward} added to your balance", AlmediaButtonIcon.Coin, AlmediaButtonEffect.Coins, "received"),
                MockBubble(_polls, "Complete level 3", "Get {reward}", AlmediaButtonIcon.Coin, "", "next-goal")
            });
        }

        private static bool IsRewardReady(ButtonStateItem state)
            => state != null && state.indicator == AlmediaButtonIndicator.Check;

        // Models the WEBVIEW linking strategy so pause/resume wiring is exercisable in the
        // editor (production configured with the system-browser strategy fires no pair for
        // linking). StartLinking already sent OnScreenPresented on the commit-to-present;
        // the rest follows the documented contract: the pre-dismissal status refresh, then
        // OnScreenDismissed, then the outcome link callback.
        private IEnumerator SimulateLinkFlow()
        {
            yield return new WaitForSecondsRealtime(LinkFlowDelay);
            _rewardClaimed = false;
            SendStatusChanged(new AlmediaStatus.Linked(true, true));

            _screenOpen = false;
            AlmediaLinkBridge.Dispatch("OnScreenDismissed",
                BuildScreenDismissedJson(AlmediaScreen.Linking, new AlmediaInAppScreenResult.Completed()));

            yield return new WaitForSecondsRealtime(StatusTransitionDelay);
            var json = JsonUtility.ToJson(new LinkCompletedResponse
            {
                linkedAt = DateTime.UtcNow.ToString("o")
            });
            AlmediaLinkBridge.Dispatch("OnLinkCompleted", json);

            // The first poll after linking brings the first snapshots.
            yield return new WaitForSecondsRealtime(PollDelay);
            EmitProgress(MockSnapshot());
            if (!_linkButtonDisabled)
            {
                EmitButtonState(MockRewardReadyState());
                EmitButtonNotifications(new[] { MockBubble(++_polls, "Reward ready", "{reward} ready to claim", AlmediaButtonIcon.Coin, AlmediaButtonEffect.Coins) });
            }
        }

        private IEnumerator SimulatePollNotifications()
        {
            yield return new WaitForSecondsRealtime(PollDelay);
            _polls++;
            EmitNotifications(new[]
            {
                new NotificationItem
                {
                    id = $"mock-{_polls}-1",
                    title = "Mock Reward",
                    message = "You earned a mock reward!",
                    timestamp = DateTime.UtcNow.AddMinutes(-5).ToString("o"),
                    type = "popup"
                },
                new NotificationItem
                {
                    id = $"mock-{_polls}-2",
                    title = "Level Complete",
                    message = "You completed level 3!",
                    timestamp = DateTime.UtcNow.AddHours(-1).ToString("o"),
                    type = "tray",
                    actionType = new AlmediaNotificationAction.OpenBrowser("https://freecash.com/").WireType,
                    actionUrl = "https://freecash.com/"
                },
                new NotificationItem
                {
                    id = $"mock-{_polls}-3",
                    title = "Daily Bonus",
                    message = "Claim your $0.25 daily bonus!",
                    timestamp = DateTime.UtcNow.ToString("o"),
                    type = "popup",
                    actionType = new AlmediaNotificationAction.OpenWebview("https://freecash.com/").WireType,
                    actionUrl = "https://freecash.com/"
                }
            });

            // On device the snapshots ride every messages answer.
            EmitProgress(MockSnapshot());
            if (_lastStatus is AlmediaStatus.Linked && !_linkButtonDisabled)
            {
                EmitButtonState(_rewardClaimed ? MockNextGoalState() : MockRewardReadyState());
                EmitButtonNotifications(new[]
                {
                    MockBubble(_polls, "Next goal: level 10", "Earn {reward} and {inGameReward}", AlmediaButtonIcon.Coin, ""),
                    MockBanner(_polls, "Welcome back", "{reward} are waiting for you")
                });
            }
        }

        // Mirrors fc-backend LINK_BUTTON_STATE_DEFAULTS, the /config linkButton.defaults native resolves for the current status.
        private void EmitDefaultButtonState()
        {
            if (_linkButtonDisabled) return;
            switch (_lastStatus)
            {
                case AlmediaStatus.Eligible _:
                    EmitButtonState(new ButtonStateItem
                    {
                        presentationId = "default:eligible",
                        source = AlmediaButtonStateSource.Default.WireName,
                        indicator = AlmediaButtonIndicator.Lock,
                        actionType = "showLink"
                    });
                    break;
                case AlmediaStatus.Linked _:
                    EmitButtonState(new ButtonStateItem
                    {
                        presentationId = "default:linked",
                        source = AlmediaButtonStateSource.Default.WireName,
                        actionType = "showRewardHub"
                    });
                    break;
                default:
                    EmitButtonState(null);
                    break;
            }
        }

        // Gazebo's buttonState template (src/messages/builders.ts defaultButtonState).
        private ButtonStateItem MockRewardReadyState() => new ButtonStateItem
        {
            presentationId = $"mock-state-{++_buttonStates}",
            source = AlmediaButtonStateSource.Snapshot.WireName,
            timestamp = DateTime.UtcNow.ToString("o"),
            indicator = AlmediaButtonIndicator.Check,
            badge = "CLAIM",
            actionType = "showRewardHub"
        };

        private ButtonStateItem MockNextGoalState() => new ButtonStateItem
        {
            presentationId = $"mock-state-{++_buttonStates}",
            source = AlmediaButtonStateSource.Snapshot.WireName,
            timestamp = DateTime.UtcNow.ToString("o"),
            actionType = "showRewardHub"
        };

        private static ButtonNotificationItem MockBubble(int poll, string headline, string body, string icon, string effect, string slot = "bubble") => new ButtonNotificationItem
        {
            id = $"mock-{poll}-{slot}",
            timestamp = DateTime.UtcNow.ToString("o"),
            display = AlmediaButtonDisplay.Bubble,
            icon = icon,
            headline = headline,
            bodyTemplate = body,
            hasReward = true,
            reward = MockPoints(20, "0.18", "0.20"),
            hasInGameReward = true,
            inGameReward = new InGameRewardItem { amount = 1000, code = "coins" },
            effect = effect,
            actionType = "showRewardHub"
        };

        private static ButtonNotificationItem MockBanner(int poll, string headline, string body) => new ButtonNotificationItem
        {
            id = $"mock-{poll}-banner",
            timestamp = DateTime.UtcNow.ToString("o"),
            display = AlmediaButtonDisplay.Banner,
            icon = AlmediaButtonIcon.Link,
            headline = headline,
            bodyTemplate = body,
            hasReward = true,
            reward = MockPoints(1250, "1.15", "1.25"),
            actionType = "showRewardHub"
        };

        // Fresh id and timestamp each time, so it is always the strictly newer snapshot native would push.
        private static ProgressResponse MockSnapshot() => new ProgressResponse
        {
            id = Guid.NewGuid().ToString("N"),
            timestamp = DateTime.UtcNow.ToString("o"),
            username = "mock_player",
            balance = MockPoints(12500, "11.50", "12.50"),
            earned = MockPoints(6000, "5.52", "6.00"),
            pending = new[]
            {
                MockTask("mock-task-1", "Reach level 10", 2000, "1.84", "2.00", new TaskProgressItem { value = 3, target = 10 },
                    AlmediaTaskKind.Burning, DateTime.UtcNow.AddHours(2).ToString("o"))
            },
            completed = new[]
            {
                new CompletedTaskItem
                {
                    task = MockTask("mock-task-2", "Reach level 3", 400, "0.37", "0.40", null),
                    completedAt = DateTime.UtcNow.AddHours(-1).ToString("o"),
                    actualReward = MockPoints(400, "0.37", "0.40")
                }
            },
            expired = new[] { MockTask("mock-task-3", "Play 7 days in a row", 1000, "0.92", "1.00", null) }
        };

        private static TaskItem MockTask(string id, string title, long coins, string eur, string usd, TaskProgressItem progress,
            string kind = AlmediaTaskKind.Main, string rewardDropsAt = "") => new TaskItem
        {
            id = id,
            kind = kind,
            rewardDropsAt = rewardDropsAt,
            title = title,
            reward = MockPoints(coins, eur, usd),
            hasProgress = progress != null,
            progress = progress ?? new TaskProgressItem()
        };

        private static RewardPointsItem MockPoints(long coins, string eur, string usd) => new RewardPointsItem
        {
            coins = coins,
            inPlayerCurrency = new MoneyItem { amount = eur, currency = "EUR" },
            inUsd = new MoneyItem { amount = usd, currency = "USD" }
        };

        private void SendStatusChanged(AlmediaStatus status)
        {
            _lastStatus = status;
            var wire = status.ToWire();
            SendStatus(wire.status, wire.reason, wire.canShowLink, wire.canShowRewardHub, wire.canShowOffer, wire.canShowBoost);
            // Native announces no button state for the reset of a re-initialization.
            if (!(status is AlmediaStatus.NotInitialized)) EmitDefaultButtonState();
        }

        // Reproduces the native wire shape for a status callback: the reason field appears only
        // when native has one to report, while the availability fields always ride along.
        private void SendStatus(string status, string reason, bool canShowLink, bool canShowRewardHub, bool canShowOffer, bool canShowBoost)
        {
            var reasonPart = reason == null ? "" : $"\"reason\":\"{EscapeJson(reason)}\",";
            var json = "{" +
                $"\"status\":\"{EscapeJson(status)}\",{reasonPart}" +
                $"\"canShowLink\":{(canShowLink ? "true" : "false")}," +
                $"\"canShowRewardHub\":{(canShowRewardHub ? "true" : "false")}," +
                $"\"canShowOffer\":{(canShowOffer ? "true" : "false")}," +
                $"\"canShowBoost\":{(canShowBoost ? "true" : "false")}" +
                "}";
            AlmediaLinkBridge.Dispatch("OnStatusChanged", json);
        }

        internal static string BuildScreenPresentedJson(AlmediaScreen screen)
        {
            return $"{{\"screen\":\"{screen.WireName}\"}}";
        }

        // Reproduces the exact native wire shape for a screen-dismissed callback, including the
        // literal `"error":null` for non-failed outcomes. JsonUtility cannot emit a null nested
        // object, so hand-building the string is what actually exercises the real parse path (and
        // the null trap).
        internal static string BuildScreenDismissedJson(AlmediaScreen screen, AlmediaInAppScreenResult result)
        {
            result = result ?? new AlmediaInAppScreenResult.Cancelled();
            var screenStr = screen.WireName;
            var resultStr = result.WireName;
            if (!(result is AlmediaInAppScreenResult.Failed failed))
                return $"{{\"screen\":\"{screenStr}\",\"result\":\"{resultStr}\",\"error\":null}}";

            var code = failed.Error.Code.WireName;
            var message = EscapeJson(failed.Error.Message ?? "");
            return $"{{\"screen\":\"{screenStr}\",\"result\":\"{resultStr}\",\"error\":{{\"code\":\"{code}\",\"message\":\"{message}\"}}}}";
        }

        private static string EscapeJson(string s)
        {
            var escaped = new StringBuilder(s.Length);
            foreach (var c in s)
            {
                if (c == '\\' || c == '"') escaped.Append('\\').Append(c);
                else if (c < ' ') escaped.Append("\\u").Append(((int)c).ToString("x4"));
                else escaped.Append(c);
            }
            return escaped.ToString();
        }

    }
}
#endif
