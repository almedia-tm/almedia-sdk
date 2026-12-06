using System;
using System.Collections.Generic;
using System.Globalization;
using AlmediaSDK.Bridge;

namespace AlmediaSDK.Editor.Testing
{
    /// <summary>
    /// Editor-only test hook that drives <see cref="Almedia"/> into any state without a device or a
    /// backend. It does not exist in player builds, so code that references it compiles only in the
    /// editor. Every call goes through the same path as a native callback, synchronously.
    ///
    /// The first call to any method except <see cref="WithAction"/> puts the editor mock into manual mode
    /// for the rest of the play session: the simulated flows that <see cref="Almedia.Initialize"/> and the
    /// other calls start become no-ops, so they cannot race the emitted callbacks. A domain reload resets
    /// manual mode.
    /// </summary>
    public static class AlmediaEditorMock
    {
        /// <summary>
        /// Delivers <paramref name="status"/> as if native had reported it. <see cref="Almedia.Status"/>
        /// equals it afterwards, and <see cref="Almedia.OnStatusChanged"/> fires as it would for a native report.
        /// </summary>
        public static void EmitStatus(AlmediaStatus status)
        {
            if (status is null) throw new ArgumentNullException(nameof(status));
            Mock().EmitStatus(status);
        }

        /// <summary>Fires <see cref="Almedia.OnErrorOccurred"/> with the given code and message.</summary>
        public static void EmitError(AlmediaErrorCode code, string message)
        {
            if (code is null) throw new ArgumentNullException(nameof(code));
            Mock().EmitError(code, message);
        }

        /// <summary>Fires <see cref="Almedia.OnLinkCompleted"/> with the current UTC timestamp.</summary>
        public static void EmitLinkCompleted() => Mock().EmitLinkCompleted();

        /// <summary>
        /// Fires <see cref="Almedia.OnNotificationsReceived"/> with the given notifications. The SDK does
        /// not raise the event for an empty batch.
        /// </summary>
        public static void EmitNotifications(params AlmediaNotification[] notifications)
        {
            var bridge = Mock();
            var items = notifications == null
                ? Array.Empty<NotificationItem>()
                : Array.ConvertAll(notifications, ToItem);
            bridge.EmitNotifications(items);
        }

        /// <summary>
        /// Returns a copy of <paramref name="notification"/> with <paramref name="action"/>, to pass to
        /// <see cref="EmitNotifications"/>. It does not change the editor mock. On a device, only the backend
        /// sets actions. The URL of an <see cref="AlmediaNotificationAction.OpenWebview"/> or
        /// <see cref="AlmediaNotificationAction.OpenBrowser"/> must be an absolute http or https URL. The
        /// editor does not check which hosts the in-app screen may open.
        /// </summary>
        public static AlmediaNotification WithAction(AlmediaNotification notification, AlmediaNotificationAction action)
        {
            if (notification is null) throw new ArgumentNullException(nameof(notification));
            if (action is null) throw new ArgumentNullException(nameof(action));
            RequireUsableUrl(action, nameof(action));
            return new AlmediaNotification(notification.Id, notification.Title, notification.Message, notification.Timestamp,
                notification.Display, notification.IconUrl, action);
        }

        /// <summary>
        /// Applies <paramref name="state"/> as what the Link button shows: <see cref="Almedia.ButtonState"/> holds
        /// it and <see cref="Almedia.OnButtonStateChanged"/> fires. A null <paramref name="state"/> models native
        /// reporting nothing to show. The bundled button shows a state only when the current status allows its
        /// action, so emit the status first. A page or browser action needs an absolute http or https URL.
        /// </summary>
        public static void EmitButtonState(AlmediaButtonState state)
        {
            if (state?.Action != null) RequireUsableUrl(state.Action, nameof(state));
            Mock().EmitButtonState(state == null ? null : ToItem(state));
        }

        /// <summary>
        /// Fires <see cref="Almedia.OnButtonNotificationsReceived"/> with the given messages. The SDK does not
        /// raise the event for an empty batch, and shows a message id it already received only once per session.
        /// A page or browser action needs an absolute http or https URL.
        /// </summary>
        public static void EmitButtonNotifications(params AlmediaButtonNotification[] notifications)
        {
            var bridge = Mock();
            var items = notifications == null
                ? Array.Empty<ButtonNotificationItem>()
                : Array.ConvertAll(notifications, n =>
                {
                    if (n?.Action != null) RequireUsableUrl(n.Action, nameof(notifications));
                    return ToItem(n);
                });
            bridge.EmitButtonNotifications(items);
        }

