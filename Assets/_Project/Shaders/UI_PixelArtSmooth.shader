// Pixel art that moves smoothly: texels stay sharp, but the one-screen-pixel border between two texels is blended,
// so a sprite at a fractional position glides instead of jumping a whole pixel at a time ("sharp bilinear").
// Used by the parallax strip layers (ParallaxBackgroundView) and the strip's ground. Works with point-filtered
// sprites (the shader samples with its own linear sampler).
Shader "TrainIdle/UI/Pixel Art Smooth"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _Sharpness ("Edge sharpness (1 = one screen pixel)", Range(0.5, 4)) = 1

        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
        [Toggle(UNITY_UI_ALPHACLIP)] _UseUIAlphaClip ("Use Alpha Clip", Float) = 0
    }

    SubShader
    {
        Tags
        {
            "Queue"="Transparent"
            "IgnoreProjector"="True"
            "RenderType"="Transparent"
            "PreviewType"="Plane"
            "CanUseSpriteAtlas"="True"
        }

        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }

        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask [_ColorMask]

        Pass
        {
            Name "Default"
        CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5

            #include "UnityCG.cginc"
            #include "UnityUI.cginc"

            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP

            struct appdata_t
            {
                float4 vertex   : POSITION;
                float4 color    : COLOR;
                float2 texcoord : TEXCOORD0;
                float4 edges    : TEXCOORD1; // where the sprite ends on its sheet (PixelEdges), or nothing
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 vertex   : SV_POSITION;
                fixed4 color    : COLOR;
                float2 texcoord : TEXCOORD0;
                float4 worldPosition : TEXCOORD1;
                nointerpolation float4 edges : TEXCOORD2;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Texture2D _MainTex;
            SamplerState sampler_linear_clamp;
            float4 _MainTex_TexelSize;
            fixed4 _Color;
            fixed4 _TextureSampleAdd;
            float4 _ClipRect;
            float _Sharpness;

            v2f vert(appdata_t v)
            {
                v2f OUT;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);
                OUT.worldPosition = v.vertex;
                OUT.vertex = UnityObjectToClipPos(OUT.worldPosition);
                OUT.texcoord = v.texcoord;
                OUT.edges = v.edges;
                OUT.color = v.color * _Color;
                return OUT;
            }

            fixed4 frag(v2f IN) : SV_Target
            {
                // Position in texels; snap to the nearest texel centre except within ~1 screen pixel of a texel border.
                float2 texel = IN.texcoord * _MainTex_TexelSize.zw;
                float2 base = floor(texel - 0.5) + 0.5;
                float2 f = texel - base;
                float2 w = max(fwidth(texel) * _Sharpness, 1e-5);
                f = saturate((f - 0.5) / w + 0.5);
                float2 at = base + f;
                // Never into the sprite next to it on the sheet: that drew thin lines at some screen sizes.
                if (IN.edges.z > IN.edges.x) at = clamp(at, IN.edges.xy * _MainTex_TexelSize.zw + 0.5, IN.edges.zw * _MainTex_TexelSize.zw - 0.5);
                float2 uv = at * _MainTex_TexelSize.xy;

                fixed4 color = (_MainTex.Sample(sampler_linear_clamp, uv) + _TextureSampleAdd) * IN.color;

                #ifdef UNITY_UI_CLIP_RECT
                color.a *= UnityGet2DClipping(IN.worldPosition.xy, _ClipRect);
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
