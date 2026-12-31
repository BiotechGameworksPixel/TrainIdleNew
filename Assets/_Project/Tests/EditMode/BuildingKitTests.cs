using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using TrainIdle.Data;
using UnityEngine;

namespace TrainIdle.Tests.EditMode
{
    /// <summary>Building kits: what goes with what, sizes that match, the same house for the same seed, and every town's own street.</summary>
    public class BuildingKitTests
    {
        private readonly List<Object> made = new List<Object>();

        [TearDown]
        public void CleanUp()
        {
            foreach (Object o in made) if (o != null) Object.DestroyImmediate(o);
            made.Clear();
            BuildingPixels.Forget();
        }

        private Sprite Box(string name, int w, int h, Color32 c, int border = 0)
        {
            Texture2D t = new Texture2D(w, h, TextureFormat.RGBA32, false);
            t.SetPixels32(Enumerable.Repeat(c, w * h).ToArray());
            t.Apply();
            Sprite s = Sprite.Create(t, new Rect(0f, 0f, w, h), new Vector2(0.5f, 0f), 1f, 0, SpriteMeshType.FullRect, new Vector4(border, 0f, border, 0f));
            s.name = name;
            made.Add(t);
            made.Add(s);
            return s;
        }

        private BuildingKitDef Kit()
        {
            BuildingKitDef k = ScriptableObject.CreateInstance<BuildingKitDef>();
            made.Add(k);
            k.minFloors = 1; k.maxFloors = 3; k.minWidth = 30; k.maxWidth = 60;
            return k;
        }

        private BuildingPart Add(BuildingKitDef k, BuildingPartKind kind, string name, int w, int h, string styles = "", int border = 0)
        {
            BuildingPart p = k.AddPart(Box(name, w, h, new Color32(200, 100, 50, 255), border), kind);
            p.styles = styles.Split(new[] { ',' }, System.StringSplitOptions.RemoveEmptyEntries).ToList();
            return p;
        }

        private BuildingKitDef TwoStyles()
        {
            BuildingKitDef k = Kit();
            Add(k, BuildingPartKind.GroundFloor, "GroundBrick", 24, 20, "brick", 4);
            Add(k, BuildingPartKind.GroundFloor, "GroundWood", 24, 20, "wood", 4);
            Add(k, BuildingPartKind.Floor, "FloorBrick", 24, 18, "brick", 4);
            Add(k, BuildingPartKind.Floor, "FloorWood", 24, 18, "wood", 4);
            Add(k, BuildingPartKind.Roof, "RoofBrick", 24, 10, "brick", 6);
            Add(k, BuildingPartKind.Roof, "RoofWood", 24, 10, "wood", 6);
            Add(k, BuildingPartKind.Door, "Door", 6, 12);
            Add(k, BuildingPartKind.Window, "Window", 6, 6);
            return k;
        }

        private static IEnumerable<BuildingPart> PartsOf(BuildingKitDef k, BuildingPlan p) => p.pieces.Select(x => k.Find(x.part)).Distinct();

        [Test]
        public void StylesDecideWhatGoesTogether_AndHandSetPairsWin()
        {
            BuildingKitDef k = TwoStyles();
            BuildingPart brick = k.parts[0], wood = k.parts[1], roofBrick = k.parts[4], roofWood = k.parts[5], door = k.parts[6];
            Assert.IsTrue(BuildingKitDef.GoTogether(brick, roofBrick), "same style");
            Assert.IsFalse(BuildingKitDef.GoTogether(brick, roofWood), "different styles");
            Assert.IsTrue(BuildingKitDef.GoTogether(wood, door), "no style goes with everything");

            BuildingKitDef.SetPair(brick, roofWood, true);
            BuildingKitDef.SetPair(brick, roofBrick, false);
            Assert.IsTrue(BuildingKitDef.GoTogether(roofWood, brick), "allowed by hand, asked the other way round");
            Assert.IsFalse(BuildingKitDef.GoTogether(roofBrick, brick), "forbidden by hand");
            BuildingKitDef.SetPair(roofBrick, brick, true);
            Assert.IsTrue(BuildingKitDef.GoTogether(brick, roofBrick));
            Assert.AreEqual(0, brick.never.Count + brick.always.Count(id => id == roofBrick.id), "back to what the styles say: nothing left behind");
        }

