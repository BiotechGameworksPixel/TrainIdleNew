using System.Collections.Generic;
using UnityEngine;

namespace TrainIdle.Game.UI
{
    /// <summary>
    /// Pure maths for the curved map tracks: cubic Bézier shape, arc-length sampling and the automatic
    /// "flow through the station" tangents. Kept free of UI types so it is easy to test.
    /// </summary>
    public static class TrackCurveMath
    {
        /// <summary>Point on a cubic Bézier.</summary>
        public static Vector2 Bezier(Vector2 p0, Vector2 p1, Vector2 p2, Vector2 p3, float t)
        {
            float u = 1f - t;
            return u * u * u * p0 + 3f * u * u * t * p1 + 3f * u * t * t * p2 + t * t * t * p3;
        }

        /// <summary>
        /// Control points for a track from <paramref name="a"/> to <paramref name="b"/>.
        /// <paramref name="tangentA"/> / <paramref name="tangentB"/> point INTO the track (A's towards B, B's towards A);
        /// zero means "straight at the other end". <paramref name="tension"/> = handle length as a share of the
        /// distance (0 = straight line). <paramref name="bend"/> pushes both handles sideways (share of the distance,
        /// positive = to the left of A→B).
        /// </summary>
        public static void ControlPoints(Vector2 a, Vector2 b, Vector2 tangentA, Vector2 tangentB, float tension, float bend,
            out Vector2 p1, out Vector2 p2)
        {
            Vector2 d = b - a;
            float len = d.magnitude;
            Vector2 dir = len > 1e-5f ? d / len : Vector2.right;
            Vector2 ta = tangentA.sqrMagnitude > 1e-8f ? tangentA.normalized : dir;
            Vector2 tb = tangentB.sqrMagnitude > 1e-8f ? tangentB.normalized : -dir;
            Vector2 side = new Vector2(-dir.y, dir.x) * (bend * len);
            float h = Mathf.Max(0f, tension) * len;
            p1 = a + ta * h + side;
            p2 = b + tb * h + side;
        }

        /// <summary>
        /// Tangent (pointing into the track) at station <paramref name="s"/> for the track towards <paramref name="t"/>,
        /// given the far ends of the station's OTHER tracks. The straightest continuation is chosen, so a train runs
        /// smoothly through a station; when no other track continues roughly straight on (angle under ~96°), the track
        /// leaves straight towards <paramref name="t"/>.
        /// </summary>
        public static Vector2 AutoTangent(Vector2 s, Vector2 t, IReadOnlyList<Vector2> otherFarEnds, float minOpposite = 0.1f)
        {
            Vector2 toT = t - s;
            if (toT.sqrMagnitude < 1e-8f) return Vector2.zero;
            toT.Normalize();
            if (otherFarEnds == null || otherFarEnds.Count == 0) return toT;

            float best = float.MaxValue;
            Vector2 bestDir = Vector2.zero;
            for (int i = 0; i < otherFarEnds.Count; i++)
            {
                Vector2 toU = otherFarEnds[i] - s;
                if (toU.sqrMagnitude < 1e-8f) continue;
                toU.Normalize();
                float dot = Vector2.Dot(toT, toU);
                if (dot < best) { best = dot; bestDir = toU; }
            }
            if (best > -minOpposite) return toT;
            Vector2 tangent = toT - bestDir;
            return tangent.sqrMagnitude > 1e-8f ? tangent.normalized : toT;
        }

