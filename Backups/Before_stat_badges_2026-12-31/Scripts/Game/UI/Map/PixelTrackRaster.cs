using System.Collections.Generic;
using UnityEngine;

namespace TrainIdle.Game.UI
{
    /// <summary>
    /// CPU pixel rasteriser for curved tracks: every map pixel near the curve looks up its spot along the track
    /// (distance) and across it (side offset) and copies that pixel of the pattern tile, so the pattern bends with the
    /// curve but stays crisp, unrotated pixel art at the map's own resolution (no smoothing, no half pixels).
    /// </summary>
    public static class PixelTrackRaster
    {
        /// <summary>Pattern tile pixels (bottom-up rows, like Texture2D.GetPixels32). Null pixels = solid white.</summary>
        public struct Pattern
        {
            public Color32[] Pixels;
            public int Width;
            public int Height;
        }

        private static float[] near = new float[0], nearS = new float[0], nearSide = new float[0]; // per pixel of a track's box
        private static float[] segX = new float[64], segY = new float[64], segLen2 = new float[64], segLen = new float[64];

        /// <summary>
        /// Draws one track. <paramref name="pts"/> / <paramref name="dist"/> = the sampled curve in PIXEL coordinates
        /// (0,0 = bottom-left corner of the target) with cumulative lengths. Pattern pixels are alpha-blended over
        /// <paramref name="target"/>; when <paramref name="mask"/> is given, every pixel of the track's band is set to 255.
        /// Returns the number of pixels the band covers.
        /// </summary>
        public static int Draw(Color32[] target, byte[] mask, int width, int height, List<Vector2> pts, List<float> dist,
            Pattern pattern, Color tint, bool fitWhole, int underlay, Color underlayColor)
        {
            int n = pts.Count;
            if (n < 2 || pattern.Width <= 0 || pattern.Height <= 0) return 0;
            float total = dist[n - 1];
            if (total < 0.5f) return 0;

            int segs = n - 1;
            if (segX.Length < segs)
            {
                int cap = segs * 2;
                segX = new float[cap]; segY = new float[cap]; segLen2 = new float[cap]; segLen = new float[cap];
            }
            float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
            for (int i = 0; i < n; i++)
            {
                Vector2 p = pts[i];
                if (p.x < minX) minX = p.x;
                if (p.y < minY) minY = p.y;
                if (p.x > maxX) maxX = p.x;
                if (p.y > maxY) maxY = p.y;
                if (i == segs) break;
                Vector2 d = pts[i + 1] - p;
                segX[i] = d.x;
                segY[i] = d.y;
                segLen2[i] = d.x * d.x + d.y * d.y;
                segLen[i] = Mathf.Sqrt(segLen2[i]);
            }

            float halfPat = pattern.Height * 0.5f;
            float halfAll = halfPat + Mathf.Max(0, underlay);
            float tile = fitWhole ? TrackCurveMath.FittedTileLength(total, pattern.Width, true) : pattern.Width;
            int x0 = Mathf.Max(0, Mathf.FloorToInt(minX - halfAll - 1f));
            int y0 = Mathf.Max(0, Mathf.FloorToInt(minY - halfAll - 1f));
            int x1 = Mathf.Min(width - 1, Mathf.CeilToInt(maxX + halfAll + 1f));
            int y1 = Mathf.Min(height - 1, Mathf.CeilToInt(maxY + halfAll + 1f));
            float lim2 = halfAll * halfAll + 1e-4f;
            Color32 under = underlayColor;
            int covered = 0;
            Vector2 start = pts[0], end = pts[n - 1];
            Vector2 startDir = (pts[1] - start).normalized, endDir = (end - pts[n - 2]).normalized;

            // Nearest point of the curve for each pixel: every piece of the curve only looks at the pixels around it.
            int bw = x1 - x0 + 1, bh = y1 - y0 + 1;
            if (bw <= 0 || bh <= 0) return 0;
            if (near.Length < bw * bh) { near = new float[bw * bh]; nearS = new float[bw * bh]; nearSide = new float[bw * bh]; }
            for (int i = 0; i < bw * bh; i++) near[i] = float.MaxValue;
            for (int i = 0; i < segs; i++)
            {
                float l2 = segLen2[i];
                if (l2 < 1e-8f) continue;
                Vector2 a = pts[i], b = pts[i + 1];
                int sx0 = Mathf.Max(x0, Mathf.FloorToInt(Mathf.Min(a.x, b.x) - halfAll - 1f)), sx1 = Mathf.Min(x1, Mathf.CeilToInt(Mathf.Max(a.x, b.x) + halfAll + 1f));
                int sy0 = Mathf.Max(y0, Mathf.FloorToInt(Mathf.Min(a.y, b.y) - halfAll - 1f)), sy1 = Mathf.Min(y1, Mathf.CeilToInt(Mathf.Max(a.y, b.y) + halfAll + 1f));
                for (int y = sy0; y <= sy1; y++)
                    for (int x = sx0; x <= sx1; x++)
                    {
                        float rx = x + 0.5f - a.x, ry = y + 0.5f - a.y;
                        float raw = (rx * segX[i] + ry * segY[i]) / l2;
                        float t = raw < 0f ? 0f : raw > 1f ? 1f : raw;
                        float qx = rx - segX[i] * t, qy = ry - segY[i] * t;
                        float d2 = qx * qx + qy * qy;
                        int k = (y - y0) * bw + x - x0;
                        if (d2 >= near[k]) continue;
                        near[k] = d2;
                        nearS[k] = dist[i] + t * segLen[i];
                        nearSide[k] = segX[i] * ry - segY[i] * rx;
                    }
            }

            for (int y = y0; y <= y1; y++)
            {
                float py = y + 0.5f;
                for (int x = x0; x <= x1; x++)
                {
                    int at = (y - y0) * bw + x - x0;
                    float best = near[at];
                    if (best > lim2) continue;
                    float bestS = nearS[at], bestSide = nearSide[at];
                    float px = x + 0.5f;
                    // Flat ends: nothing behind the first station or past the last one.
                    if ((px - start.x) * startDir.x + (py - start.y) * startDir.y < 0f) continue;
                    if ((px - end.x) * endDir.x + (py - end.y) * endDir.y > 0f) continue;

                    float off = Mathf.Sqrt(best) * (bestSide >= 0f ? 1f : -1f);
                    if (off < -halfAll || off >= halfAll) continue;
                    int idx = y * width + x;
                    covered++;
                    if (mask != null) mask[idx] = 255;

                    Color32 src;
                    if (off < -halfPat || off >= halfPat) src = under;
                    else if (pattern.Pixels == null) src = new Color32(255, 255, 255, 255);
                    else
                    {
                        int row = Mathf.Clamp(Mathf.FloorToInt(off + halfPat), 0, pattern.Height - 1);
                        float along = bestS - tile * Mathf.Floor(bestS / tile);
                        int col = Mathf.Clamp(Mathf.FloorToInt(along / tile * pattern.Width), 0, pattern.Width - 1);
                        src = pattern.Pixels[row * pattern.Width + col];
                    }
                    if (src.a == 0) continue;
                    Blend(ref target[idx], src, tint);
                }
            }
            return covered;
        }

        private static void Blend(ref Color32 dst, Color32 src, Color tint)
        {
            float sa = src.a / 255f * tint.a;
            if (sa <= 0f) return;
            float sr = src.r * tint.r, sg = src.g * tint.g, sb = src.b * tint.b;
            float da = dst.a / 255f;
            float oa = sa + da * (1f - sa);
            if (oa <= 0f) { dst = new Color32(0, 0, 0, 0); return; }
            float k = da * (1f - sa);
            dst.r = (byte)Mathf.Clamp((sr * sa + dst.r * k) / oa, 0f, 255f);
            dst.g = (byte)Mathf.Clamp((sg * sa + dst.g * k) / oa, 0f, 255f);
            dst.b = (byte)Mathf.Clamp((sb * sa + dst.b * k) / oa, 0f, 255f);
            dst.a = (byte)Mathf.Clamp(oa * 255f, 0f, 255f);
        }
    }
}
