using UnityEngine;
using UnityEngine.UI;

namespace AlmediaSDK.UI
{
    /// <summary>
    /// Replaces the alpha of the Graphic's color in a Linear color space project. The Graphic's own
    /// color holds the alpha for a Gamma one.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Graphic))]
    internal sealed class LinearSpaceAlpha : MonoBehaviour
    {
        [Range(0f, 1f)]
        [SerializeField] private float _alpha = 1f;

        private void Awake()
        {
            if (QualitySettings.activeColorSpace != ColorSpace.Linear) return;

            var graphic = GetComponent<Graphic>();
            var color = graphic.color;
            color.a = _alpha;
            graphic.color = color;
        }
    }
}
