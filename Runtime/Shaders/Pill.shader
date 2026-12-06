Shader "AlmediaLinkSDK/UI/Pill"
{
    // Drawn through PillImage, which sets _Size (rect width, height, quad margin) and _TailSide (1 right,
    // -1 left), and grows the quad by the margin and, on the tail side, by the tail length. Every distance
    // is in RectTransform units. Output is premultiplied, as UI/Default.
    // The tail is a triangle on the _TailSide edge. Its base lies on the edge, centred _Tail.w above the
    // middle; its sharp tip stands _Tail.y outside; _Tail.z rounds the tip.
    // A stroke fade (x angle in CSS degrees, y and z positions on the CSS gradient line of the rect) scales
    // the stroke colour's alpha from 1 at y to 0 at z. y == z disables the fade. Stroke 2 draws under stroke 1.
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _Radius ("Corner radius (0 = pill)", Float) = 0
        _TopColor ("Fill top", Color) = (1,1,1,1)
        _BottomColor ("Fill bottom", Color) = (1,1,1,1)
        _StrokeWidth ("Stroke width", Float) = 0
        [Enum(Outside, 0, Center, 1, Inside, 2)] _StrokeAlign ("Stroke position", Float) = 0
        _StrokeColor ("Stroke colour", Color) = (1,1,1,1)
        _StrokeFade ("Stroke fade: angle, full at, gone at", Vector) = (0,0,0,0)
        _Stroke2Color ("Stroke 2 colour", Color) = (0,0,0,0)
        _Stroke2Fade ("Stroke 2 fade: angle, full at, gone at", Vector) = (0,0,0,0)
        _InnerShadow ("Inner shadow: X, Y (down), Blur, Spread", Vector) = (0,0,0,0)
        _InnerShadowColor ("Inner shadow colour", Color) = (0,0,0,0)
        _Shadow1 ("Shadow 1: X, Y (down), Blur, Spread", Vector) = (0,0,0,0)
        _Shadow1Color ("Shadow 1 colour", Color) = (0,0,0,0)
        _Shadow2 ("Shadow 2: X, Y (down), Blur, Spread", Vector) = (0,0,0,0)
        _Shadow2Color ("Shadow 2 colour", Color) = (0,0,0,0)
        _Tail ("Tail: base width, length (0 = off), tip radius, offset (up)", Vector) = (0,0,0,0)
        [HideInInspector] _Size ("Rect width, height, quad margin", Vector) = (0,0,0,0)
        [HideInInspector] _TailSide ("Tail side", Float) = 1

        [HideInInspector] _StencilComp ("Stencil Comparison", Float) = 8
        [HideInInspector] _Stencil ("Stencil ID", Float) = 0
        [HideInInspector] _StencilOp ("Stencil Operation", Float) = 0
        [HideInInspector] _StencilWriteMask ("Stencil Write Mask", Float) = 255
        [HideInInspector] _StencilReadMask ("Stencil Read Mask", Float) = 255
        [HideInInspector] _ColorMask ("Color Mask", Float) = 15
        [HideInInspector] [Toggle(UNITY_UI_ALPHACLIP)] _UseUIAlphaClip ("Use Alpha Clip", Float) = 0
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent"
               "PreviewType"="Plane" "CanUseSpriteAtlas"="True" }

        Stencil { Ref [_Stencil] Comp [_StencilComp] Pass [_StencilOp]
                  ReadMask [_StencilReadMask] WriteMask [_StencilWriteMask] }

        Cull Off  Lighting Off  ZWrite Off  ZTest [unity_GUIZTestMode]
        ColorMask [_ColorMask]
        Blend One OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP

            #include "UnityCG.cginc"
            #include "UnityUI.cginc"

            struct appdata {
                float4 vertex : POSITION; float4 color : COLOR;
                float2 uv : TEXCOORD0;    UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct v2f {
                float4 vertex : SV_POSITION; fixed4 color : COLOR;
                float2 uv : TEXCOORD0;       float4 worldPosition : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            fixed4 _Color; float4 _ClipRect;
            float _Radius, _StrokeWidth, _StrokeAlign;
            fixed4 _TopColor, _BottomColor, _StrokeColor, _Stroke2Color, _InnerShadowColor, _Shadow1Color, _Shadow2Color;
            float4 _StrokeFade, _Stroke2Fade, _InnerShadow, _Shadow1, _Shadow2, _Size, _Tail;
            float _TailSide;

            float sdRoundedBox(float2 p, float2 b, float r) {
                float2 q = abs(p) - b + r;
                return min(max(q.x, q.y), 0.0) + length(max(q, 0.0)) - r;
            }

            // Requires _Tail.x > 0 and _Tail.y > 0.
            float sdTail(float2 p, float2 halfSize, float radius) {
                float x = _TailSide * p.x;
                float2 sc = normalize(float2(_Tail.x * 0.5, _Tail.y));
                float r = max(_Tail.z, 0.0);
                float2 q = float2(abs(p.y - _Tail.w), halfSize.x + _Tail.y - r / sc.x - x);
                float wedge = (dot(q, sc) < 0.0 ? length(q) : q.x * sc.y - q.y * sc.x) - r;
                return max(wedge, sdRoundedBox(float2(min(x, 0.0), p.y), halfSize, radius));
            }

            float sdShape(float2 p, float2 halfSize, float radius, float grow) {
                float d = sdRoundedBox(p, max(halfSize + grow, 0.0), max(radius + grow, 0.0));
                UNITY_BRANCH
                if (_Tail.x > 0.0 && _Tail.y > 0.0) d = min(d, sdTail(p, halfSize, radius) - grow);
                return d;
            }

            float4 layer(fixed4 c, float coverage) {
                float a = c.a * coverage;
                return float4(c.rgb * a, a);
            }

            float4 over(float4 dst, float4 src) {
                return src + dst * (1.0 - src.a);
            }

            float edge(float d, float aa) {
                return smoothstep(-aa, aa, d);
            }

            float fade(float2 p, float2 halfSize, float4 f) {
                float amount = 1.0;
                UNITY_BRANCH
                if (f.y != f.z) {
                    float s, c;
                    sincos(radians(f.x), s, c);
                    float t = dot(p, float2(s, c)) / (2.0 * (abs(halfSize.x * s) + abs(halfSize.y * c))) + 0.5;
                    amount = saturate((t - f.z) / (f.y - f.z));
                }
                return amount;
            }

            float4 dropShadow(float2 p, float2 halfSize, float radius, float grow, float4 s, fixed4 c, float aa) {
                float d = sdShape(p - float2(s.x, -s.y), halfSize, radius, grow + s.w);
                return layer(c, 1.0 - edge(d, max(s.z, aa)));
            }

            float4 innerShadow(float2 p, float2 halfSize, float radius, float grow, float4 s, fixed4 c, float aa) {
                float d = sdShape(p - float2(s.x, -s.y), halfSize, radius, grow - s.w);
                return layer(c, edge(d, max(s.z, aa)));
            }

            v2f vert(appdata v) {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.worldPosition = v.vertex;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv; o.color = v.color * _Color;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target {
                if (_Size.z <= 0.0) return fixed4(1.0, 0.0, 1.0, 1.0) * i.color.a;
                if (_Size.x <= 0.0 || _Size.y <= 0.0) return fixed4(0.0, 0.0, 0.0, 0.0);

                float2 halfSize = _Size.xy * 0.5;
                float2 p = (i.uv - 0.5) * (_Size.xy + 2.0 * _Size.z);
                float maxRadius = min(halfSize.x, halfSize.y);
                float radius = _Radius > 0.0 ? min(_Radius, maxRadius) : maxRadius;

                float d = sdShape(p, halfSize, radius, 0.0);
                float aa = fwidth(d);

                float strokeIn = saturate(_StrokeAlign * 0.5) * max(_StrokeWidth, 0.0);
                float strokeOut = max(_StrokeWidth, 0.0) - strokeIn;
                float4 fill = layer(lerp(_BottomColor, _TopColor, saturate(p.y / _Size.y + 0.5)), 1.0);

                float4 c = fill;
                UNITY_BRANCH
                if (_StrokeWidth > 0.0) {
                    float4 stroke = layer(_StrokeColor, fade(p, halfSize, _StrokeFade));
                    UNITY_BRANCH
                    if (_Stroke2Color.a > 0.0)
                        stroke = over(layer(_Stroke2Color, fade(p, halfSize, _Stroke2Fade)), stroke);
                    if (strokeIn > 0.0) c = lerp(c, over(fill, stroke), edge(d + strokeIn, aa));
                    if (strokeOut > 0.0) c = lerp(c, stroke, edge(d, aa));
                }
                UNITY_BRANCH
                if (_InnerShadowColor.a > 0.0)
                    c = over(c, innerShadow(p, halfSize, radius, strokeOut, _InnerShadow, _InnerShadowColor, aa));
                c *= 1.0 - edge(d - strokeOut, aa);

                float4 shadows = 0.0;
                UNITY_BRANCH
                if (_Shadow2Color.a > 0.0)
                    shadows = dropShadow(p, halfSize, radius, strokeOut, _Shadow2, _Shadow2Color, aa);
                UNITY_BRANCH
                if (_Shadow1Color.a > 0.0)
                    shadows = over(shadows, dropShadow(p, halfSize, radius, strokeOut, _Shadow1, _Shadow1Color, aa));
                c = over(shadows, c);

                c *= i.color.a * float4(i.color.rgb, 1.0);

                #ifdef UNITY_UI_CLIP_RECT
                    c *= UnityGet2DClipping(i.worldPosition.xy, _ClipRect);
                #endif
                #ifdef UNITY_UI_ALPHACLIP
                    clip(c.a - 0.001);
                #endif
                return c;
            }
            ENDCG
        }
    }

    CustomEditor "AlmediaSDK.Editor.PillShaderGUI"
}
