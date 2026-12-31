using System.Collections.Generic;
using UnityEngine;

namespace TrainIdle.Game.UI
{
    /// <summary>
    /// Put on the object that holds the curved tracks (the map's TracksContainer). Every track in Auto mode gets end
    /// directions that let a train flow smoothly through each station: at a station the tracks are paired up (most
    /// opposite first) and each pair joins in one smooth line; a track left without a partner leaves straight.
    /// Runs in Edit mode too, so dragging a pin reshapes its tracks immediately.
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    [AddComponentMenu("TrainIdle/Curved Track Network")]
    public sealed class CurvedTrackNetwork : MonoBehaviour
    {
        [Tooltip("How opposite two tracks must be to flow into each other at a station (0 = at least 90° apart, 0.9 = almost dead straight).")]
        [SerializeField, Range(0f, 0.9f)] private float straightThreshold = 0.1f;

        private struct End
        {
            public CurvedTrackGraphic Track;
            public bool AtStart;
            public Vector2 Dir;
        }

        private readonly List<CurvedTrackGraphic> tracks = new List<CurvedTrackGraphic>();
        private readonly Dictionary<RectTransform, List<End>> nodes = new Dictionary<RectTransform, List<End>>();
        private readonly Dictionary<CurvedTrackGraphic, Vector2> tanStart = new Dictionary<CurvedTrackGraphic, Vector2>();
        private readonly Dictionary<CurvedTrackGraphic, Vector2> tanEnd = new Dictionary<CurvedTrackGraphic, Vector2>();
        private readonly List<Vector2> dirs = new List<Vector2>();
        private readonly Stack<List<End>> pool = new Stack<List<End>>();
        private int[] partner = new int[8];

        private void LateUpdate() => Recompute();

        /// <summary>Recomputes the Auto tangents of every child track now.</summary>
        public void Recompute()
        {
            GetComponentsInChildren(true, tracks);
            foreach (var kv in nodes) { kv.Value.Clear(); pool.Push(kv.Value); }
            nodes.Clear();
            tanStart.Clear();
            tanEnd.Clear();
            Transform self = transform;

            for (int i = 0; i < tracks.Count; i++)
            {
                CurvedTrackGraphic t = tracks[i];
                if (t == null || t.Follow != null || t.From == null || t.To == null || t.From == t.To) continue;
                Vector2 a = self.InverseTransformPoint(t.From.position);
                Vector2 b = self.InverseTransformPoint(t.To.position);
                Vector2 ab = b - a;
                if (ab.sqrMagnitude < 1e-6f) continue;
                ab.Normalize();
                Add(t.From, new End { Track = t, AtStart = true, Dir = ab });
                Add(t.To, new End { Track = t, AtStart = false, Dir = -ab });
            }

            foreach (var kv in nodes)
            {
                List<End> ends = kv.Value;
                if (partner.Length < ends.Count) partner = new int[ends.Count * 2];
                dirs.Clear();
                for (int i = 0; i < ends.Count; i++) dirs.Add(ends[i].Dir);
                TrackCurveMath.PairThroughNode(dirs, straightThreshold, partner);
                for (int i = 0; i < ends.Count; i++)
                {
                    End e = ends[i];
                    bool paired = partner[i] >= 0;
                    Vector2 tan = TrackCurveMath.PairedTangent(e.Dir, paired ? ends[partner[i]].Dir : Vector2.zero, paired);
                    if (e.AtStart) tanStart[e.Track] = tan; else tanEnd[e.Track] = tan;
                }
            }

            for (int i = 0; i < tracks.Count; i++)
            {
                CurvedTrackGraphic t = tracks[i];
                if (t == null || t.Mode != CurvedTrackGraphic.CurveMode.Auto) continue;
                if (!tanStart.TryGetValue(t, out Vector2 ta) || !tanEnd.TryGetValue(t, out Vector2 tb)) continue;
                RectTransform rt = t.rectTransform;
                Vector2 la = rt.InverseTransformVector(self.TransformVector(ta));
                Vector2 lb = rt.InverseTransformVector(self.TransformVector(tb));
                t.SetAutoTangents(la.sqrMagnitude > 1e-8f ? la.normalized : Vector2.zero,
                                  lb.sqrMagnitude > 1e-8f ? lb.normalized : Vector2.zero);
            }
        }

        private void Add(RectTransform node, End end)
        {
            if (!nodes.TryGetValue(node, out List<End> list))
            {
                list = pool.Count > 0 ? pool.Pop() : new List<End>(4);
                nodes[node] = list;
            }
            list.Add(end);
        }
    }
}
