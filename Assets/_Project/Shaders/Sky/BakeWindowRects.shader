// Finds which glass belongs to one window (SkyWindowMaps draws it once per sprite), so every window can have its own light.
// The panes of one window, up to 2 px of frame between them, count as one. Pass 0: every pixel of glass starts as its own
// window. Pass 1 (many times): windows that touch become one. Pass 2: only windows of blue glass, the ones with a glow.
// Pass 3 (many times): every pixel around them learns which one is nearest. Pass 4: onto the map of the whole sheet.
// A window is its rectangle in the sprite (px): left, bottom, right, top. All 0 = none.
Shader "Hidden/TrainIdle/Bake Window Rects"
{
    Properties { _MainTex ("Picture", 2D) = "black" {} }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always Blend Off

        CGINCLUDE
            #pragma target 3.5
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            sampler2D _Glass;   // from Bake Window Glow: z blue glass, w any lit window
            float4 _MainTex_TexelSize;
            float4 _SpriteRect; // px on the sheet: x, y, width, height
            float4 _Size;       // xy size of the picture, z its margin (px)
            float4 _Way;        // x how far to look (px)

            float4 At(float2 at)
            {
                if (any(at < 0.0) || any(at > _Size.xy)) return 0.0;
                return tex2Dlod(_MainTex, float4(at / _Size.xy, 0, 0));
            }

            float4 Start(v2f_img IN) : SV_Target
            {
                float2 p = floor(IN.uv * _Size.xy) - _Size.z;
                return tex2Dlod(_Glass, float4(IN.uv, 0, 0)).w > 0.5 ? float4(p, p + 1.0) : 0.0;
            }

            float4 Join(v2f_img IN) : SV_Target
            {
                float2 at = floor(IN.uv * _Size.xy) + 0.5;
                float4 r = At(at);
                if (r.z < 0.5) return 0.0;
                [loop] for (int k = -3; k <= 3; k++)
                {
                    float4 a = At(at + float2(k, 0)), b = At(at + float2(0, k));
                    if (a.z > 0.5) r = float4(min(r.xy, a.xy), max(r.zw, a.zw));
                    if (b.z > 0.5) r = float4(min(r.xy, b.xy), max(r.zw, b.zw));
                }
                return r;
            }

            float4 Blue(v2f_img IN) : SV_Target
            {
                return tex2Dlod(_Glass, float4(IN.uv, 0, 0)).z > 0.5 ? tex2Dlod(_MainTex, float4(IN.uv, 0, 0)) : 0.0;
            }

            float4 Nearest(v2f_img IN) : SV_Target
            {
                float2 at = floor(IN.uv * _Size.xy) + 0.5, p = at - _Size.z;
                float4 best = 0.0;
                float least = 1e9;
                [loop] for (int y = -1; y <= 1; y++)
                    [loop] for (int x = -1; x <= 1; x++)
                    {
                        float4 r = At(at + float2(x, y) * _Way.x);
                        if (r.z < 0.5) continue;
                        float2 off = max(max(r.xy - p, p - r.zw), 0.0);
                        float d = dot(off, off);
                        if (d < least) { least = d; best = r; }
                    }
                return best;
            }

            // Per pixel: how far it is to the window's left, bottom, right and top edge (px / 255, at least 1).
            float4 ToSheet(v2f_img IN) : SV_Target
            {
                float2 t = floor(IN.uv * _Way.zw) + 0.5;
                clip(float4(t - _SpriteRect.xy, _SpriteRect.xy + _SpriteRect.zw - t));
                float2 p = floor(t - _SpriteRect.xy);
                float4 r = At(p + 0.5 + _Size.z);
                if (r.z < 0.5) return 0.0;
                return saturate(float4(p - r.xy + 1.0, r.zw - p) / 255.0);
            }
        ENDCG

        Pass
        {
        CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment Start
        ENDCG
        }
        Pass
        {
        CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment Join
        ENDCG
        }
        Pass
        {
        CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment Blue
        ENDCG
        }
        Pass
        {
        CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment Nearest
        ENDCG
        }
        Pass
        {
        CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment ToSheet
        ENDCG
        }
    }
}