        [TestCase("Roof_Red", BuildingPartKind.Roof)]
        [TestCase("roof-middle", BuildingPartKind.Roof)]
        [TestCase("GroundFloor_Brick2", BuildingPartKind.GroundFloor)]
        [TestCase("wall_brick_left", BuildingPartKind.Floor)]
        [TestCase("SecondFloor", BuildingPartKind.Floor)]
        [TestCase("Wall_Window", BuildingPartKind.Floor)]
        [TestCase("ShopDoor", BuildingPartKind.Door)]
        [TestCase("House_Window_02", BuildingPartKind.Window)]
        [TestCase("Window_Shutters", BuildingPartKind.Window)]
        [TestCase("Flowerbox", BuildingPartKind.OnWall)]
        [TestCase("WallLamp", BuildingPartKind.OnWall)]
        [TestCase("StreetLamp_01", BuildingPartKind.Beside)]
        [TestCase("Front_Door", BuildingPartKind.Door)]
        [TestCase("Shop_Front", BuildingPartKind.GroundFloor)]
        [TestCase("lamppost", BuildingPartKind.Beside)]
        [TestCase("Fence_Middle", BuildingPartKind.Beside)]
        [TestCase("ChimneyBase", BuildingPartKind.OnRoof)]
        [TestCase("ClockTower", BuildingPartKind.WholeHouse)]
        [TestCase("House_3", BuildingPartKind.WholeHouse)]
        [TestCase("RoofFloor_Stone", BuildingPartKind.RoofFloor)]
        [TestCase("Attic2", BuildingPartKind.RoofFloor)]
        [TestCase("Tileset_14", BuildingPartKind.NotSorted)]
        public void NamesSayWhatASpriteIs(string name, BuildingPartKind kind) => Assert.AreEqual(kind, BuildingNames.KindOf(name));

        [Test]
        public void NamesGiveAwaySettings()
        {
            BuildingKitDef k = Kit();
            string[] names = { "Wall_Left", "Wall_Mid", "Wall_Right", "Base_Window_Door", "Lantern", "Church", "House_1", "Roof_Left" };
            BuildingPart[] p = names.Select(n => Add(k, BuildingNames.KindOf(n), n, 10, 20)).ToArray();
            foreach (BuildingPart x in p) BuildingNames.Apply(x, names);
            CollectionAssert.AreEqual(new[] { BuildingRowPlace.LeftEnd, BuildingRowPlace.Middle, BuildingRowPlace.RightEnd }, p.Take(3).Select(x => x.rowPlace));
            Assert.IsTrue(p.Take(3).All(x => x.width == BuildingPartWidth.SideBySide));
            Assert.IsTrue(!p[3].takesWindows && !p[3].takesDoor, "drawn on it already");
            Assert.AreEqual(BuildingWallSpot.BesideDoor, p[4].spot);
            Assert.IsTrue(p[5].onePerTown && !p[6].onePerTown);
            Assert.AreEqual(BuildingPartWidth.OnePiece, p[7].width, "no other piece to put beside it");
        }

        [Test]
        public void HousesOnlyUsePartsThatGoTogether_AndStandOnEachOther()
        {
            BuildingKitDef k = TwoStyles();
            for (int seed = 0; seed < 200; seed++)
            {
                BuildingPlan p = BuildingGenerator.Make(k, seed);
                Assert.IsNotNull(p, "seed " + seed);
                BuildingPart[] parts = PartsOf(k, p).ToArray();
                foreach (BuildingPart a in parts)
                    foreach (BuildingPart b in parts) Assert.IsTrue(BuildingKitDef.GoTogether(a, b), $"{a.name} with {b.name}");
                Assert.AreEqual(1, parts.Count(x => x.kind == BuildingPartKind.Roof));
                Assert.AreEqual(1, parts.Count(x => x.kind == BuildingPartKind.Door));
                Assert.GreaterOrEqual(p.floors, 1);
                Assert.LessOrEqual(p.floors, 3);

                // Ground on the ground, every wall and the roof on top of the one before.
                List<BuildingPiece> stack = p.pieces.Where(x => k.Find(x.part).IsWall || k.Find(x.part).kind == BuildingPartKind.Roof).ToList();
                Assert.AreEqual(p.floors + 1, stack.Count);
                int y = 0;
                foreach (BuildingPiece s in stack) { Assert.AreEqual(y, s.y); y += s.height; }
                Assert.AreEqual(y, p.height);
                Assert.IsTrue(p.pieces.All(x => x.x >= 0 && x.x + x.width <= p.width), "inside its own box");
            }
        }

        [Test]
        public void SameSeedSameHouse_OtherSeedsDiffer()
        {
            BuildingKitDef k = TwoStyles();
            int different = 0;
            for (int seed = 0; seed < 50; seed++)
            {
                BuildingPlan a = BuildingGenerator.Make(k, seed), b = BuildingGenerator.Make(k, seed);
                Assert.IsTrue(a.LooksLike(b));
                if (!a.LooksLike(BuildingGenerator.Make(k, seed + 1))) different++;
            }
            Assert.Greater(different, 45);
        }

        [Test]
        public void WindowsAndDoorsStayInsideTheirWall_AndDontOverlap()
        {
            BuildingKitDef k = TwoStyles();
            for (int seed = 0; seed < 200; seed++)
            {
                BuildingPlan p = BuildingGenerator.Make(k, seed);
                List<BuildingPiece> walls = p.pieces.Where(x => k.Find(x.part).IsWall).ToList();
                List<BuildingPiece> holes = p.pieces.Where(x => k.Find(x.part).kind == BuildingPartKind.Window || k.Find(x.part).kind == BuildingPartKind.Door).ToList();
                foreach (BuildingPiece h in holes)
                {
                    Assert.IsTrue(walls.Any(w => h.x >= w.x && h.x + h.width <= w.x + w.width && h.y >= w.y && h.y + h.height <= w.y + w.height), "seed " + seed);
                    foreach (BuildingPiece o in holes)
                        if (!h.Equals(o)) Assert.IsFalse(h.x < o.x + o.width && h.x + h.width > o.x && h.y < o.y + o.height && h.y + h.height > o.y, "seed " + seed);
                }
            }
        }

