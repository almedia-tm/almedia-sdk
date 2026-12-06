using UnityEngine;
using UnityEngine.UI;

namespace AlmediaSDK.UI
{
    /// <summary>
    /// Turns the rays drawn by the LinkRays material on the Image it sits on. Tune the material asset
    /// assigned to the Image; at runtime this component animates a copy of it and leaves the asset untouched.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Image))]
    public class LinkRaysView : MonoBehaviour
    {
        private const string ShaderName = "AlmediaLinkSDK/UI/LinkRays";
        private static readonly int RotationId = Shader.PropertyToID("_Rotation");

        [Tooltip("Degrees per second. Negative turns clockwise.")]
        [SerializeField] private float _degreesPerSecond = 40f;

        private Image _image;
        private Material _source;
        private Material _material;
        private float _angle;
        private bool _warned;

        /// <summary>Whether the rays turn. Off holds them at the current angle.</summary>
        internal bool Rotating { get; set; }

        internal float Angle => _angle;

        private void Awake()
        {
            _image = GetComponent<Image>();
        }

        private void OnEnable()
        {
            EnsureMaterial();
        }

        private void OnDisable()
        {
            ReleaseMaterial();
        }

        private void Update()
        {
            if (!Rotating || _material == null) return;
            _angle = Mathf.Repeat(_angle + _degreesPerSecond * Mathf.Deg2Rad * Time.unscaledDeltaTime, Mathf.PI * 2f);
            // Under a Mask the rendered material is a stencil copy of _material.
            _image.materialForRendering.SetFloat(RotationId, _angle);
        }

        private void EnsureMaterial()
        {
            if (_material != null) return;

            var source = _image.material;
            if (source == null || !source.HasProperty(RotationId))
            {
                if (!_warned)
                {
                    _warned = true;
                    AlmediaLog.Warning($"LinkRays: assign a material using the {ShaderName} shader to the Image on {name}.");
                }
                return;
            }

            _source = source;
            _material = new Material(source) { hideFlags = HideFlags.HideAndDontSave };
            _material.SetFloat(RotationId, _angle);
            _image.material = _material;
        }

        private void ReleaseMaterial()
        {
            if (_material == null) return;
            if (_image != null && _image.material == _material) _image.material = _source;
            Destroy(_material);
            _material = null;
            _source = null;
        }
    }
}
