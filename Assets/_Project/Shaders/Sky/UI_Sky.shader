// The sky, the glow of the sun over the hills, the weather behind and in front of the train, and the locomotive's lamp:
// five pictures by one shader (SkyView makes a material for each). All but the lamp are painted into a small texture with
// one texel per art pixel, which the strip then shows enlarged: the same picture, whatever the screen's resolution.
Shader "TrainIdle/UI/Sky"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _RailY ("Height of the rails (px)", Float) = 30
        _BeamAt ("The lamp (px)", Vector) = (0,0,0,0)
        _Paint ("Part of the world in the texture (px)", Vector) = (0,0,1,1)
        _From ("", Float) = 1
        _Onto ("", Float) = 0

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
        Blend [_From] [_Onto], One [_Onto] // the lamp must not make the picture under it see-through on the desktop
        ColorMask [_ColorMask]

        Pass
        {
            Name "Default"
        CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _PART_SKY _PART_VEIL _PART_FAR _PART_NEAR _PART_BEAM

            #include "UnityCG.cginc"
            #include "UnityUI.cginc"
            #include "TrainIdleSky.cginc"

            struct appdata_t
            {
                float4 vertex   : POSITION;
                float4 color    : COLOR;
                float2 texcoord : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 vertex   : SV_POSITION;
                float4 color    : COLOR;
                float4 worldPosition : TEXCOORD0;
                float2 px       : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            float4 _Color;
            float4 _ClipRect;
            float _RailY;
            float4 _BeamAt;
            float4 _Paint;

            v2f vert(appdata_t v)
            {
                v2f OUT;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);
                OUT.worldPosition = v.vertex;
                OUT.vertex = UnityObjectToClipPos(v.vertex);
                #if defined(_PART_BEAM)
                OUT.px = mul(_TIWorldToPx, float4(mul(unity_ObjectToWorld, v.vertex).xyz, 1.0)).xy;
                OUT.color = v.color * _Color;
                #else
                OUT.px = _Paint.xy + v.texcoord * _Paint.zw;
                OUT.color = 1.0;
                #endif
                return OUT;
            }

            float4 frag(v2f IN) : SV_Target
            {
                float2 px = floor(IN.px) + 0.5;
                float4 c;
                #if defined(_PART_VEIL)
                c = TI_SunVeil(px);
                #elif defined(_PART_FAR)
                c = TI_WeatherFar(px);
                #elif defined(_PART_NEAR)
                c = TI_WeatherNear(px, _RailY);
                #elif defined(_PART_BEAM)
                c = TI_Beam(px - _BeamAt.xy);
                #else
                c = float4(max(TI_Sky(px), 0.012), 1.0); // never pure black: that is see-through on the desktop
                #endif
                c.a *= IN.color.a;
                #ifdef UNITY_UI_CLIP_RECT
                c.a *= UnityGet2DClipping(IN.worldPosition.xy, _ClipRect);
                #endif
                #if defined(_PART_BEAM)
                clip(c.a - 0.002);
                #endif
                return float4(TI_Out(c.rgb), c.a);
            }
        ENDCG
        }
    }
}