        private static void RequireUsableUrl(AlmediaNotificationAction action, string paramName)
        {
            var url = action.UrlOrNull;
            if (url != null
                && (!Uri.TryCreate(url, UriKind.Absolute, out var uri)
                    || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)
                    || string.IsNullOrEmpty(uri.Host)))
                throw new ArgumentException("An action needs an absolute http or https URL.", paramName);
        }

        /// <summary>
        /// Fires <see cref="Almedia.OnInGameRewardGrantRequested"/> with a generated grant id and the
        /// current UTC timestamp. The SDK drops a grant without rewards.
        /// </summary>
        public static void EmitInGameRewardGrant(params AlmediaInGameReward[] rewards)
            => EmitInGameRewardGrant(null, rewards);

        /// <summary>
        /// Fires <see cref="Almedia.OnInGameRewardGrantRequested"/> with an explicit grant id. Emit the
        /// same id twice to reproduce a redelivered grant. A null or empty <paramref name="id"/>
        /// generates one.
        /// </summary>
        public static void EmitInGameRewardGrant(string id, params AlmediaInGameReward[] rewards)
        {
            var bridge = Mock();
            var items = rewards == null
                ? Array.Empty<InGameRewardItem>()
                : Array.ConvertAll(rewards, ToItem);
            bridge.EmitInGameRewardGrant(new InGameRewardGrantResponse
            {
                id = IdOrNew(id),
                timestamp = DateTime.UtcNow.ToString("o"),
                rewards = items
            });
        }

        /// <summary>
        /// Applies <paramref name="progress"/> as the latest snapshot: <see cref="Almedia.Progress"/> holds
        /// it and <see cref="Almedia.OnProgressUpdated"/> fires. A null <paramref name="progress"/> models
        /// native clearing the snapshot.
        /// </summary>
        public static void EmitProgress(AlmediaProgress progress)
            => Mock().EmitProgress(progress == null ? null : ToResponse(progress));

        /// <summary>
        /// Fires <see cref="Almedia.OnTaskCompleted"/>. Emit the same <paramref name="id"/> twice to
        /// reproduce a replay. A null or empty <paramref name="id"/> generates one.
        /// </summary>
        public static void EmitTaskCompleted(string id, AlmediaCompletedTask task)
        {
            if (task is null) throw new ArgumentNullException(nameof(task));
            Mock().EmitTaskCompleted(new TaskCompletedResponse
            {
                id = IdOrNew(id),
                task = ToItem(task)
            });
        }

        /// <summary>
        /// Fires <see cref="Almedia.OnBalanceChanged"/> with the balance after the change and the signed
        /// change. A null or empty <paramref name="id"/> generates one.
        /// </summary>
        public static void EmitBalanceChanged(string id, AlmediaRewardPoints balance, AlmediaRewardPoints change)
        {
            if (balance is null) throw new ArgumentNullException(nameof(balance));
            if (change is null) throw new ArgumentNullException(nameof(change));
            Mock().EmitBalanceChanged(new BalanceChangedResponse
            {
                id = IdOrNew(id),
                balance = ToItem(balance),
                change = ToItem(change)
            });
        }

        /// <summary>
        /// Fires <see cref="Almedia.OnScreenPresented"/>. Follow it with <see cref="EmitScreenDismissed"/>:
        /// native reports every presented screen as dismissed exactly once.
        /// </summary>
        public static void EmitScreenPresented(AlmediaScreen screen)
        {
            if (screen is null) throw new ArgumentNullException(nameof(screen));
            Mock().EmitScreenPresented(screen);
        }

        /// <summary>Fires <see cref="Almedia.OnScreenDismissed"/> with the given result.</summary>
        public static void EmitScreenDismissed(AlmediaScreen screen, AlmediaInAppScreenResult result)
        {
            if (screen is null) throw new ArgumentNullException(nameof(screen));
            if (result is null) throw new ArgumentNullException(nameof(result));
            Mock().EmitScreenDismissed(screen, result);
        }

        /// <summary>Delivers a log line through the path the native plugins use for theirs.</summary>
        public static void EmitNativeLog(AlmediaLogLevel level, string message)
        {
            if (level is null) throw new ArgumentNullException(nameof(level));
            Mock().EmitNativeLog(level, message);
        }

        /// <summary>
        /// Stops any pending simulated flow. Every other call here does this on its first use. Call it
        /// explicitly to assert that nothing fires after <see cref="Almedia.Initialize"/>.
        /// </summary>
        public static void CancelPending() => Mock().CancelPending();

        private static EditorMockBridge Mock()
        {
            var bridge = NativeBridgeFactory.ActiveMock;
            if (bridge == null)
            {
                throw new InvalidOperationException(
                    "AlmediaEditorMock: SDK not initialized. Call Almedia.Initialize(...) first.");
            }
            bridge.EnterManualMode();
            return bridge;
        }