        [Test]
        public void SignsAwningsAndLampsStayOffTheWindows()
        {
            BuildingKitDef k = TwoStyles();
            BuildingPart awning = Add(k, BuildingPartKind.OnWall, "Awning", 16, 5), lamp = Add(k, BuildingPartKind.OnWall, "Lamp", 4, 5), box = Add(k, BuildingPartKind.OnWall, "Box", 8, 3);
            awning.spot = BuildingWallSpot.OverDoor; awning.overlap = 3;
            lamp.spot = BuildingWallSpot.BesideDoor;
            box.spot = BuildingWallSpot.UnderWindows;
            lamp.share = box.share = 1f;
            awning.share = 0.5f; // under an awning there's no room for a lamp
            k.windowDensity = 1f;
            int awnings = 0, lamps = 0;
            for (int seed = 0; seed < 200; seed++)
            {
                BuildingPlan plan = BuildingGenerator.Make(k, seed);
                List<BuildingPiece> windows = plan.pieces.Where(x => k.Find(x.part).kind == BuildingPartKind.Window).ToList();
                foreach (BuildingPiece o in plan.pieces.Where(x => x.part == awning.id || x.part == lamp.id))
                {
                    if (o.part == awning.id) awnings++; else lamps++;
                    foreach (BuildingPiece w in windows)
                        if (o.y < w.y + w.height && o.y + o.height > w.y)
                            Assert.LessOrEqual(Mathf.Min(o.x + o.width, w.x + w.width) - Mathf.Max(o.x, w.x), 1, $"{k.Find(o.part).name}, seed {seed}");
                }
            }
            Assert.Greater(awnings, 60, "awnings");
            Assert.Greater(lamps, 40, "lamps");
        }

        [Test]
        public void OnePieceRoofsMatchTheWallsWidth()
        {
            BuildingKitDef k = Kit();
            k.maxOverhang = 4;
            BuildingPart small = Add(k, BuildingPartKind.GroundFloor, "Small", 30, 20), big = Add(k, BuildingPartKind.GroundFloor, "Big", 60, 20);
            BuildingPart roof30 = Add(k, BuildingPartKind.Roof, "Roof34", 34, 10), roof60 = Add(k, BuildingPartKind.Roof, "Roof64", 64, 10);
            for (int seed = 0; seed < 60; seed++)
            {
                List<BuildingPart> parts = PartsOf(k, BuildingGenerator.Make(k, seed)).ToList();
                Assert.AreEqual(parts.Contains(small), parts.Contains(roof30));
                Assert.AreEqual(parts.Contains(big), parts.Contains(roof60));
            }
            k.parts.Remove(roof60);
            k.MarkChanged();
            Assert.IsNull(BuildingGenerator.Make(k, 1, new BuildingWish { Must = big }, out string why));
            StringAssert.Contains("Big", why);
            Assert.IsTrue(BuildingKitCheck.Check(k).Problems.Any(p => p.Part == big.id), "the check names the part that is never used");
        }

        [Test]
        public void SideBySidePiecesFillTheWidth_WithEndsAtTheEnds()
        {
            BuildingKitDef k = Kit();
            k.minWidth = 40; k.maxWidth = 60; k.maxFloors = 1;
            BuildingPart plain = Add(k, BuildingPartKind.GroundFloor, "Plain", 10, 20), gate = Add(k, BuildingPartKind.GroundFloor, "Gate", 10, 20), end = Add(k, BuildingPartKind.GroundFloor, "End", 5, 20);
            foreach (BuildingPart p in new[] { plain, gate, end }) { p.width = BuildingPartWidth.SideBySide; p.most = 0; }
            gate.most = 1;
            end.rowPlace = BuildingRowPlace.Ends;
            for (int seed = 0; seed < 60; seed++)
            {
                BuildingPlan p = BuildingGenerator.Make(k, seed);
                Assert.IsNotNull(p);
                List<BuildingPiece> row = p.pieces.OrderBy(x => x.x).ToList();
                Assert.AreEqual(end.id, row[0].part);
                Assert.AreEqual(end.id, row[row.Count - 1].part);
                Assert.IsTrue(!row[0].flip && row[row.Count - 1].flip, "the right end is mirrored");
                Assert.LessOrEqual(row.Count(x => x.part == gate.id), 1, "at most one gate");
                for (int i = 1; i < row.Count; i++) Assert.AreEqual(row[i - 1].x + row[i - 1].width, row[i].x, "no gaps");
                Assert.That(p.width, Is.InRange(30, 60));
            }
        }

