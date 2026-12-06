using System;
using System.Collections.Generic;
using AlmediaSDK.UI;
using UnityEngine;

namespace AlmediaSDK
{
    /// <summary>
    /// The component that shows notifications. The SDK instantiates the prefab assigned to
    /// Almedia > Settings > Default UI Prefabs > Notification Card when the first batch arrives, keeps
    /// it across scenes and calls <see cref="ShowNotifications"/> with every batch. Derive from it for your
    /// own notification UI: implement <see cref="ShowNotifications"/>, call
    /// <see cref="TrackNotificationShown"/> when a notification becomes visible and
    /// <see cref="PerformNotificationAction"/> when the player taps one.
    /// </summary>
    public abstract class AlmediaNotificationsController : MonoBehaviour
    {
        private const int RememberedIds = 128;

        private readonly HashSet<string> _seenIds = new HashSet<string>(StringComparer.Ordinal);
        private readonly Queue<string> _seenOrder = new Queue<string>();

        /// <summary>
        /// Receives every batch of notifications the SDK delivers, oldest first. A notification among
        /// the last 128 this instance received is left out. Show, queue or drop them as the game sees fit.
        /// </summary>
        protected abstract void ShowNotifications(IReadOnlyList<AlmediaNotification> notifications);

        /// <summary>Call when <paramref name="notification"/> becomes visible to the player.</summary>
        protected void TrackNotificationShown(AlmediaNotification notification)
        {
            if (notification == null)
            {
                AlmediaLog.Warning("TrackNotificationShown was called with a null notification. Ignoring this call.");
                return;
            }
            TrackNotificationsShown(new[] { notification });
        }

        /// <summary>Call when <paramref name="notifications"/> become visible to the player together.</summary>
        protected void TrackNotificationsShown(IReadOnlyList<AlmediaNotification> notifications)
        {
            if (notifications == null || notifications.Count == 0) return;

            var ids = new List<string>(notifications.Count);
            foreach (var notification in notifications)
                if (notification != null && !string.IsNullOrEmpty(notification.Id)) ids.Add(notification.Id);
            if (ids.Count == 0) return;

            Almedia.TrackNotificationsShow(JsonUtility.ToJson(new TrackNotificationsShowRequest { notificationIds = ids.ToArray() }));
        }

        /// <summary>
        /// Call when the player taps <paramref name="notification"/>. Performs its action when it has one,
        /// as <see cref="Almedia.PerformAction"/> does, and records the tap. Returns true when the action
        /// started.
        /// </summary>
        protected bool PerformNotificationAction(AlmediaNotification notification)
        {
            if (notification == null)
            {
                AlmediaLog.Warning("PerformNotificationAction was called with a null notification. Ignoring this call.");
                return false;
            }
            return AlmediaUIManager.TapNotification(notification);
        }

        internal void Deliver(List<AlmediaNotification> notifications)
        {
            var fresh = new List<AlmediaNotification>(notifications.Count);
            foreach (var notification in notifications)
            {
                if (IsReplay(notification))
                {
                    AlmediaLog.Debug($"Dropping replayed notification '{notification.Id}'");
                    continue;
                }
                fresh.Add(notification);
            }
            if (fresh.Count == 0) return;

            try
            {
                ShowNotifications(fresh);
            }
            catch (Exception e)
            {
                AlmediaLog.Error($"{GetType().Name}.ShowNotifications failed: {e.GetType().Name}: {e.Message}");
            }
        }

        private bool IsReplay(AlmediaNotification notification)
        {
            if (string.IsNullOrEmpty(notification.Id)) return false;
            if (!_seenIds.Add(notification.Id)) return true;

            _seenOrder.Enqueue(notification.Id);
            if (_seenOrder.Count > RememberedIds) _seenIds.Remove(_seenOrder.Dequeue());
            return false;
        }
    }
}
