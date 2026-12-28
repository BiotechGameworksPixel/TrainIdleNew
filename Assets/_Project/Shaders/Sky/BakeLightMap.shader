// Makes the light map of one sprite (SkyLightMaps draws it once per sprite into a texture as big as the sprite sheet).
Shader "Hidden/TrainIdle/Bake Light Map"
{
    Properties { _MainTex ("Sheet", 2D) = "white" {} }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always Blend Off
        Pass
        {
        CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #pragma target 3.5
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            float4 _SpriteRect; // px: x, y, width, height

            #define TI_SOLID(p) tex2Dlod(_MainTex, float4((floor(p) + 0.5) * _MainTex_TexelSize.xy, 0, 0)).a

            // Light map of one sprite: how near the open air is to the left, above and to the right (1 = at the edge, 0 = 48 px
            // or more of hill in between), and how high the pixel is in its sprite (/ 128 px). TI_SOLID(p) = is texel p filled.
            float TI_March(float2 t, float2 dir, float4 rect)
            {
                [loop]
                for (float i = 1.0; i < 48.5; i += 1.0)
                {
                    float2 p = t + dir * i;
                    if (p.y >= rect.y + rect.w) return 1.0 - (i - 1.0) / 48.0;
                    p.x = clamp(p.x, rect.x + 0.5, rect.x + rect.z - 0.5);
                    if (TI_SOLID(p) < 0.5) return 1.0 - (i - 1.0) / 48.0;
                }
                return 0.0;
            }

            float4 TI_BakeLight(float2 t, float4 rect)
            {
                float l = TI_March(t, float2(-0.970, 0.242), rect) * 0.5 + TI_March(t, float2(-0.850, 0.527), rect) * 0.5;
                float r = TI_March(t, float2(0.970, 0.242), rect) * 0.5 + TI_March(t, float2(0.850, 0.527), rect) * 0.5;
                float u = TI_March(t, float2(0.0, 1.0), rect);
                return float4(l, u, r, saturate((t.y - rect.y) / 128.0));
            }


            float4 frag(v2f_img IN) : SV_Target
            {
                float2 t = floor(IN.uv * _MainTex_TexelSize.zw) + 0.5;
                clip(float4(t - _SpriteRect.xy, _SpriteRect.xy + _SpriteRect.zw - t));
                return TI_BakeLight(t, _SpriteRect);
            }
        ENDCG
        }
    }
}