        [Test]
        public void BakedHouseRepeatsTheMiddle_AndKeepsTheEdges()
        {
            BuildingKitDef k = Kit();
            Texture2D t = new Texture2D(5, 1, TextureFormat.RGBA32, false);
            Color32 l = new Color32(255, 0, 0, 255), a = new Color32(0, 255, 0, 255), b = new Color32(0, 0, 255, 255), c = new Color32(9, 9, 9, 255), r = new Color32(255, 255, 0, 255);
            t.SetPixels32(new[] { l, a, b, c, r });
            t.Apply();
            Sprite s = Sprite.Create(t, new Rect(0f, 0f, 5f, 1f), Vector2.zero, 1f, 0, SpriteMeshType.FullRect, new Vector4(1f, 0f, 1f, 0f));
            made.Add(t); made.Add(s);
            BuildingPart wall = k.AddPart(s, BuildingPartKind.GroundFloor);
            BuildingPlan plan = new BuildingPlan { width = 10, height = 1 };
            plan.pieces.Add(new BuildingPiece { part = wall.id, width = 10, height = 1 });
            List<Sprite> sprites = new List<Sprite>();
            Texture2D atlas = BuildingBaker.Bake(k, new[] { plan }, sprites);
            Rect at = sprites[0].rect;
            Color32[] px = atlas.GetPixels32();
            string Row(int from, int n) => string.Concat(Enumerable.Range(from, n).Select(x => { Color32 q = px[(int)at.y * atlas.width + (int)at.x + x]; return q.Equals(l) ? "L" : q.Equals(a) ? "a" : q.Equals(b) ? "b" : q.Equals(c) ? "c" : q.Equals(r) ? "R" : "?"; }));
            Assert.AreEqual("LabcabcabR", Row(0, 10));
            Assert.AreEqual(0, px[(int)at.y * atlas.width + (int)at.x - 1].a, "empty pixels around it");
            BuildingBaker.Destroy(atlas, sprites);
        }

        // ------------------------------------------------------------------ Faces and roof floors

        private static BuildingFaceRegion Face(BuildingFace f, int x, int y, int w, int h) => new BuildingFaceRegion { face = f, x = x, y = y, width = w, height = h };

        /// <summary>Walls with a wide front on the left and a narrow side on the right, and a door and window for each.</summary>
        private BuildingKitDef AtAnAngle()
        {
            BuildingKitDef k = Kit();
            foreach (BuildingPart w in new[] { Add(k, BuildingPartKind.GroundFloor, "Ground", 100, 40), Add(k, BuildingPartKind.Floor, "Floor", 100, 40) })
            {
                w.sideMargin = 2;
                w.faces.Add(Face(BuildingFace.Front, 0, 3, 64, 34));
                w.faces.Add(Face(BuildingFace.Side, 66, 3, 34, 34));
            }
            Add(k, BuildingPartKind.Door, "DoorFront", 20, 28).face = BuildingFace.Front;
            Add(k, BuildingPartKind.Door, "DoorSide", 20, 28).face = BuildingFace.Side;
            Add(k, BuildingPartKind.Window, "WindowFront", 14, 16).face = BuildingFace.Front;
            Add(k, BuildingPartKind.Window, "WindowSide", 14, 16).face = BuildingFace.Side;
            return k;
        }

        [Test]
        public void DoorsWindowsAndSigns_StayInsideAFaceTheyAreDrawnFor()
        {
            BuildingKitDef k = AtAnAngle();
            BuildingPart sign = Add(k, BuildingPartKind.OnWall, "Poster", 8, 6), any = Add(k, BuildingPartKind.OnWall, "Ivy", 6, 6), box = Add(k, BuildingPartKind.OnWall, "Box", 14, 3);
            sign.face = box.face = BuildingFace.Side;
            sign.spot = any.spot = BuildingWallSpot.Anywhere;
            box.spot = BuildingWallSpot.UnderWindows;
            sign.share = any.share = box.share = 1f;
            Dictionary<string, int> seen = new Dictionary<string, int>();
            for (int seed = 0; seed < 200; seed++)
            {
                BuildingPlan plan = BuildingGenerator.Make(k, seed);
                Assert.IsNotNull(plan);
                List<BuildingGenerator.Area> areas = new List<BuildingGenerator.Area>();
                foreach (BuildingPiece w in plan.pieces.Where(x => k.Find(x.part).IsWall))
                {
                    Assert.IsFalse(w.flip, "a wall with faces isn't mirrored");
                    BuildingGenerator.AddFaces(areas, k.Find(w.part), w.x, w.y, w.width, w.flip);
                }
                foreach (BuildingPiece o in plan.pieces)
                {
                    BuildingPart part = k.Find(o.part);
                    if (!part.SitsOnFace) continue;
                    seen[part.name] = seen.TryGetValue(part.name, out int n) ? n + 1 : 1;
                    Assert.IsTrue(areas.Any(a => part.Fits(a.Face) && o.x >= a.X && o.x + o.width <= a.X + a.W && o.y + o.height <= a.Y + a.H
                        && (part.kind == BuildingPartKind.Door || part == box || o.y >= a.Y)), $"{part.name}, seed {seed}");
                    if (part.face != BuildingFace.Any) Assert.IsFalse(o.flip);
                }
            }
            foreach (BuildingPart p in k.parts.Where(p => p.SitsOnFace)) Assert.IsTrue(seen.ContainsKey(p.name), p.name + " is used");
        }

