using System.Collections.Generic;
using NUnit.Framework;
using TrainIdle.Game.UI;
using UnityEngine;

namespace TrainIdle.Tests
{
    public sealed class TrackCurveTests
    {
        [Test]
        public void StraightControlPointsGiveAStraightLineOfTheRightLength()
        {
            Vector2 a = new Vector2(0f, 0f), b = new Vector2(100f, 0f);
            TrackCurveMath.ControlPoints(a, b, Vector2.zero, Vector2.zero, 1f / 3f, 0f, out Vector2 p1, out Vector2 p2);
            var pts = new List<Vector2>();
            var d = new List<float>();
            float len = TrackCurveMath.Sample(a, p1, p2, b, 2f, pts, d);
            Assert.AreEqual(100f, len, 0.01f);
            foreach (Vector2 p in pts) Assert.AreEqual(0f, p.y, 1e-4f);
            Vector2 mid = TrackCurveMath.PointAtDistance(pts, d, 50f, out Vector2 dir);
            Assert.AreEqual(50f, mid.x, 0.01f);
            Assert.AreEqual(1f, dir.x, 1e-3f);
        }

        [Test]
        public void BendPushesTheMiddleSideways()
        {
            Vector2 a = Vector2.zero, b = new Vector2(100f, 0f);
            TrackCurveMath.ControlPoints(a, b, Vector2.zero, Vector2.zero, 1f / 3f, 0.2f, out Vector2 p1, out Vector2 p2);
            Vector2 mid = TrackCurveMath.Bezier(a, p1, p2, b, 0.5f);
            Assert.Greater(mid.y, 10f); // left of A→B
            Assert.AreEqual(50f, mid.x, 0.01f);
        }

        [Test]
        public void AutoTangentsFlowStraightThroughAStation()
        {
            // U — S — T roughly in a line: the two tracks at S must leave in exactly opposite directions (smooth join).
            Vector2 u = new Vector2(-100f, 10f), s = Vector2.zero, t = new Vector2(100f, 30f);
            Vector2 towardT = TrackCurveMath.AutoTangent(s, t, new[] { u });
            Vector2 towardU = TrackCurveMath.AutoTangent(s, u, new[] { t });
            Assert.AreEqual(-1f, Vector2.Dot(towardT, towardU), 1e-4f);
            Assert.Greater(Vector2.Dot(towardT, (t - s).normalized), 0.9f);
        }

        [Test]
        public void AutoTangentGoesStraightWhenTheOtherTrackTurnsBack()
        {
            Vector2 s = Vector2.zero, t = new Vector2(100f, 0f), sharp = new Vector2(80f, 60f);
            Vector2 tan = TrackCurveMath.AutoTangent(s, t, new[] { sharp });
            Assert.AreEqual(1f, tan.x, 1e-4f);
            Assert.AreEqual(1f, TrackCurveMath.AutoTangent(s, t, new Vector2[0]).x, 1e-4f);
        }

        [Test]
        public void JunctionPairsTheStraightestTracksAndLetsTheThirdGoStraight()
        {
            // Oakridge-like junction: NE and SSW continue each other, E is left over.
            Vector2[] dirs = { new Vector2(0.7f, 0.7f).normalized, new Vector2(-0.3f, -0.95f).normalized, new Vector2(1f, -0.05f).normalized };
            int[] partner = new int[3];
            TrackCurveMath.PairThroughNode(dirs, 0.1f, partner);
            Assert.AreEqual(1, partner[0]);
            Assert.AreEqual(0, partner[1]);
            Assert.AreEqual(-1, partner[2]);
            Vector2 t0 = TrackCurveMath.PairedTangent(dirs[0], dirs[1], true);
            Vector2 t1 = TrackCurveMath.PairedTangent(dirs[1], dirs[0], true);
            Assert.AreEqual(-1f, Vector2.Dot(t0, t1), 1e-4f);
            Assert.AreEqual(dirs[2], TrackCurveMath.PairedTangent(dirs[2], Vector2.zero, false));
        }