        private static string IdOrNew(string id) => string.IsNullOrEmpty(id) ? Guid.NewGuid().ToString("N") : id;

        private static NotificationItem ToItem(AlmediaNotification n) => new NotificationItem
        {
            id = n.Id ?? "",
            title = n.Title ?? "",
            message = n.Message ?? "",
            timestamp = n.Timestamp ?? "",
            type = n.Display ?? "",
            iconUrl = n.IconUrl ?? "",
            actionType = n.Action?.WireType ?? "",
            actionUrl = n.Action?.UrlOrNull ?? ""
        };

        private static InGameRewardItem ToItem(AlmediaInGameReward r) => new InGameRewardItem
        {
            amount = r.Amount,
            code = r.Code ?? ""
        };

        private static ButtonStateItem ToItem(AlmediaButtonState s) => new ButtonStateItem
        {
            presentationId = s.PresentationId ?? "",
            source = s.Source.WireName,
            timestamp = s.Timestamp ?? "",
            indicator = s.Indicator ?? "",
            badge = s.Badge ?? "",
            hasCountdown = s.Countdown != null,
            countdown = new CountdownItem { endsAt = s.Countdown?.EndsAtTimestamp ?? "" },
            hasProgress = s.Progress != null,
            progress = s.Progress == null ? new TaskProgressItem() : new TaskProgressItem { value = s.Progress.Value, target = s.Progress.Target },
            actionType = s.Action?.WireType ?? "",
            actionUrl = s.Action?.UrlOrNull ?? ""
        };

        private static ButtonNotificationItem ToItem(AlmediaButtonNotification n) => new ButtonNotificationItem
        {
            id = n.Id ?? "",
            timestamp = n.Timestamp ?? "",
            display = n.Display ?? "",
            icon = n.Icon ?? "",
            headline = n.Headline ?? "",
            bodyTemplate = n.BodyTemplate ?? "",
            hasReward = n.Reward != null,
            reward = n.Reward == null ? new RewardPointsItem() : ToItem(n.Reward),
            hasInGameReward = n.InGameReward != null,
            inGameReward = n.InGameReward == null ? new InGameRewardItem() : ToItem(n.InGameReward),
            effect = n.Effect ?? "",
            actionType = n.Action?.WireType ?? "",
            actionUrl = n.Action?.UrlOrNull ?? ""
        };

        private static ProgressResponse ToResponse(AlmediaProgress p) => new ProgressResponse
        {
            id = p.Id ?? "",
            timestamp = p.Timestamp ?? "",
            username = p.Username ?? "",
            balance = ToItem(p.Balance),
            earned = ToItem(p.Earned),
            pending = ToItems(p.Pending),
            completed = ToItems(p.Completed),
            expired = ToItems(p.Expired)
        };

        private static TaskItem[] ToItems(IReadOnlyList<AlmediaTask> tasks)
        {
            var items = new TaskItem[tasks.Count];
            for (int i = 0; i < items.Length; i++) items[i] = ToItem(tasks[i]);
            return items;
        }

        private static CompletedTaskItem[] ToItems(IReadOnlyList<AlmediaCompletedTask> tasks)
        {
            var items = new CompletedTaskItem[tasks.Count];
            for (int i = 0; i < items.Length; i++) items[i] = ToItem(tasks[i]);
            return items;
        }

        private static CompletedTaskItem ToItem(AlmediaCompletedTask c) => new CompletedTaskItem
        {
            task = ToItem(c.Task),
            completedAt = c.Timestamp ?? "",
            actualReward = ToItem(c.ActualReward)
        };

        private static TaskItem ToItem(AlmediaTask t) => new TaskItem
        {
            id = t.Id ?? "",
            kind = t.Kind ?? "",
            title = t.Title ?? "",
            reward = ToItem(t.Reward),
            hasProgress = t.Progress != null,
            progress = t.Progress == null
                ? new TaskProgressItem()
                : new TaskProgressItem { value = t.Progress.Value, target = t.Progress.Target },
            rewardDropsAt = t.RewardDropsAtTimestamp ?? ""
        };

        private static RewardPointsItem ToItem(AlmediaRewardPoints r) => new RewardPointsItem
        {
            coins = r.Coins,
            inPlayerCurrency = ToItem(r.InPlayerCurrency),
            inUsd = ToItem(r.InUsd)
        };

        private static MoneyItem ToItem(AlmediaMoney m) => new MoneyItem
        {
            amount = m.Amount.ToString(CultureInfo.InvariantCulture),
            currency = m.Currency ?? ""
        };
    }
}