        [Test]
        public void SidePartsNeedASide_AndTheCheckSaysSo()
        {
            BuildingKitDef k = TwoStyles();
            BuildingPart window = Add(k, BuildingPartKind.Window, "SideWindow", 6, 6);
            window.face = BuildingFace.Side;
            for (int seed = 0; seed < 60; seed++) Assert.IsFalse(PartsOf(k, BuildingGenerator.Make(k, seed)).Contains(window), "flat walls are all front");
            StringAssert.Contains("side face", BuildingKitCheck.Check(k).Problems.First(p => p.Part == window.id).Message);
            StringAssert.Contains("side face", BuildingKitCheck.WhyNot(k, window, k.parts[0]));

            BuildingKitDef a = AtAnAngle();
            Assert.IsEmpty(BuildingKitCheck.Check(a).Problems);
            BuildingPart wide = Add(a, BuildingPartKind.Door, "Wide", 50, 28);
            wide.face = BuildingFace.Side;
            StringAssert.Contains("34", BuildingKitCheck.Check(a).Problems.First(p => p.Part == wide.id).Message, "says how wide the face is");
        }

        [Test]
        public void FacesRightOfARepeatingMiddleMoveWithTheWall()
        {
            BuildingKitDef k = Kit();
            BuildingPart w = Add(k, BuildingPartKind.GroundFloor, "Wall", 40, 20, "", 10);
            w.faces.Add(Face(BuildingFace.Front, 2, 0, 28, 20));
            w.faces.Add(Face(BuildingFace.Side, 30, 0, 10, 20));
            List<BuildingGenerator.Area> areas = new List<BuildingGenerator.Area>();
            BuildingGenerator.AddFaces(areas, w, 5, 7, 60, false);
            Assert.AreEqual((7, 48, 7), (areas[0].X, areas[0].W, areas[0].Y), "the front gets wider");
            Assert.AreEqual((55, 10), (areas[1].X, areas[1].W), "the side keeps its size");
        }

        [Test]
        public void RoofFloorStandsOnceRightUnderTheRoof()
        {
            BuildingKitDef k = TwoStyles();
            BuildingPart attic = Add(k, BuildingPartKind.RoofFloor, "Attic", 24, 14, "", 4);
            Assert.AreEqual(1f, attic.share, "every house gets one");
            BuildingPart open = k.parts[4]; // the brick roof
            open.needsRoofFloor = true;
            for (int seed = 0; seed < 100; seed++)
            {
                BuildingPlan p = BuildingGenerator.Make(k, seed);
                Assert.IsNotNull(p);
                List<BuildingPartKind> stack = p.pieces.Select(x => k.Find(x.part).kind).Where(x => x == BuildingPartKind.GroundFloor || x == BuildingPartKind.Floor || x == BuildingPartKind.RoofFloor || x == BuildingPartKind.Roof).ToList();
                Assert.AreEqual(p.floors + 2, stack.Count, "it isn't counted as a floor");
                Assert.AreEqual(1, stack.Count(x => x == BuildingPartKind.RoofFloor));
                Assert.AreEqual(BuildingPartKind.RoofFloor, stack[stack.Count - 2]);
                Assert.AreEqual(BuildingPartKind.Roof, stack[stack.Count - 1]);
            }
            attic.share = 0f;
            k.parts.RemoveAt(5); // the wooden roof
            k.MarkChanged();
            for (int seed = 0; seed < 60; seed++) Assert.IsFalse(PartsOf(k, BuildingGenerator.Make(k, seed) ?? new BuildingPlan()).Contains(open), "no roof floor, no open roof");
            BuildingPlan asked = BuildingGenerator.Make(k, 1, new BuildingWish { Must = open });
            Assert.IsTrue(PartsOf(k, asked).Contains(attic), "asked for, it brings its roof floor");
        }

        [Test]
        public void TheCornerIsWhereTheLightChanges()
        {
            BuildingPixels.Image img = new BuildingPixels.Image { W = 101, H = 40, Px = new Color32[101 * 40] };
            for (int i = 0; i < img.Px.Length; i++) img.Px[i] = i % 101 < 66 ? new Color32(155, 143, 155, 255) : new Color32(120, 110, 122, 255);
            Assert.AreEqual(66, BuildingCorner.Find(img, out bool left));
            Assert.IsTrue(left);
        }

        // ------------------------------------------------------------------ Streets

        private static ParallaxLayerDef Layer(BuildingKitDef k) => new ParallaxLayerDef
        {
            mode = ParallaxLayerMode.Scatter, buildings = k, parallax = 0.5f, gap = 4f, gapMax = 20f, townDensity = true, townInside = 1f, townOutside = 0f, townRange = 800f, seed = 5,
        };

