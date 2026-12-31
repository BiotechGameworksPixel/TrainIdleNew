// Finds the window glass of one sprite and spreads its light (SkyGlowMaps draws it once per sprite, into a picture that is
// a margin wider than the sprite on every side). Pass 0: the glass. Pass 1: spread along _Way.
// Pass 0 also marks every lit window in w, the ones painted yellow too: Bake Window Rects starts from it.
// Result: x light close to the window, y light far around it, z glass.
Shader "Hidden/TrainIdle/Bake Window Glow"
{
    Properties { _MainTex ("Sheet", 2D) = "white" {} _GlassPaint ("Window glass (a = 1: only this colour)", Vector) = (0, 0, 0, 0) }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always Blend Off

        CGINCLUDE
            #pragma target 3.5
            #include "UnityCG.cginc"
            #include "TrainIdleSky.cginc"

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            float4 _SpriteRect; // px on the sheet: x, y, width, height
            float4 _Size;       // xy size of the result, z margin (px)
            float4 _Way;

            float4 Art(float2 p)
            {
                if (any(p < _SpriteRect.xy) || any(p > _SpriteRect.xy + _SpriteRect.zw)) return 0.0;
                float4 c = tex2Dlod(_MainTex, float4(p * _MainTex_TexelSize.xy, 0, 0));
                return float4(TI_In(c.rgb), c.a);
            }

            // The same rule as Pane in UI_PixelArtLit.
            float4 Glass(v2f_img IN) : SV_Target
            {
                const float2 ways[4] = { float2(1, 0), float2(-1, 0), float2(0, 1), float2(0, -1) };
                float2 at = floor(IN.uv * _Size.xy) + 0.5 - _Size.z + _SpriteRect.xy;
                float4 c = Art(at);
                if (c.a < 0.5) return 0.0;
                if (TI_IsGlass(c.rgb)) return float4(1, 1, 1, 1);
                if (!TI_MayBeGlass(c.rgb)) return float4(0, 0, 0, TI_IsYellowWindow(c.rgb) * step(0.36, c.r - c.b)); // lamplight, not a cream wall
                [loop] for (int i = 0; i < 4; i++)
                    [loop] for (int k = 1; k < 7; k++)
                    {
                        float4 q = Art(at + ways[i] * k);
                        if (q.a < 0.5) break;
                        if (TI_IsGlass(q.rgb)) return float4(1, 1, 1, 1);
                        if (!TI_MayBeGlass(q.rgb)) break;
                    }
                return 0.0;
            }

            float4 Spread(v2f_img IN) : SV_Target
            {
                float2 sum = 0.0, whole = 0.0;
                [loop] for (int i = -30; i <= 30; i++)
                {
                    float2 k = float2(exp(-min(i * i, 100.0) / 11.5), exp(-i * i / 200.0)); // 2.4 px and 10 px
                    float2 uv = IN.uv + _Way.xy * i;
                    float inside = all(uv > 0.0) && all(uv < 1.0) ? 1.0 : 0.0;
                    sum += tex2Dlod(_MainTex, float4(uv, 0, 0)).xy * k * inside;
                    whole += k;
                }
                return float4(sum / whole, tex2Dlod(_MainTex, float4(IN.uv, 0, 0)).z, 1.0);
            }
        ENDCG

        Pass
        {
        CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment Glass
        ENDCG
        }
        Pass
        {
        CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment Spread
        ENDCG
        }
    }
}
