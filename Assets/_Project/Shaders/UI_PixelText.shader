// Pixel font for TextMeshPro: hard pixels when a font pixel is a whole number of screen pixels, otherwise only the screen
// pixel on the border of two font pixels is a mix of both. With an optional dark edge.
// The font atlas holds every letter at its own pixel size (TrainIdle > UI > Pixel Font), so one texel = one font pixel.
Shader "TrainIdle/UI/Pixel Text"
{
    Properties
    {
        _MainTex ("Font Atlas", 2D) = "white" {}
        _FaceColor ("Text Color (times the text's own colour)", Color) = (1,1,1,1)
        [Enum(None,0,Shadow below right,1,All around,2)] _EdgeMode ("Edge", Float) = 0
        _EdgeColor ("Edge Color", Color) = (0.14,0.09,0.15,1)

        _ClipRect ("Clip Rect", vector) = (-32767, -32767, 32767, 32767)
        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _CullMode ("Cull Mode", Float) = 0
        _ColorMask ("Color Mask", Float) = 15
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "IgnoreProjector" = "True" "RenderType" = "Transparent" }

        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }

        Lighting Off
        Cull [_CullMode]
        ZTest [unity_GUIZTestMode]
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask [_ColorMask]

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile __ UNITY_UI_CLIP_RECT
            #pragma multi_compile __ UNITY_UI_ALPHACLIP
            #include "UnityCG.cginc"
            #include "UnityUI.cginc"

            struct appdata
            {
                float4 vertex : POSITION;
                fixed4 color : COLOR;
                float4 uv : TEXCOORD0;
            };

            struct v2f
            {
                float4 vertex : SV_POSITION;
                fixed4 color : COLOR;
                float2 uv : TEXCOORD0;
                float2 local : TEXCOORD1;
            };

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            fixed4 _FaceColor;
            fixed4 _EdgeColor;
            float _EdgeMode;
            float4 _ClipRect;
            int _UIVertexColorAlwaysGammaSpace;

            v2f vert (appdata v)
            {
                v2f o;
                o.local = v.vertex.xy;
                float4 p = UnityObjectToClipPos(v.vertex);
                // To whole screen pixels, counted from the screen's corner. The small push makes "exactly in between"
                // go the same way for all four corners of a letter.
                float2 at = (p.xy / p.w * 0.5 + 0.5) * _ScreenParams.xy;
                at = floor(at + 0.52);
                p.xy = (at / _ScreenParams.xy * 2.0 - 1.0) * p.w;
                o.vertex = p;
                if (_UIVertexColorAlwaysGammaSpace && !IsGammaSpace()) v.color.rgb = UIGammaToLinear(v.color.rgb);
                o.color = v.color * _FaceColor;
                o.uv = v.uv.xy;
                return o;
            }

            // One font pixel, x and y texels away. Read from its middle, so the atlas filter doesn't matter.
            float Ink (float2 texel, float x, float y)
            {
                return step(0.5, tex2Dlod(_MainTex, float4((texel + float2(x, y)) * _MainTex_TexelSize.xy, 0, 0)).a);
            }

            // Colour of one font pixel, already multiplied with its alpha.
            float4 Pixel (float2 texel, fixed4 color)
            {
                float face = Ink(texel, 0, 0);
                float edge = 0;
                if (_EdgeMode > 0.5 && _EdgeMode < 1.5) edge = Ink(texel, -1, 1);
                else if (_EdgeMode > 1.5)
                {
                    edge = max(max(Ink(texel, -1, 0), Ink(texel, 1, 0)), max(Ink(texel, 0, -1), Ink(texel, 0, 1)));
                    edge = max(edge, max(max(Ink(texel, -1, -1), Ink(texel, 1, -1)), max(Ink(texel, -1, 1), Ink(texel, 1, 1))));
                }
                float4 c = face > 0.5 ? color : float4(_EdgeColor.rgb, color.a * _EdgeColor.a * edge);
                return float4(c.rgb * c.a, c.a);
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float2 at = i.uv * _MainTex_TexelSize.zw;
                float2 first = floor(at - 0.5) + 0.5;
                float2 part = saturate((at - first - 0.5) / max(fwidth(at), 1e-5) + 0.5);
                part = part < 0.02 ? 0 : part > 0.98 ? 1 : part; // whole screen pixels: no mixing at all
                float4 m = lerp(lerp(Pixel(first, i.color), Pixel(first + float2(1, 0), i.color), part.x),
                                lerp(Pixel(first + float2(0, 1), i.color), Pixel(first + float2(1, 1), i.color), part.x), part.y);
                fixed4 c = fixed4(m.rgb / max(m.a, 1e-4), m.a);

                #ifdef UNITY_UI_CLIP_RECT
                c.a *= UnityGet2DClipping(i.local, _ClipRect);
                #endif
                #ifdef UNITY_UI_ALPHACLIP
                clip(c.a - 0.001);
                #endif
                return c;
            }
            ENDCG
        }
    }
}