        private StationDef Town(string id)
        {
            StationDef s = ScriptableObject.CreateInstance<StationDef>();
            s.name = id;
            UnityEditor.SerializedObject so = new UnityEditor.SerializedObject(s);
            so.FindProperty("id").stringValue = id;
            so.ApplyModifiedPropertiesWithoutUndo();
            made.Add(s);
            return s;
        }

        [Test]
        public void EveryTownHasItsOwnStreet_TheSameOnEveryVisit()
        {
            BuildingKitDef k = TwoStyles();
            ParallaxBackgroundDef def = ScriptableObject.CreateInstance<ParallaxBackgroundDef>();
            made.Add(def);
            ParallaxLayerDef layer = Layer(k);
            def.layers.Add(layer);
            StationDef a = Town("alpha"), b = Town("beta");
            List<ParallaxPlacement> Docked(StationDef at, float scroll)
            {
                ParallaxSimulation sim = new ParallaxSimulation();
                sim.SetTowns(ParallaxTown.At(600f, at), ParallaxTown.At(600f, at), 600f);
                List<ParallaxPlacement> list = new List<ParallaxPlacement>();
                sim.GetPlacements(def, layer, scroll, 0f, 0f, 1264f, 230f, list);
                sim.Dispose();
                return list;
            }
            float[] first = Docked(a, 0f).Select(p => p.X).ToArray(), again = Docked(a, 98765f).Select(p => p.X).ToArray(), other = Docked(b, 0f).Select(p => p.X).ToArray();
            Assert.Greater(first.Length, 8);
            CollectionAssert.AreEqual(first, again, "wherever the train came from");
            CollectionAssert.AreNotEqual(first, other, "another town, another street");
        }

        [Test]
        public void TowardsTheEdgeEveryGapIsAtLeastAsWide_AtEverySizeOfTheTown()
        {
            BuildingKitDef k = TwoStyles();
            ParallaxLayerDef layer = Layer(k);
            layer.townRange = 2200f;
            layer.blockMax = 5;
            layer.lotMin = 40f;
            layer.lotMax = 260f;
            for (int seed = 0; seed < 10; seed++)
            {
                TownStreet street = TownStreet.ForTown(k, layer, 1f, null, seed);
                int before = 0;
                foreach (float grown in new[] { 0.2f, 0.5f, 1f })
                {
                    List<TownStreet.House> row = street.Houses.Where(h => h.BuiltAt <= grown + 0.001f).OrderBy(h => h.X).ToList();
                    Assert.Greater(row.Count, before, "every size has more houses than the one before");
                    before = row.Count;
                    float solid = layer.townRange * Mathf.Lerp(0.3f, 1f, grown) * (1f - layer.edgeShare), last = 0f, widest = 0f;
                    for (int i = 1; i < row.Count; i++)
                    {
                        if (row[i].X <= solid) continue;
                        float gap = row[i].X - row[i - 1].X - row[i - 1].Width;
                        Assert.GreaterOrEqual(gap, last - 0.01f, "each gap at least as wide as the one before");
                        last = widest = gap;
                    }
                    if (grown >= 1f) Assert.Greater(widest, 250f, "wide open at the end");
                }
                street.Dispose();
            }
        }

        [Test]
        public void HousesStandInBlocks_WithOpenSpacesOfManySizes()
        {
            BuildingKitDef k = TwoStyles();
            ParallaxLayerDef layer = Layer(k);
            layer.townRange = 3000f;
            layer.blockMin = 1;
            layer.blockMax = 4;
            layer.lotMin = 60f;
            layer.lotMax = 300f;
            List<int> blocks = new List<int>();
            List<float> lots = new List<float>();
            for (int seed = 0; seed < 10; seed++)
            {
                TownStreet street = TownStreet.ForTown(k, layer, 1f, null, seed);
                List<TownStreet.House> row = street.Houses.OrderBy(h => h.X).Where(h => Mathf.Abs(h.X) < 900f).ToList(); // the solid middle
                int together = 1;
                for (int i = 1; i < row.Count; i++)
                {
                    float space = row[i].X - row[i - 1].X - row[i - 1].Width;
                    Assert.GreaterOrEqual(space, layer.gap - 0.01f, "houses never overlap");
                    if (space <= layer.gapMax + 0.01f) { together++; continue; }
                    Assert.GreaterOrEqual(space, layer.lotMin - 0.01f, "close together or an open space");
                    lots.Add(space);
                    blocks.Add(together);
                    together = 1;
                }
                street.Dispose();
            }
            Assert.GreaterOrEqual(blocks.Distinct().Count(), 3, "blocks of different lengths");
            Assert.Greater(lots.Max(), 200f);
            Assert.Less(lots.Min(), 80f);
            Assert.Greater(lots.Count(l => l < 180f), lots.Count / 2, "more yards than wide lots");
        }

