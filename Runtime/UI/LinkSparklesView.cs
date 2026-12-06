using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace AlmediaSDK.UI
{
    /// <summary>
    /// Pops stars in and out of the slots placed around the Link button. The template star is cloned once per
    /// star in flight; each clone cycles through the free slots on unscaled time.
    /// </summary>
    [DisallowMultipleComponent]
    public class LinkSparklesView : MonoBehaviour
    {
        [Tooltip("The star to clone. Keep it inactive.")]
        [SerializeField] private Image _star;
        [Tooltip("Where stars appear. A slot's size is the star's size there.")]
        [SerializeField] private RectTransform[] _slots;
        [Tooltip("How many stars are in flight at once.")]
        [Min(1)]
        [SerializeField] private int _count = 2;
        [SerializeField] private UIMotion _pop = new UIMotion(0.2f, UITween.Overshoot());
        [SerializeField] private UIMotion _vanish = new UIMotion(0.15f, UITween.EaseIn());
        [Tooltip("Seconds a star stays, min and max.")]
        [SerializeField] private Vector2 _holdSeconds = new Vector2(0.25f, 0.5f);
        [Tooltip("Seconds before a star appears again, min and max.")]
        [SerializeField] private Vector2 _gapSeconds = new Vector2(0.3f, 1f);
        [Tooltip("Size factor of the slot, min and max.")]
        [SerializeField] private Vector2 _sizeRange = new Vector2(0.7f, 1f);
        [Tooltip("Degrees a star turns while it stays.")]
        [SerializeField] private float _driftDegrees = 20f;
        [Tooltip("How far a star may sit from its slot's centre.")]
        [SerializeField] private float _jitter = 8f;

        private const float TiltDegrees = 15f;

        private readonly List<RectTransform> _clones = new List<RectTransform>();
        private readonly List<Coroutine> _cycles = new List<Coroutine>();
        private readonly List<int> _free = new List<int>();
        private readonly System.Random _random = new System.Random();
        private bool[] _taken;
        private bool _playing;
        private bool _animate;
        private bool _running;

        /// <summary>Shows the stars: popping when <paramref name="animate"/>, else still in the first slots.</summary>
        internal void Play(bool animate)
        {
            if (_running && _animate == animate) return;
            StopCycles();
            _playing = _star != null && _slots != null && _slots.Length > 0;
            _animate = animate;
            if (!_playing)
            {
                gameObject.SetActive(false);
                return;
            }
            gameObject.SetActive(true);
            if (isActiveAndEnabled) StartCycles();
        }

        internal void Stop()
        {
            _playing = false;
            StopCycles();
            gameObject.SetActive(false);
        }

        private void OnEnable()
        {
            if (_playing) StartCycles();
        }

        private void OnDisable()
        {
            StopCycles();
        }

        private void StartCycles()
        {
            if (_running) return;
            _running = true;
            EnsureClones();
            _taken = new bool[_slots.Length];
            for (int i = 0; i < _clones.Count; i++)
            {
                if (_animate) _cycles.Add(StartCoroutine(Cycle(i)));
                else Park(i);
            }
        }

        private void StopCycles()
        {
            if (!_running) return;
            _running = false;
            foreach (var cycle in _cycles)
                if (cycle != null) StopCoroutine(cycle);
            _cycles.Clear();
            foreach (var clone in _clones)
                if (clone != null) clone.gameObject.SetActive(false);
        }

        private void EnsureClones()
        {
            int needed = Mathf.Min(Mathf.Max(1, _count), _slots.Length);
            while (_clones.Count < needed)
            {
                var clone = Instantiate(_star, transform, false);
                clone.name = "Star";
                clone.raycastTarget = false;
                clone.gameObject.SetActive(false);
                _clones.Add(clone.rectTransform);
            }
        }

        private void Park(int index)
        {
            var clone = _clones[index];
            var slot = _slots[index];
            if (slot == null) return;
            Place(clone, slot, 1f, Vector2.zero, 0f);
            clone.localScale = Vector3.one;
            clone.gameObject.SetActive(true);
        }

        private IEnumerator Cycle(int index)
        {
            var clone = _clones[index];
            int last = -1;
            yield return UITween.Wait(Between(0f, _gapSeconds.y));
            while (true)
            {
                int slot = TakeSlot(last);
                if (slot < 0)
                {
                    yield return null;
                    continue;
                }

                Place(clone, _slots[slot], Between(_sizeRange.x, _sizeRange.y), InsideUnitCircle() * _jitter,
                    Between(-TiltDegrees, TiltDegrees));
                clone.localScale = Vector3.zero;
                clone.gameObject.SetActive(true);
                yield return UITween.Run(_pop, t => clone.localScale = Vector3.one * t);

                float hold = Between(_holdSeconds.x, _holdSeconds.y);
                float from = clone.localEulerAngles.z;
                float to = from + (_random.NextDouble() < 0.5 ? -_driftDegrees : _driftDegrees);
                float start = Time.realtimeSinceStartup;
                float elapsed = 0f;
                while (elapsed < hold)
                {
                    clone.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(from, to, elapsed / hold));
                    yield return null;
                    elapsed = Time.realtimeSinceStartup - start;
                }

                yield return UITween.Run(_vanish, t => clone.localScale = Vector3.one * (1f - t));
                clone.gameObject.SetActive(false);
                _taken[slot] = false;
                last = slot;
                yield return UITween.Wait(Between(_gapSeconds.x, _gapSeconds.y));
            }
        }

        private int TakeSlot(int last)
        {
            _free.Clear();
            for (int i = 0; i < _slots.Length; i++)
                if (!_taken[i] && _slots[i] != null && i != last) _free.Add(i);
            if (_free.Count == 0 && last >= 0 && !_taken[last] && _slots[last] != null) _free.Add(last);
            if (_free.Count == 0) return -1;

            int slot = _free[_random.Next(_free.Count)];
            _taken[slot] = true;
            return slot;
        }

        // The host's UnityEngine.Random state stays untouched.
        private float Between(float min, float max) => min + (float)_random.NextDouble() * (max - min);

        private Vector2 InsideUnitCircle()
        {
            float angle = Between(0f, 2f * Mathf.PI);
            float radius = Mathf.Sqrt((float)_random.NextDouble());
            return new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
        }

        private static void Place(RectTransform clone, RectTransform slot, float size, Vector2 offset, float tilt)
        {
            clone.SetParent(slot, false);
            clone.anchorMin = clone.anchorMax = clone.pivot = new Vector2(0.5f, 0.5f);
            clone.anchoredPosition = offset;
            clone.sizeDelta = slot.sizeDelta * size;
            clone.localRotation = Quaternion.Euler(0f, 0f, tilt);
        }
    }
}
