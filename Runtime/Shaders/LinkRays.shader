Shader "AlmediaLinkSDK/UI/LinkRays"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _Rotation ("Rotation (radians)", Float) = 0
        _RayCount ("Ray count", Float) = 12
        _RayWidth ("Ray width (degrees)", Range(0.5, 30)) = 9
        _RayStrength ("Ray strength", Range(0, 1)) = 0.9
        _Inner ("Fade start radius", Range(0, 1)) = 0.3
        _Outer ("Ray length", Range(0, 1)) = 0.99
        _TipAlpha ("Alpha at the tip", Range(0, 1)) = 0
        _FadePower ("Fade curve (1 = linear)", Range(0.25, 4)) = 1
        _EdgeSoftness ("Edge softness", Range(0, 0.2)) = 0
        _HaloColor ("Halo colour", Color) = (0.24, 0.96, 0.63, 1)
        _HaloStrength ("Halo strength", Range(0, 1)) = 0.5
        _HaloTightness ("Halo tightness", Range(1, 32)) = 8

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
        Blend SrcAlpha OneMinusSrcAlpha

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

            sampler2D _MainTex; fixed4 _Color, _HaloColor;
            float4 _ClipRect;
            float _Rotation, _RayCount, _RayWidth, _RayStrength;
            float _Inner, _Outer, _TipAlpha, _FadePower, _EdgeSoftness, _HaloStrength, _HaloTightness;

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
                float2 p = i.uv - 0.5;
                // The quad edge is r = 1. A ray is a wedge _RayWidth wide with its tip at the centre and a
                // flat end _Outer along its axis.
                float r = length(p) * 2.0;
                float a = atan2(p.y, p.x) + _Rotation;

                float sector = 6.28318530718 / max(_RayCount, 1.0);
                float off = abs(frac(a / sector + 0.5) - 0.5) * sector;
                float side = r * sin(radians(_RayWidth) * 0.5 - off);
                float along = r * cos(off);
                float soft = max(fwidth(p.x), fwidth(p.y)) * 2.0 + _EdgeSoftness;
                float ray = saturate(side / soft + 0.5) * saturate((_Outer - along) / soft + 0.5);
                float toTip = saturate((along - _Inner) / max(_Outer - _Inner, 0.0001));
                float fade = lerp(_TipAlpha, 1.0, pow(1.0 - toTip, _FadePower));
                float halo = exp(-r * r * _HaloTightness) * _HaloStrength;

                // The rays take the Image colour and lie over the halo.
                fixed4 tint = tex2D(_MainTex, i.uv) * i.color;
                float rayAlpha = saturate(ray * fade * _RayStrength) * tint.a;
                float haloAlpha = saturate(halo) * _HaloColor.a * i.color.a * (1.0 - rayAlpha);
                fixed4 color;
                color.a = rayAlpha + haloAlpha;
                color.rgb = (tint.rgb * rayAlpha + _HaloColor.rgb * haloAlpha) / max(color.a, 0.0001);

                #ifdef UNITY_UI_CLIP_RECT
                    color.a *= UnityGet2DClipping(i.worldPosition.xy, _ClipRect);
                #endif
                #ifdef UNITY_UI_ALPHACLIP
                    clip(color.a - 0.001);
                #endif
                return color;
            }
            ENDCG
        }
    }
}
