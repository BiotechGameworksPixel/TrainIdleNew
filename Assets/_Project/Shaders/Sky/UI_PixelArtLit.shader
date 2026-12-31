// The strip's pixel art in the light of the day: sunny and shaded sides, cloud shadows, haze, night, wet and white
// land, lit windows, trees in the wind. Moves smoothly between pixels like "Pixel Art Smooth".
// Set up by ParallaxBackgroundView and SkyView; the numbers come from SkyDef (TrainIdle > Art > Sky And Weather).
Shader "TrainIdle/UI/Pixel Art Lit"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _GlassPaint ("Window glass (a = 1: only this colour)", Vector) = (0, 0, 0, 0)
        _Color ("Tint", Color) = (1,1,1,1)
        [NoScaleOffset] _LightMap ("Light map (made by the game)", 2D) = "gray" {}
        [NoScaleOffset] _WindowMap ("Window map (made by the game)", 2D) = "black" {}
        _Layer ("Kind, far, ground, sway", Vector) = (0,0,0,0)
        _Shift ("How far the layer has moved (px)", Float) = 0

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
        Blend SrcAlpha OneMinusSrcAlpha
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
                float4 texcoord : TEXCOORD0; // zw which car or house and what lives in it (PixelEdges.SetLife)
                float4 edges    : TEXCOORD1; // where the sprite ends on its sheet (PixelEdges), or nothing
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 vertex   : SV_POSITION;
                float4 color    : COLOR;
                float2 texcoord : TEXCOORD0;
                float4 worldPosition : TEXCOORD1;
                float2 px       : TEXCOORD2;
                nointerpolation float4 edges : TEXCOORD3;
                nointerpolation float2 who : TEXCOORD4;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Texture2D _MainTex;
            Texture2D _LightMap;
            Texture2D _WindowMap;
            SamplerState sampler_linear_clamp;
            SamplerState sampler_point_clamp;
            float4 _MainTex_TexelSize;
            float4 _Color;
            float4 _TextureSampleAdd;
            float4 _ClipRect;
            float4 _Layer;
            float _Shift;

            v2f vert(appdata_t v)
            {
                v2f OUT;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);
                OUT.worldPosition = v.vertex;
                OUT.vertex = UnityObjectToClipPos(v.vertex);
                OUT.px = mul(_TIWorldToPx, float4(mul(unity_ObjectToWorld, v.vertex).xyz, 1.0)).xy;
                OUT.texcoord = v.texcoord.xy;
                OUT.who = v.texcoord.zw;
                OUT.edges = v.edges;
                OUT.color = v.color * _Color;
                return OUT;
            }

            // Light streaks and dark corners painted on window glass belong to the window: from such a pixel straight on to
            // clear blue glass, without crossing the frame.
            float Pane(float2 at, float2 size, float2 low, float2 high)
            {
                const float2 ways[4] = { float2(1, 0), float2(-1, 0), float2(0, 1), float2(0, -1) };
                float3 c = TI_In(_MainTex.SampleLevel(sampler_point_clamp, at / size, 0).rgb);
                if (!TI_MayBeGlass(c)) return 0.0;
                [loop] for (int i = 0; i < 4; i++)
                    [loop] for (int k = 1; k < 7; k++)
                    {
                        float2 p = at + ways[i] * k;
                        if (any(p < low) || any(p > high)) break;
                        float4 q = _MainTex.SampleLevel(sampler_point_clamp, p / size, 0);
                        q.rgb = TI_In(q.rgb);
                        if (q.a < 0.5) break;
                        if (TI_IsGlass(q.rgb)) return 1.0;
                        if (!TI_MayBeGlass(q.rgb)) break;
                    }
                return 0.0;
            }

            float4 frag(v2f IN) : SV_Target
            {
                float2 size = _MainTex_TexelSize.zw, texel = IN.texcoord * size;
                float2 w = max(fwidth(texel), 1e-5); // before the wind moves whole rows
                float flip = ddx(IN.texcoord.x) < 0.0 ? -1.0 : 1.0;
                float2 world = floor(IN.px) + 0.5, land = float2(floor(IN.px.x + _Shift), world.y);

                if (_Layer.w > 0.0)
                {
                    float tall = _LightMap.SampleLevel(sampler_point_clamp, (floor(texel) + 0.5) / size, 0).a * 128.0;
                    texel.x += TI_Sway(land, tall, _Layer.w) * flip;
                }

                // Texels stay sharp; only the last screen pixel between two of them is mixed.
                float2 base = floor(texel - 0.5) + 0.5;
                float2 f = saturate((texel - base - 0.5) / w + 0.5);
                float2 spot = base + f, at = floor(texel) + 0.5;
                float2 low = float2(0.5, 0.5), high = size - 0.5;
                if (IN.edges.z > IN.edges.x)
                {
                    // Never into the sprite next to it on the sheet.
                    low = IN.edges.xy * size + 0.5;
                    high = IN.edges.zw * size - 0.5;
                    spot = clamp(spot, low, high);
                    at = clamp(at, low, high);
                }
                float4 paint = _MainTex.SampleLevel(sampler_linear_clamp, spot / size, 0) + _TextureSampleAdd;
                float4 art = paint * IN.color;

                #ifdef UNITY_UI_CLIP_RECT
                art.a *= UnityGet2DClipping(IN.worldPosition.xy, _ClipRect);
                #endif
                clip(art.a - 0.002);

                float4 open = _LightMap.SampleLevel(sampler_point_clamp, at / size, 0);
                float pane = 0.0;
                float2 life = float2(1.0, 0.0);
                [branch] if (TI_HasWindows(_Layer.x) && _TIAmbient.w + _TIWeather.x * 0.12 > 0.10)
                {
                    pane = Pane(at, size, low, high);
                    float4 sides = floor(_WindowMap.SampleLevel(sampler_point_clamp, at / size, 0) * 255.0 + 0.5); // px to the window's edges
                    [branch] if (sides.x > 0.5 && IN.who.y > 0.5)
                    {
                        float2 p = at - low + 0.5; // in the sprite
                        float4 window = float4(floor(p) - sides.xy + 1.0, floor(p) + sides.zw);
                        life = float2(TI_WindowLevel(window, IN.who), TI_WindowPerson(window, IN.who, p, high.x - low.x + 1.0));
                    }
                }
                float4 c = TI_Light(float4(TI_In(art.rgb), art.a), TI_In(paint.rgb), open, flip, _Layer.x, _Layer.y, land, at, world, _Layer.z, pane, life);
                return float4(TI_Out(c.rgb), c.a);
            }
        ENDCG
        }
    }
}