        [Test]
        public void PixelRasterDrawsACrispBandOfThePatternHeight()
        {
            const int w = 32, h = 20;
            var target = new Color32[w * h];
            var mask = new byte[w * h];
            var pts = new List<Vector2>();
            var d = new List<float>();
            TrackCurveMath.Sample(new Vector2(2f, 10f), new Vector2(8f, 10f), new Vector2(16f, 10f), new Vector2(22f, 10f), 1.5f, pts, d);
            var cols = new Color32[4 * 5];
            for (int y = 0; y < 5; y++)
                for (int x = 0; x < 4; x++) cols[y * 4 + x] = new Color32((byte)(x * 60 + 10), (byte)(y * 50), 0, 255);
            var pattern = new PixelTrackRaster.Pattern { Pixels = cols, Width = 4, Height = 5 };
            int covered = PixelTrackRaster.Draw(target, mask, w, h, pts, d, pattern, Color.white, true, 0, Color.clear);

            Assert.AreEqual(100, covered);                    // 20 pixels long × 5 (pattern height) wide
            int masked = 0;
            foreach (byte m in mask) if (m == 255) masked++;
            Assert.AreEqual(covered, masked);
            for (int y = 0; y < h; y++)
            {
                bool inBand = y >= 7 && y <= 11;
                Assert.AreEqual(inBand, target[y * w + 10].a == 255, $"row {y}");
            }
            // Columns repeat the tile 1:1 (tile 4 px), rows map 1:1 across the track.
            Assert.AreEqual(cols[0].r, target[8 * w + 2].r);
            Assert.AreEqual(cols[3].r, target[8 * w + 5].r);
            Assert.AreEqual(cols[0].r, target[8 * w + 6].r);
            Assert.AreEqual(cols[4 * 4].g, target[11 * w + 2].g);   // top pattern row on the left side
            Assert.AreEqual(0, target[10 * w + 1].a);          // flat end: nothing before the start pin
            Assert.AreEqual(0, target[10 * w + 22].a);
        }

        [Test]
        public void RoutePlanPreviewReportsPlanningChanges()
        {
            int fired = 0;
            System.Action onChange = () => fired++;
            RoutePlanPreview.Clear();
            RoutePlanPreview.Changed += onChange;
            try
            {
                RoutePlanPreview.Set(new[] { "a", "b" }, TrainIdle.Game.RouteMode.PingPong);
                Assert.IsTrue(RoutePlanPreview.IsPlanning);
                Assert.AreEqual(1, fired);
                RoutePlanPreview.Set(new[] { "a", "b" }, TrainIdle.Game.RouteMode.PingPong);
                Assert.AreEqual(1, fired);                     // same draft: no event
                RoutePlanPreview.Set(new[] { "a" }, TrainIdle.Game.RouteMode.PingPong);
                Assert.IsFalse(RoutePlanPreview.IsPlanning);   // one stop isn't a plan yet
                RoutePlanPreview.Clear();
                Assert.AreEqual(3, fired);
            }
            finally
            {
                RoutePlanPreview.Changed -= onChange;
                RoutePlanPreview.Clear();
            }
        }

        [Test]
        public void FitWholePicksAWholeNumberOfTiles()
        {
            Assert.AreEqual(100f / 6f, TrackCurveMath.FittedTileLength(100f, 16f, true), 1e-4f);
            Assert.AreEqual(16f, TrackCurveMath.FittedTileLength(100f, 16f, false), 1e-4f);
            Assert.AreEqual(5f, TrackCurveMath.FittedTileLength(5f, 16f, true), 1e-4f); // never fewer than one tile
        }

        [Test]
        public void CurvedTrackGraphicFollowsItsPinsAndKeepsManualShape()
        {
            GameObject root = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas));
            try
            {
                RectTransform pinA = new GameObject("A", typeof(RectTransform)).GetComponent<RectTransform>();
                RectTransform pinB = new GameObject("B", typeof(RectTransform)).GetComponent<RectTransform>();
                pinA.SetParent(root.transform, false);
                pinB.SetParent(root.transform, false);
                pinA.anchoredPosition = new Vector2(-50f, 0f);
                pinB.anchoredPosition = new Vector2(50f, 0f);
                MapTrackView view = MapTrackView.Create(null, (RectTransform)root.transform, pinA, pinB, null, 8f);
                CurvedTrackGraphic c = view.Curve;
                c.Mode = CurvedTrackGraphic.CurveMode.Straight;
                Assert.AreEqual(100f, c.GetLength(), 0.05f);
                Vector3 mid = c.GetWorldPointAt(0.5f);
                Assert.AreEqual(root.transform.TransformPoint(Vector3.zero).x, mid.x, 0.05f);

                c.Bend = 0.25f;
                c.ConvertToManual();
                Assert.AreEqual(CurvedTrackGraphic.CurveMode.Manual, c.Mode);
                float bentLen = c.GetLength();
                Assert.Greater(bentLen, 100.5f);
                pinB.anchoredPosition = new Vector2(80f, 0f);
                Assert.Greater(c.GetLength(), bentLen); // still attached to the moved pin
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }
    }
}
