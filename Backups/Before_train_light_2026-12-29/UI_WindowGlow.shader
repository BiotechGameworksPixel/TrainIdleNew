// The light of lit windows around them: on the wall, the frame and the platform, and a soft shine in the air. Drawn over one
// car or station by SkyGlow, from the glow map that SkyGlowMaps made of its glass.
Shader "TrainIdle/UI/Window Glow"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _Glow ("Glow map", 2D) = "black" {}
        _SpriteRect ("Sprite on its sheet (px)", Vector) = (0,0,1,1)
        _Size ("Size of the glow map (px), margin", Vector) = (1,1,0,0)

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
        Blend One OneMinusSrcAlpha, Zero One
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
            Texture2D _Glow;
            SamplerState sampler_point_clamp;
            float4 _MainTex_TexelSize;
            float4 _Color;
            float4 _ClipRect;
            float4 _SpriteRect;
            float4 _Size;
            float _TIWindowGlow; // strength

            v2f vert(appdata_t v)
            {
                v2f OUT;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);
                OUT.worldPosition = v.vertex;
                OUT.vertex = UnityObjectToClipPos(v.vertex);
                OUT.texcoord = v.texcoord;
                OUT.color = v.color * _Color;
                return OUT;
            }

            float4 frag(v2f IN) : SV_Target
            {
                // Per pixel of the sprite, so the dots sit still on a car that moves and trembles.
                float2 t = floor(IN.texcoord * _Size.xy) + 0.5;
                float3 g = _Glow.SampleLevel(sampler_point_clamp, t / _Size.xy, 0).xyz;
                float on = TI_WindowsOn() * _TIWindowGlow * IN.color.a;
                clip(on * (g.x + g.y) - 0.002);

                float dots = TI_Bayer(t);
                float close = TI_Steps(1.0 - exp(-g.x * 2.0), 10.0, dots), wide = TI_Steps(1.0 - exp(-g.y * 3.0), 12.0, dots);
                float3 add = 0.0;
                float cover = 0.0;
                if (g.z > 0.5)
                    add = float3(0.0, 0.17, 0.24) * TI_Steps(saturate((g.x - 0.45) * 2.0), 4.0, dots) * min(on, 1.0); // brightest in the middle
                else
                {
                    float2 p = t - _Size.z;
                    if (all(p > 0.0) && all(p < _SpriteRect.zw))
                    {
                        float4 art = _MainTex.SampleLevel(sampler_point_clamp, (p + _SpriteRect.xy) * _MainTex_TexelSize.xy, 0);
                        // Lamplight takes the place of moonlight on the wall.
                        cover = saturate((close * 0.62 + wide * 0.70) * on) * step(0.5, art.a);
                        add = TI_Out(saturate(TI_In(art.rgb) * float3(1.0, 0.74, 0.46))) * cover;
                    }
                    add += TI_Out(float3(1.0, 0.62, 0.26) * saturate((close * 0.10 + wide * (0.30 + 0.25 * _TIWeather.w)) * on));
                }
                if (g.z > 0.5) add = TI_Out(add);
                float show = 1.0;
                #ifdef UNITY_UI_CLIP_RECT
                show = UnityGet2DClipping(IN.worldPosition.xy, _ClipRect);
                #endif
                return float4(add, cover) * show;
            }
        ENDCG
        }
    }
}
