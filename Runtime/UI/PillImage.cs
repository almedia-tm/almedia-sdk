using UnityEngine;
using UnityEngine.UI;

namespace AlmediaSDK.UI
{
    /// <summary>
    /// Renders the Image it sits on with an AlmediaLinkSDK/UI/Pill material: a rounded box with a fill
    /// gradient, a stroke, shadows and an optional tail, sized from the RectTransform. The quad grows by the shadow margin and by the tail; the RectTransform, the layout
    /// and the raycast area stay the body.
    /// Assign the material to the Image and tune the asset: this component renders a per-instance copy that
    /// carries the size.
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Image))]
    public class PillImage : BaseMeshEffect, IMaterialModifier
    {
        internal const string ShaderName = "AlmediaLinkSDK/UI/Pill";
        private const float AntialiasMargin = 2f;

        private static readonly int SizeId = Shader.PropertyToID("_Size");
        private static readonly int StrokeWidthId = Shader.PropertyToID("_StrokeWidth");
        private static readonly int Shadow1Id = Shader.PropertyToID("_Shadow1");
        private static readonly int Shadow1ColorId = Shader.PropertyToID("_Shadow1Color");
        private static readonly int Shadow2Id = Shader.PropertyToID("_Shadow2");
        private static readonly int Shadow2ColorId = Shader.PropertyToID("_Shadow2Color");
        private static readonly int TailId = Shader.PropertyToID("_Tail");
        private static readonly int TailSideId = Shader.PropertyToID("_TailSide");


        [Tooltip("Draws the tail of the material on the left edge. Off draws it on the right edge.")]
        [SerializeField] private bool _tailOnLeft;

        private Material _source;
        private Material _copy;
        private float _meshMargin = -1f;
        private float _meshTail = -1f;
        private bool _warned;

        internal bool TailOnLeft
        {
            get => _tailOnLeft;
            set
            {
                if (_tailOnLeft == value) return;
                _tailOnLeft = value;
                if (graphic == null) return;
                graphic.SetVerticesDirty();
                graphic.SetMaterialDirty();
            }
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            if (graphic != null) graphic.SetMaterialDirty();
#if UNITY_EDITOR
            if (!Application.isPlaying) UnityEditor.EditorApplication.update += EditorSync;
#endif
        }

        protected override void OnDisable()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.update -= EditorSync;
#endif
            Release();
            if (graphic != null) graphic.SetMaterialDirty();
            base.OnDisable();
        }

        protected override void OnDestroy()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.update -= EditorSync;
#endif
            Release();
            base.OnDestroy();
        }

        protected override void OnRectTransformDimensionsChange()
        {
            base.OnRectTransformDimensionsChange();
            if (IsActive() && graphic != null) graphic.SetMaterialDirty();
        }

        public override void ModifyMesh(VertexHelper vh)
        {
            if (!IsActive()) return;
            var style = graphic.material;
            if (!IsPill(style)) return;

            var rect = graphic.rectTransform.rect;
            float margin = Margin(style);
            float tail = TailLength(style);
            _meshMargin = margin;
            _meshTail = tail;
            Color32 color = graphic.color;

            // The shader maps uv 0..1 onto the rect grown by the margin.
            float span = rect.width + 2f * margin;
            float xMin = rect.xMin - margin - (_tailOnLeft ? tail : 0f);
            float xMax = rect.xMax + margin + (_tailOnLeft ? 0f : tail);
            float uMin = _tailOnLeft ? -tail / span : 0f;
            float uMax = _tailOnLeft ? 1f : 1f + tail / span;

            vh.Clear();
            vh.AddVert(new Vector3(xMin, rect.yMin - margin), color, new Vector2(uMin, 0f));
            vh.AddVert(new Vector3(xMin, rect.yMax + margin), color, new Vector2(uMin, 1f));
            vh.AddVert(new Vector3(xMax, rect.yMax + margin), color, new Vector2(uMax, 1f));
            vh.AddVert(new Vector3(xMax, rect.yMin - margin), color, new Vector2(uMax, 0f));
            vh.AddTriangle(0, 1, 2);
            vh.AddTriangle(2, 3, 0);
        }

        public Material GetModifiedMaterial(Material baseMaterial)
        {
            if (!IsActive() || !IsPill(baseMaterial))
            {
                Release();
                return baseMaterial;
            }

            if (_copy == null || _source != baseMaterial)
            {
                Release();
                _source = baseMaterial;
                _copy = new Material(baseMaterial) { hideFlags = HideFlags.HideAndDontSave };
            }

            ApplySize();
            return _copy;
        }

        private void ApplySize()
        {
            var rect = graphic.rectTransform.rect;
            _copy.SetVector(SizeId, new Vector4(rect.width, rect.height, Margin(_source), 0f));
            _copy.SetFloat(TailSideId, _tailOnLeft ? -1f : 1f);
        }

        private static float TailLength(Material style)
        {
            if (!style.HasProperty(TailId)) return 0f;
            Vector4 tail = style.GetVector(TailId);
            return tail.x > 0f && tail.y > 0f ? tail.y : 0f;
        }

        private static float Margin(Material style)
        {
            float reach = Mathf.Max(Reach(style, Shadow1Id, Shadow1ColorId), Reach(style, Shadow2Id, Shadow2ColorId));
            return Mathf.Max(0f, style.GetFloat(StrokeWidthId)) + reach + AntialiasMargin;
        }

        private static float Reach(Material style, int shadowId, int colorId)
        {
            if (style.GetColor(colorId).a <= 0f) return 0f;
            Vector4 s = style.GetVector(shadowId);
            return Mathf.Max(Mathf.Abs(s.x), Mathf.Abs(s.y)) + Mathf.Max(0f, s.z) + Mathf.Max(0f, s.w);
        }

        private bool IsPill(Material material)
        {
            if (material != null && material.HasProperty(SizeId)) return true;
            if (!_warned && Application.isPlaying)
            {
                _warned = true;
                AlmediaLog.Warning($"PillImage: assign a material using the {ShaderName} shader to the Image on {name}.");
            }
            return false;
        }

        private void Release()
        {
            _source = null;
            if (_copy == null) return;
            if (Application.isPlaying) Destroy(_copy);
            else DestroyImmediate(_copy);
            _copy = null;
        }

#if UNITY_EDITOR
        protected override void OnValidate()
        {
            base.OnValidate();
            if (graphic != null) graphic.SetMaterialDirty();
        }

        private void EditorSync()
        {
            if (this == null || _copy == null || _source == null || graphic == null) return;
            _copy.CopyPropertiesFromMaterial(_source);
            ApplySize();
            if (!Mathf.Approximately(_meshMargin, Margin(_source)) || !Mathf.Approximately(_meshTail, TailLength(_source)))
                graphic.SetVerticesDirty();
        }
#endif
    }
}
