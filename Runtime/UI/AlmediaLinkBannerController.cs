using System;
using System.Collections.Generic;
using UnityEngine;

namespace AlmediaSDK
{
    /// <summary>
    /// The component that shows the Link button's banner messages at the top of the screen. The SDK
    /// instantiates the prefab assigned to Almedia > Settings > Default UI Prefabs > Link Banner when the
    /// first banner arrives, keeps it across scenes and calls <see cref="ShowButtonNotifications"/> with every
    /// batch. Derive from it for your own banner: implement <see cref="ShowButtonNotifications"/>, call
    /// <see cref="TrackButtonNotificationShown"/> when a message becomes visible and
    /// <see cref="PerformButtonNotificationAction"/> when the player taps one.
    /// </summary>
    public abstract class AlmediaLinkBannerController : MonoBehaviour
    {
        /// <summary>
        /// Receives every batch of banner messages the SDK delivers, oldest first. A message the SDK already
        /// delivered is left out. Show them one at a time, queue them or drop them as the game sees fit.
        /// </summary>
        protected abstract void ShowButtonNotifications(IReadOnlyList<AlmediaButtonNotification> notifications);

        /// <summary>Call when <paramref name="notification"/> becomes visible to the player.</summary>
        protected void TrackButtonNotificationShown(AlmediaButtonNotification notification)
        {
            if (notification == null)
            {
                AlmediaLog.Warning("TrackButtonNotificationShown was called with a null notification. Ignoring this call.");
                return;
            }
            Almedia.TrackButtonNotificationShown(notification.Id);
        }

        /// <summary>
        /// Call when the player taps <paramref name="notification"/>. Performs its action, as
        /// <see cref="Almedia.PerformAction(AlmediaButtonNotification)"/> does. Returns false when nothing was sent,
        /// as before the SDK is ready.
        /// </summary>
        protected bool PerformButtonNotificationAction(AlmediaButtonNotification notification)
        {
            if (notification == null)
            {
                AlmediaLog.Warning("PerformButtonNotificationAction was called with a null notification. Ignoring this call.");
                return false;
            }
            return Almedia.PerformButtonNotificationActionCore(notification, null);
        }

        internal void Deliver(List<AlmediaButtonNotification> notifications)
        {
            if (notifications == null || notifications.Count == 0) return;
            try
            {
                ShowButtonNotifications(notifications);
            }
            catch (Exception e)
            {
                AlmediaLog.Error($"{GetType().Name}.ShowButtonNotifications failed: {e.GetType().Name}: {e.Message}");
            }
        }
    }
}
