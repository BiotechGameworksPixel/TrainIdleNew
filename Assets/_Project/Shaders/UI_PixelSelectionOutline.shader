// Outline around the selected map roads, drawn on the pixel grid of the track mask.
// _Planning = 1: "marching ants" like a Photoshop selection (two colours in diagonal dashes that step along).
// _Planning = 0: a solid line (decided).
// _MainTex = the selection mask (alpha = road pixels) from PixelTrackRenderer.
Shader "TrainIdle/UI/Pixel Selection Outline"
{
    Properties
    {
        [PerRendererData] _MainTex ("Selection Mask", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)

        [Header(Decided)]
        _OutlineColor ("Outline colour", Color) = (1,1,1,1)

        [Header(Planning marching ants)]
        [Toggle] _Planning ("Planning (marching ants)", Float) = 0
        _AntColorA ("Ants colour A", Color) = (1,1,1,1)
        _AntColorB ("Ants colour B", Color) = (0.08,0.08,0.1,0.85)
        _DashLength ("Dash length (pixels)", Range(1, 8)) = 2
        _AntSpeed ("Steps per second", Range(0, 30)) = 8

        [Header(Shape)]
        _OutlineWidth ("Outline width (pixels)", Range(1, 3)) = 1
        [Toggle] _Diagonal ("Count diagonal neighbours (rounder corners)", Float) = 1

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
            #pragma target 3.0

            #include "UnityCG.cginc"
            #include "UnityUI.cginc"

            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP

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
                fixed4 color    : COLOR;
                float2 texcoord : TEXCOORD0;
                float4 worldPosition : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            fixed4 _Color;
            fixed4 _OutlineColor;
            fixed4 _AntColorA;
            fixed4 _AntColorB;
            float _Planning;
            float _DashLength;
            float _AntSpeed;
            float _OutlineWidth;
            float _Diagonal;
            float4 _ClipRect;

            v2f vert(appdata_t v)
            {
                v2f OUT;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);
                OUT.worldPosition = v.vertex;
                OUT.vertex = UnityObjectToClipPos(OUT.worldPosition);
                OUT.texcoord = v.texcoord;
                OUT.color = v.color * _Color;
                return OUT;
            }

            float maskAt(float2 pixel)
            {
                float2 uv = (pixel + 0.5) * _MainTex_TexelSize.xy;
                if (uv.x < 0 || uv.y < 0 || uv.x > 1 || uv.y > 1) return 0;
                return tex2D(_MainTex, uv).a;
            }

            fixed4 frag(v2f IN) : SV_Target
            {
                float2 pixel = floor(IN.texcoord * _MainTex_TexelSize.zw);
                // Inside the road: nothing (the outline hugs the outside of the road).
                if (maskAt(pixel) > 0.5) return fixed4(0, 0, 0, 0);

                float near = 0;
                int w = (int)round(_OutlineWidth);
                [unroll] for (int dy = -3; dy <= 3; dy++)
                {
                    [unroll] for (int dx = -3; dx <= 3; dx++)
                    {
                        int ax = abs(dx), ay = abs(dy);
                        bool inRange = _Diagonal > 0.5 ? (max(ax, ay) <= w) : (ax + ay <= w);
                        if (inRange && (dx != 0 || dy != 0))
                            near = max(near, maskAt(pixel + float2(dx, dy)));
                    }
                }
                if (near < 0.5) return fixed4(0, 0, 0, 0);

                fixed4 col = _OutlineColor;
                if (_Planning > 0.5)
                {
                    // Photoshop-style ants: diagonal dashes on the pixel grid that step along over time.
                    float step = floor(_Time.y * _AntSpeed);
                    float dash = fmod(floor((pixel.x + pixel.y + step) / max(1.0, _DashLength)), 2.0);
                    col = dash < 0.5 ? _AntColorA : _AntColorB;
                }
                col *= IN.color;

                #ifdef UNITY_UI_CLIP_RECT
                col.a *= UnityGet2DClipping(IN.worldPosition.xy, _ClipRect);
                #endif
                #ifdef UNITY_UI_ALPHACLIP
                clip(col.a - 0.001);
                #endif
                return col;
            }
        ENDCG
        }
    }
}
