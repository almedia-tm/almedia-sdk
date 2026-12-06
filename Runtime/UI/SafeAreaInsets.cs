using UnityEngine;

namespace AlmediaSDK.UI
{
    internal static class SafeAreaInsets
    {
        /// <summary>The top inset of the safe area in the canvas units of <paramref name="ui"/>'s canvas, or in pixels without one.</summary>
        internal static float Top(Component ui)
        {
            var safeArea = Screen.safeArea;
            float topInsetPixels = Mathf.Max(0f, Screen.height - (safeArea.y + safeArea.height));
            var canvas = ui.GetComponentInParent<Canvas>();
            return canvas != null ? topInsetPixels / canvas.scaleFactor : topInsetPixels;
        }
    }
}