        /// <summary>
        /// Pairs the tracks meeting at a station so each pair flows straight through it: the most opposite pair is joined
        /// first, then the next among the rest, as long as they are more than ~90° + <paramref name="minOpposite"/> apart.
        /// <paramref name="dirs"/> = unit directions from the station to each track's far end; <paramref name="partner"/>
        /// gets the index each track is paired with, or -1 (that track leaves straight).
        /// </summary>
        public static void PairThroughNode(IReadOnlyList<Vector2> dirs, float minOpposite, int[] partner)
        {
            int n = dirs.Count;
            for (int i = 0; i < n; i++) partner[i] = -1;
            while (true)
            {
                float best = -minOpposite;
                int bi = -1, bj = -1;
                for (int i = 0; i < n; i++)
                {
                    if (partner[i] >= 0) continue;
                    for (int j = i + 1; j < n; j++)
                    {
                        if (partner[j] >= 0) continue;
                        float d = Vector2.Dot(dirs[i], dirs[j]);
                        if (d < best) { best = d; bi = i; bj = j; }
                    }
                }
                if (bi < 0) return;
                partner[bi] = bj;
                partner[bj] = bi;
            }
        }

        /// <summary>Tangent into a track from its station: straight at the far end, or lined up with its paired track.</summary>
        public static Vector2 PairedTangent(Vector2 dirSelf, Vector2 dirPartner, bool paired)
        {
            if (!paired) return dirSelf;
            Vector2 t = dirSelf - dirPartner;
            return t.sqrMagnitude > 1e-8f ? t.normalized : dirSelf;
        }

        /// <summary>
        /// Samples the curve into <paramref name="points"/> with cumulative arc lengths in <paramref name="distances"/>.
        /// The step count grows with the curve's length (about one point per <paramref name="maxStep"/> units).
        /// Returns the total length.
        /// </summary>
        public static float Sample(Vector2 p0, Vector2 p1, Vector2 p2, Vector2 p3, float maxStep,
            List<Vector2> points, List<float> distances)
        {
            points.Clear();
            distances.Clear();
            float rough = Vector2.Distance(p0, p1) + Vector2.Distance(p1, p2) + Vector2.Distance(p2, p3);
            int steps = Mathf.Clamp(Mathf.CeilToInt(rough / Mathf.Max(0.5f, maxStep)), 2, 512);
            float total = 0f;
            Vector2 prev = p0;
            points.Add(p0);
            distances.Add(0f);
            for (int i = 1; i <= steps; i++)
            {
                Vector2 p = Bezier(p0, p1, p2, p3, i / (float)steps);
                total += Vector2.Distance(prev, p);
                points.Add(p);
                distances.Add(total);
                prev = p;
            }
            return total;
        }

        /// <summary>Point at arc length <paramref name="distance"/> along a sampled polyline (clamped to its ends).</summary>
        public static Vector2 PointAtDistance(List<Vector2> points, List<float> distances, float distance, out Vector2 direction)
        {
            direction = Vector2.right;
            int n = points.Count;
            if (n == 0) return Vector2.zero;
            if (n == 1) return points[0];
            float total = distances[n - 1];
            distance = Mathf.Clamp(distance, 0f, total);
            int lo = 0, hi = n - 1;
            while (hi - lo > 1)
            {
                int mid = (lo + hi) >> 1;
                if (distances[mid] <= distance) lo = mid; else hi = mid;
            }
            float seg = distances[hi] - distances[lo];
            float f = seg > 1e-6f ? (distance - distances[lo]) / seg : 0f;
            Vector2 d = points[hi] - points[lo];
            if (d.sqrMagnitude > 1e-10f) direction = d.normalized;
            return Vector2.Lerp(points[lo], points[hi], f);
        }

        /// <summary>
        /// Tile length that makes a whole number of tiles fit <paramref name="length"/> when <paramref name="fitWhole"/>
        /// is on (so the pattern meets both stations cleanly); otherwise <paramref name="tileLength"/> unchanged.
        /// </summary>
        public static float FittedTileLength(float length, float tileLength, bool fitWhole)
        {
            tileLength = Mathf.Max(0.5f, tileLength);
            if (!fitWhole || length <= 0f) return tileLength;
            int count = Mathf.Max(1, Mathf.RoundToInt(length / tileLength));
            return length / count;
        }
    }
}