        [Test]
        public void OnePerTownHousesStandOnce_NearTheMiddle_InTheFrontRow()
        {
            BuildingKitDef k = TwoStyles();
            BuildingPart church = Add(k, BuildingPartKind.WholeHouse, "Church", 40, 60);
            church.onePerTown = true;
            k.wholeHouses = 0.6f;
            ParallaxLayerDef layer = Layer(k);
            int towns = 0;
            for (int seed = 0; seed < 30; seed++)
            {
                TownStreet front = TownStreet.ForTown(k, layer, 1f, null, seed), back = TownStreet.ForTown(k, layer, 1f, null, seed, false);
                List<TownStreet.House> found = front.Houses.Where(h => h.Plan.pieces.Any(p => p.part == church.id)).ToList();
                Assert.LessOrEqual(found.Count, 1, "never two in one town");
                foreach (TownStreet.House h in found) Assert.Less(Mathf.Abs(h.X), layer.townRange * 0.65f);
                Assert.IsFalse(back.Houses.Any(h => h.Plan.pieces.Any(p => p.part == church.id)), "not in a row behind");
                towns += found.Count;
                front.Dispose();
                back.Dispose();
            }
            Assert.Greater(towns, 25, "at this rate nearly every town has one");
        }

        [Test]
        public void StreetComesInWithTheTown_AndThinsOutAtItsEdge()
        {
            BuildingKitDef k = TwoStyles();
            ParallaxLayerDef layer = Layer(k);
            TownStreet street = TownStreet.ForTown(k, layer, 1f, null, 12);
            int middle = street.Houses.Count(h => Mathf.Abs(h.X + h.Width * 0.5f) < 300f), edge = street.Houses.Count(h => Mathf.Abs(h.X + h.Width * 0.5f) > 500f);
            Assert.Greater(middle, edge * 2, "thick in the middle, a few at the edge");
            foreach (TownStreet.House x in street.Houses)
                foreach (TownStreet.House y in street.Houses)
                    if (x.X < y.X) Assert.LessOrEqual(x.X + x.Width, y.X + 0.01f, "houses never overlap");
            street.Dispose();

            ParallaxBackgroundDef def = ScriptableObject.CreateInstance<ParallaxBackgroundDef>();
            made.Add(def);
            def.layers.Add(layer);
            ParallaxSimulation sim = new ParallaxSimulation();
            List<ParallaxPlacement> list = new List<ParallaxPlacement>();
            int At(float ground)
            {
                sim.SetTowns(ParallaxTown.At(600f - 20000f + ground, null), ParallaxTown.At(600f + ground, null), 600f);
                sim.GetPlacements(def, layer, 0f, 0f, 0f, 1264f, 230f, list);
                return list.Count;
            }
            int far = At(6000f), near = At(1200f), there = At(0f);
            Assert.AreEqual(0, far, "nothing out in the country");
            Assert.Greater(near, 0);
            Assert.Greater(there, near, "more and more until the train stops");
            sim.Dispose();
        }

        /// <summary>Drives past towns and checks that houses only come in on the right and leave on the left, always solid.</summary>
        private void Drive(float parallax, float trip, float motion, int trips, bool mustShow)
        {
            BuildingKitDef k = TwoStyles();
            ParallaxLayerDef layer = Layer(k);
            layer.parallax = parallax;
            layer.growWithTown = true;
            ParallaxBackgroundDef def = ScriptableObject.CreateInstance<ParallaxBackgroundDef>();
            made.Add(def);
            def.layers.Add(layer);
            StationDef[] towns = { Town("alpha"), Town("beta") };
            ParallaxSimulation sim = new ParallaxSimulation();
            List<ParallaxPlacement> list = new List<ParallaxPlacement>();
            const float dock = 600f, left = -300f, right = 1564f, step = 40f;
            Dictionary<Sprite, float> before = null;
            float scroll = 0f, time = 0f;
            void Look(ParallaxTown a, ParallaxTown b, string when)
            {
                sim.SetTowns(a, b, dock, motion);
                sim.GetPlacements(def, layer, scroll, time += 0.02f, left, right, 230f, list);
                Dictionary<Sprite, float> now = new Dictionary<Sprite, float>();
                foreach (ParallaxPlacement p in list)
                {
                    Assert.AreEqual(0f, p.Fade, when);
                    now[p.Sprite] = p.X;
                    if (before != null && !before.ContainsKey(p.Sprite)) Assert.Greater(p.X, right - step - 1f, when + ": a house came up in view");
                }
                if (before != null)
                    foreach (KeyValuePair<Sprite, float> h in before)
                        if (!now.ContainsKey(h.Key)) Assert.Less(h.Value + h.Key.rect.width, left + step + 1f, when + ": a house went away in view");
                before = now;
            }
            for (int t = 0; t < trips; t++)
            {
                StationDef from = towns[t % 2], to = towns[(t + 1) % 2];
                int level = t; // it grows on the way too
                for (int i = 0; i < 5; i++) Look(ParallaxTown.At(dock, from, level + i / 3), ParallaxTown.At(dock, from, level + i / 3), "docked");
                if (mustShow) Assert.Greater(list.Count, 1, "the town is there at its station");
                for (float gone = 0f; gone < trip; gone += step, scroll += step * motion)
                    Look(ParallaxTown.At(dock - gone, from, level + 1), ParallaxTown.At(dock + trip - gone, to, level + 1), $"{gone} of {trip}");
            }
            sim.Dispose();
        }

