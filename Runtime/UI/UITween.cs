using System;
using System.Collections;
using UnityEngine;

namespace AlmediaSDK.UI
{
    /// <summary>One inspector block per motion: how long it takes and how it eases.</summary>
    [Serializable]
    internal class UIMotion
    {
        [Min(0f)] public float Duration;
        public AnimationCurve Curve;

        public UIMotion(float duration, AnimationCurve curve)
        {
            Duration = duration;
            Curve = curve;
        }

        internal float Evaluate(float t) => Curve == null || Curve.length == 0 ? t : Curve.Evaluate(t);
    }

    internal static class UITween
    {
        internal static AnimationCurve EaseOut() => new AnimationCurve(new Keyframe(0f, 0f, 0f, 2.5f), new Keyframe(1f, 1f, 0f, 0f));

        internal static AnimationCurve EaseIn() => new AnimationCurve(new Keyframe(0f, 0f, 0f, 0f), new Keyframe(1f, 1f, 2.5f, 0f));

        internal static AnimationCurve EaseInOut() => AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

        internal static AnimationCurve Overshoot()
            => new AnimationCurve(new Keyframe(0f, 0f, 0f, 3f), new Keyframe(0.6f, 1.12f, 0f, 0f), new Keyframe(1f, 1f, 0f, 0f));

        internal static AnimationCurve Linear() => AnimationCurve.Linear(0f, 0f, 1f, 1f);

        /// <summary>The CSS <c>cubic-bezier(x1, y1, x2, y2)</c> timing function. <paramref name="x1"/> and <paramref name="x2"/> lie in [0, 1].</summary>
        internal static AnimationCurve CubicBezier(float x1, float y1, float x2, float y2)
        {
            float outWeight = Mathf.Max(x1, 1e-4f);
            float inWeight = Mathf.Max(1f - x2, 1e-4f);
            var start = new Keyframe(0f, 0f, 0f, y1 / outWeight, 0f, outWeight) { weightedMode = WeightedMode.Out };
            var end = new Keyframe(1f, 1f, (1f - y2) / inWeight, 0f, inWeight, 0f) { weightedMode = WeightedMode.In };
            return new AnimationCurve(start, end);
        }

        /// <summary>
        /// Calls <paramref name="apply"/> with the eased progress every frame on unscaled time, and with the
        /// end value last. A zero duration applies the end value at once.
        /// </summary>
        internal static IEnumerator Run(UIMotion motion, Action<float> apply)
        {
            float duration = motion != null ? motion.Duration : 0f;
            if (duration > 0f)
            {
                float start = Time.realtimeSinceStartup;
                float elapsed = 0f;
                while (elapsed < duration)
                {
                    apply(motion.Evaluate(elapsed / duration));
                    yield return null;
                    elapsed = Time.realtimeSinceStartup - start;
                }
            }
            apply(motion != null ? motion.Evaluate(1f) : 1f);
        }

        internal static IEnumerator Wait(float seconds)
        {
            if (seconds > 0f) yield return new WaitForSecondsRealtime(seconds);
        }
    }
}
