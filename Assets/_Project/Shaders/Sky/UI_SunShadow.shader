// The shadow a sprite throws on the ground: the same sprite, flattened, turned over and leaning away from the sun.
// The image stands exactly where the sprite stands (SkyShadow writes how high each corner is into the second UV).
Shader "TrainIdle/UI/Sun Shadow"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _Base ("Height of the ground (px)", Float) = 30

        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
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
        Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha // a shadow must not make the ground under it see-through on the desktop
        ColorMask [_ColorMask]

        Pass
        {
            Name "Default"
        CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT

            #include "UnityCG.cginc"
            #include "UnityUI.cginc"
            #include "TrainIdleSky.cginc"

            struct appdata_t
            {
                float4 vertex   : POSITION;
                float4 color    : COLOR;
                float2 texcoord : TEXCOORD0;
                float2 high     : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 vertex   : SV_POSITION;
                float4 color    : COLOR;
                float2 texcoord : TEXCOORD0;
                float4 worldPosition : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Texture2D _MainTex;
            SamplerState sampler_point_clamp;
            float4 _MainTex_TexelSize;
            float4 _Color;
            float4 _ClipRect;
            float _Base;
            float4 _TIShadow;      // x lean, y length, z how dark
            float4 _TIShadowColor;

            v2f vert(appdata_t v)
            {
                v2f OUT;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);
                float3 at = mul(unity_ObjectToWorld, v.vertex).xyz;
                float4 px = mul(_TIWorldToPx, float4(at, 1.0));
                px.x += v.high.x * _TIShadow.x;
                px.y = _Base - v.high.x * _TIShadow.y;
                float4 world = mul(_TIPxToWorld, px);
                OUT.worldPosition = mul(unity_WorldToObject, float4(world.xyz, 1.0));
                OUT.vertex = mul(UNITY_MATRIX_VP, float4(world.xyz, 1.0));
                OUT.texcoord = v.texcoord;
                OUT.color = v.color * _Color;
                return OUT;
            }

            float4 frag(v2f IN) : SV_Target
            {
                float a = _MainTex.SampleLevel(sampler_point_clamp, IN.texcoord, 0).a;
                clip(a - 0.9);
                a = _TIShadowColor.a * IN.color.a;
                #ifdef UNITY_UI_CLIP_RECT
                a *= UnityGet2DClipping(IN.worldPosition.xy, _ClipRect);
                #endif
                return float4(TI_Out(_TIShadowColor.rgb), a);
            }
        ENDCG
        }
    }
}