        [Test]
        public void HousesOnlyComeAndGoAtTheEdges_HoweverFarAndFast()
        {
            Drive(0.8f, 20000f, 1f, 3, true);
            Drive(0.42f, 20000f, 1f, 3, true);
            Drive(0.8f, 1600f, 1f, 6, false);  // stations close together
            Drive(0.42f, 20000f, 0.4f, 3, true); // Scenery motion: Calm
            Drive(0.8f, 6000f, 0f, 3, false);  // Still
            Drive(0.01f, 20000f, 1f, 4, false); // hardly moves at all
        }

        [Test]
        public void AnotherTrainShowsItsTownAtOnce()
        {
            BuildingKitDef k = TwoStyles();
            ParallaxLayerDef layer = Layer(k);
            ParallaxBackgroundDef def = ScriptableObject.CreateInstance<ParallaxBackgroundDef>();
            made.Add(def);
            def.layers.Add(layer);
            StationDef a = Town("alpha"), b = Town("beta");
            ParallaxSimulation sim = new ParallaxSimulation();
            List<ParallaxPlacement> list = new List<ParallaxPlacement>();
            sim.SetTowns(ParallaxTown.At(600f, a), ParallaxTown.At(600f, a), 600f);
            sim.GetPlacements(def, layer, 0f, 0f, 0f, 1264f, 230f, list);
            int here = list.Count;
            sim.SetTowns(ParallaxTown.At(600f, b), ParallaxTown.At(600f, b), 600f);
            sim.GetPlacements(def, layer, 5f, 0.1f, 0f, 1264f, 230f, list);
            Assert.Greater(list.Count, here / 2, "the whole street of the other town");
            Assert.IsTrue(list.All(p => p.Fade == 0f));
            sim.Dispose();
        }

        [Test]
        public void TownStylesAndLevelDecideWhichHousesStand()
        {
            BuildingKitDef k = TwoStyles();
            ParallaxLayerDef layer = Layer(k);
            layer.growWithTown = true;
            ParallaxBackgroundDef def = ScriptableObject.CreateInstance<ParallaxBackgroundDef>();
            made.Add(def);
            def.layers.Add(layer);
            StationDef t = Town("gamma");
            t.SetBuildings(null, new[] { "wood" }, 0);
            TownStreet street = TownStreet.ForTown(k, layer, 1f, t.BuildingStyles, 3);
            Assert.IsTrue(street.Houses.All(h => PartsOf(k, h.Plan).All(p => !p.styles.Contains("brick"))), "only wooden houses");
            street.Dispose();
            street = TownStreet.ForTown(k, layer, 1f, new[] { "marble" }, 3);
            Assert.Greater(street.Houses.Count, 5, "a style this kit doesn't have (another kit was put in) leaves no town empty");
            street.Dispose();
            int Count(int level)
            {
                ParallaxSimulation sim = new ParallaxSimulation();
                List<ParallaxPlacement> list = new List<ParallaxPlacement>();
                sim.SetTowns(ParallaxTown.At(600f, t, level), ParallaxTown.At(600f, t, level), 600f);
                sim.GetPlacements(def, layer, 0f, 0f, -200f, 1464f, 230f, list);
                sim.Dispose();
                return list.Count;
            }
            int half = t.MaxTownLevel / 2;
            Assert.Less(Count(0), Count(half));
            Assert.Less(Count(half), Count(t.MaxTownLevel));
        }

        [Test]
        public void ATownSpreadsFurtherFromItsStationWithEveryLevel()
        {
            BuildingKitDef k = TwoStyles();
            ParallaxLayerDef layer = Layer(k);
            layer.growWithTown = true;
            layer.townRange = 1500f;
            ParallaxBackgroundDef def = ScriptableObject.CreateInstance<ParallaxBackgroundDef>();
            made.Add(def);
            def.layers.Add(layer);
            StationDef t = Town("delta");
            (int count, float reach) At(int level)
            {
                ParallaxSimulation sim = new ParallaxSimulation();
                List<ParallaxPlacement> list = new List<ParallaxPlacement>();
                sim.SetTowns(ParallaxTown.At(600f, t, level), ParallaxTown.At(600f, t, level), 600f);
                sim.GetPlacements(def, layer, 0f, 0f, -2000f, 3200f, 230f, list);
                sim.Dispose();
                return (list.Count, list.Count == 0 ? 0f : list.Max(p => Mathf.Abs(p.X + p.Width * 0.5f - 600f)));
            }
            (int count, float reach) small = At(0), middle = At(t.MaxTownLevel / 2), big = At(t.MaxTownLevel);
            Assert.Greater(small.count, 0, "even a new town has a house");
            Assert.Less(small.reach, 500f, "a new town stands close around its station");
            Assert.Less(small.count, middle.count);
            Assert.Less(middle.count, big.count);
            Assert.Less(small.reach, middle.reach);
            Assert.Less(middle.reach, big.reach);
        }

    }
}
