using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TrainIdle.Data;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace TrainIdle.EditorTools
{
    /// <summary>Finds building kits, stations and backgrounds, and makes the example kit (its drawings are in Art/Buildings/Example).</summary>
    public static class BuildingContent
    {
        public const string ArtDir = "Assets/_Project/Art/Buildings";
        public const string ExampleArtDir = ArtDir + "/Example";
        public const string KitDir = "Assets/_Project/Data/Buildings";
        public const string ExampleKitPath = KitDir + "/Buildings_Example.asset";

        public static List<BuildingKitDef> Kits() => All<BuildingKitDef>();
        public static List<StationDef> Stations() => All<StationDef>();
        public static List<ParallaxBackgroundDef> Backgrounds() => All<ParallaxBackgroundDef>();

        private static List<T> All<T>() where T : Object
        {
            List<T> list = new List<T>();
            foreach (string guid in AssetDatabase.FindAssets("t:" + typeof(T).Name))
            {
                T o = AssetDatabase.LoadAssetAtPath<T>(AssetDatabase.GUIDToAssetPath(guid));
                if (o != null) list.Add(o);
            }
            list.Sort((a, b) => EditorUtility.NaturalCompare(a.name, b.name));
            return list;
        }

        /// <summary>A parallax layer with a street for every town: a little behind the rails, houses close together in the middle.</summary>
        /// <param name="back">A second row behind the first: slower, a little darker and with more room between the houses.</param>
        public static ParallaxLayerDef HouseLayer(BuildingKitDef kit, bool back = false) => new ParallaxLayerDef
        {
            name = back ? "Houses (back row)" : "Houses", mode = ParallaxLayerMode.Scatter, buildings = kit,
            parallax = back ? 0.68f : 0.86f, y = back ? 63f : 60f, gap = back ? 8f : 0f, gapMax = 26f, blockMin = 1, blockMax = back ? 6 : 5, lotMin = back ? 20f : 40f, lotMax = back ? 150f : 260f, edgeGap = back ? 400f : 600f,
            tint = back ? new Color(0.82f, 0.76f, 0.82f) : Color.white,
            town = true, townDensity = true, townInside = 1f, townOutside = 0f, townRange = back ? 1800f : 2200f, growWithTown = true, shadeJitter = 0.04f, seed = UnityEngine.Random.Range(1, 9999),
        };

        /// <summary>Every (background, layer number) that draws this kit.</summary>
        public static List<(ParallaxBackgroundDef background, int layer)> LayersWith(BuildingKitDef kit)
        {
            List<(ParallaxBackgroundDef, int)> list = new List<(ParallaxBackgroundDef, int)>();
            if (kit == null) return list;
            foreach (ParallaxBackgroundDef b in Backgrounds())
                for (int i = 0; i < b.layers.Count; i++)
                    if (b.layers[i] != null && b.layers[i].buildings == kit) list.Add((b, i));
            return list;
        }

        /// <summary>Adds a house layer to a background at its depth (after everything slower, before the ground). Returns its number.</summary>
        public static int AddHouseLayer(ParallaxBackgroundDef background, BuildingKitDef kit, bool back = false)
        {
            Undo.RecordObject(background, "Add houses");
            ParallaxLayerDef layer = HouseLayer(kit, back);
            int at = 0;
            for (int i = 0; i < background.layers.Count; i++)
            {
                ParallaxLayerDef l = background.layers[i];
                if (l == null || l.inFrontOfTrain || l.isGround) break;
                if (l.mode == ParallaxLayerMode.Stretch || l.parallax <= layer.parallax) at = i + 1;
            }
            background.layers.Insert(at, layer);
            background.MarkChanged();
            EditorUtility.SetDirty(background);
            return at;
        }

        /// <summary>All sprites in the dragged objects (sprites, sliced sheets, folders), in natural order.</summary>
        public static List<Sprite> SpritesIn(IEnumerable<Object> objects)
        {
            List<Sprite> list = new List<Sprite>();
            void AddFrom(string path)
            {
                foreach (Sprite s in AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().OrderBy(s => s.name, Comparer<string>.Create(EditorUtility.NaturalCompare)))
                    if (!list.Contains(s)) list.Add(s);
            }
            foreach (Object o in objects)
            {
                if (o is Sprite s) { if (!list.Contains(s)) list.Add(s); continue; }
                string path = AssetDatabase.GetAssetPath(o);
                if (string.IsNullOrEmpty(path)) continue;
                if (AssetDatabase.IsValidFolder(path))
                    foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { path })) AddFrom(AssetDatabase.GUIDToAssetPath(guid));
                else if (o is Texture2D) AddFrom(path);
            }
            return list;
        }

        public static void EnsureFolder(string folder)
        {
            if (AssetDatabase.IsValidFolder(folder)) return;
            string parent = Path.GetDirectoryName(folder)?.Replace('\\', '/');
            if (!string.IsNullOrEmpty(parent)) EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(folder));
        }

        public static BuildingKitDef CreateKit(string path)
        {
            EnsureFolder(Path.GetDirectoryName(path)?.Replace('\\', '/'));
            BuildingKitDef kit = ScriptableObject.CreateInstance<BuildingKitDef>();
            AssetDatabase.CreateAsset(kit, AssetDatabase.GenerateUniqueAssetPath(path));
            return kit;
        }

        // ------------------------------------------------------------------ Example kit

        private sealed class Example
        {
            public string File;
            public BuildingPartKind Kind;
            public string Styles = "";
            public Vector2Int Border;
            public Action<BuildingPart> Set;
        }

        private static readonly Example[] Examples =
        {
            new Example { File = "Ground_Plaster", Kind = BuildingPartKind.GroundFloor, Styles = "plaster", Border = new Vector2Int(4, 4), Set = p => p.colour = BuildingColour.Walls },
            new Example { File = "Ground_Brick", Kind = BuildingPartKind.GroundFloor, Styles = "brick", Border = new Vector2Int(4, 4) },
            new Example { File = "Ground_Wood", Kind = BuildingPartKind.GroundFloor, Styles = "wood", Border = new Vector2Int(4, 4) },
            new Example { File = "Ground_Stone", Kind = BuildingPartKind.GroundFloor, Styles = "plaster,brick", Border = new Vector2Int(4, 4), Set = p => p.often = 0.6f },
            new Example { File = "Floor_Plaster", Kind = BuildingPartKind.Floor, Styles = "plaster", Border = new Vector2Int(4, 4), Set = p => p.colour = BuildingColour.Walls },
            new Example { File = "Floor_Brick", Kind = BuildingPartKind.Floor, Styles = "brick", Border = new Vector2Int(4, 4) },
            new Example { File = "Floor_Wood", Kind = BuildingPartKind.Floor, Styles = "wood", Border = new Vector2Int(4, 4) },
            new Example { File = "Roof_Tiles", Kind = BuildingPartKind.Roof, Styles = "plaster,brick", Border = new Vector2Int(14, 14), Set = p => { p.overhang = 3; p.overlap = 2; p.colour = BuildingColour.Roofs; } },
            new Example { File = "Roof_Gable", Kind = BuildingPartKind.Roof, Styles = "plaster,wood", Set = p => { p.overhang = 3; p.overlap = 1; p.colour = BuildingColour.Roofs; p.maxFloors = 2; } },
            new Example { File = "Roof_Shingles", Kind = BuildingPartKind.Roof, Styles = "wood", Border = new Vector2Int(10, 10), Set = p => { p.overhang = 3; p.overlap = 2; } },
            new Example { File = "Roof_Flat", Kind = BuildingPartKind.Roof, Styles = "brick", Border = new Vector2Int(4, 4), Set = p => { p.overhang = 1; p.often = 0.7f; } },
            new Example { File = "Door_Wood", Kind = BuildingPartKind.Door, Styles = "" },
            new Example { File = "Door_Green", Kind = BuildingPartKind.Door, Styles = "plaster,brick" },
            new Example { File = "Door_Shop", Kind = BuildingPartKind.Door, Styles = "brick", Set = p => p.canFlip = false },
            new Example { File = "Window_Small", Kind = BuildingPartKind.Window, Styles = "wood,plaster" },
            new Example { File = "Window_Shutters", Kind = BuildingPartKind.Window, Styles = "plaster" },
            new Example { File = "Window_Tall", Kind = BuildingPartKind.Window, Styles = "brick" },
            new Example { File = "Chimney_Brick", Kind = BuildingPartKind.OnRoof, Styles = "plaster,brick", Set = p => { p.share = 0.5f; p.overlap = 4; } },
            new Example { File = "Chimney_Smoke", Kind = BuildingPartKind.OnRoof, Styles = "wood,plaster", Set = p => { p.share = 0.35f; p.overlap = 4; } },
            new Example { File = "Sign_Shop", Kind = BuildingPartKind.OnWall, Styles = "wood", Set = p => { p.spot = BuildingWallSpot.OverDoor; p.share = 0.35f; p.raise = 1; p.canFlip = false; } },
            new Example { File = "Awning_Striped", Kind = BuildingPartKind.OnWall, Styles = "brick,plaster", Set = p => { p.spot = BuildingWallSpot.OverDoor; p.share = 0.35f; p.overlap = 3; } },
            new Example { File = "Lantern", Kind = BuildingPartKind.OnWall, Styles = "", Set = p => { p.spot = BuildingWallSpot.BesideDoor; p.share = 0.3f; } },
            new Example { File = "Flowerbox", Kind = BuildingPartKind.OnWall, Styles = "plaster,wood", Set = p => { p.spot = BuildingWallSpot.UnderWindows; p.share = 0.3f; p.most = 0; p.overlap = 1; } },
            new Example { File = "Barrel", Kind = BuildingPartKind.Beside, Styles = "wood,brick", Set = p => p.share = 0.2f },
            new Example { File = "Crates", Kind = BuildingPartKind.Beside, Styles = "wood,brick", Set = p => p.share = 0.15f },
            new Example { File = "Fence", Kind = BuildingPartKind.Beside, Styles = "wood,plaster", Set = p => p.share = 0.25f },
            new Example { File = "Bush", Kind = BuildingPartKind.Beside, Styles = "", Set = p => p.share = 0.25f },
            new Example { File = "WaterTower", Kind = BuildingPartKind.WholeHouse, Styles = "", Set = p => p.onePerTown = true },
            new Example { File = "Church", Kind = BuildingPartKind.WholeHouse, Styles = "", Set = p => { p.onePerTown = true; p.canFlip = false; } },
        };

        [MenuItem("TrainIdle/Art/Create Example Building Kit", priority = 47)]
        public static void CreateExampleMenu()
        {
            BuildingKitDef kit = CreateExample();
            if (kit != null) BuildingMakerWindow.Open(kit);
        }

        /// <summary>Makes Buildings_Example from the drawings in Art/Buildings/Example. An existing one is returned as it is.</summary>
        public static BuildingKitDef CreateExample()
        {
            BuildingKitDef old = AssetDatabase.LoadAssetAtPath<BuildingKitDef>(ExampleKitPath);
            if (old != null) return old;
            if (!AssetDatabase.IsValidFolder(ExampleArtDir))
            {
                Debug.LogWarning($"[TrainIdle] The example drawings aren't in {ExampleArtDir}.");
                return null;
            }
            BuildingKitDef kit = CreateKit(ExampleKitPath);
            kit.styles = new List<string> { "plaster", "brick", "wood" };
            kit.wallColours = new List<Color> { Color.white, new Color(1f, 0.90f, 0.78f), new Color(0.86f, 0.92f, 0.95f), new Color(1f, 0.84f, 0.80f), new Color(0.88f, 0.94f, 0.80f) };
            kit.roofColours = new List<Color> { Color.white, new Color(0.78f, 0.72f, 0.86f), new Color(0.90f, 0.95f, 0.72f), new Color(1f, 0.92f, 0.78f) };
            foreach (Example e in Examples)
            {
                Sprite s = ImportExample(e.File, e.Border);
                if (s == null) continue;
                BuildingPart p = kit.AddPart(s, e.Kind);
                p.name = e.File.Replace('_', ' ');
                p.styles = e.Styles.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries).ToList();
                p.width = e.Border.x + e.Border.y > 0 ? BuildingPartWidth.RepeatMiddle : BuildingPartWidth.OnePiece;
                e.Set?.Invoke(p);
                for (int f = 1; f < 12; f++)
                {
                    string frame = $"{e.File}_{f}";
                    if (!File.Exists($"{ExampleArtDir}/{frame}.png")) break;
                    p.anim.frames.Add(ImportExample(frame, Vector2Int.zero));
                    p.anim.fps = 5f;
                }
            }
            kit.MarkChanged();
            EditorUtility.SetDirty(kit);
            AssetDatabase.SaveAssets();
            return kit;
        }

        private static Sprite ImportExample(string file, Vector2Int border)
        {
            string path = $"{ExampleArtDir}/{file}.png";
            TextureImporter ti = AssetImporter.GetAtPath(path) as TextureImporter;
            if (ti == null) return null;
            Vector4 b = new Vector4(border.x, 0f, border.y, 0f);
            if (ti.spriteBorder != b)
            {
                PixelArtSpritePostprocessor.ConfigureAsPixelArtSprite(ti, b);
                ti.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }
    }

    /// <summary>A repainted sprite shows up on every house right away.</summary>
    public sealed class BuildingSpriteWatcher : AssetPostprocessor
    {
        private static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
        {
            bool textures = false;
            foreach (string path in imported)
                if (path.EndsWith(".png", StringComparison.OrdinalIgnoreCase) || path.EndsWith(".psd", StringComparison.OrdinalIgnoreCase)
                    || path.EndsWith(".aseprite", StringComparison.OrdinalIgnoreCase) || path.EndsWith(".ase", StringComparison.OrdinalIgnoreCase)) { textures = true; break; }
            if (!textures) return;
            BuildingPixels.Forget();
            // Only kits that are in memory have houses on screen.
            foreach (BuildingKitDef kit in Resources.FindObjectsOfTypeAll<BuildingKitDef>()) kit.MarkChanged();
        }
    }

    /// <summary>Little pictures of a kit's houses for lists.</summary>
    public static class BuildingThumbs
    {
        private sealed class Thumb
        {
            public int Version;
            public Texture2D Texture;
            public readonly List<Sprite> Sprites = new List<Sprite>();
        }

        private static readonly Dictionary<BuildingKitDef, Thumb> Cache = new Dictionary<BuildingKitDef, Thumb>();

        static BuildingThumbs() => AssemblyReloadEvents.beforeAssemblyReload += () =>
        {
            foreach (Thumb t in Cache.Values) BuildingBaker.Destroy(t.Texture, t.Sprites);
            Cache.Clear();
        };

        /// <summary>One house of the kit, or null when it makes none.</summary>
        public static Sprite Of(BuildingKitDef kit)
        {
            if (kit == null) return null;
            if (Cache.TryGetValue(kit, out Thumb t) && t.Version == kit.Version) return t.Sprites.Count > 0 ? t.Sprites[0] : null;
            if (t == null) Cache[kit] = t = new Thumb();
            else BuildingBaker.Destroy(t.Texture, t.Sprites);
            t.Version = kit.Version;
            BuildingPlan plan = BuildingGenerator.Make(kit, 3);
            if (plan == null)
            {
                BuildingPart whole = kit.parts.Find(p => p != null && p.Usable && p.kind == BuildingPartKind.WholeHouse);
                if (whole != null) plan = BuildingGenerator.Whole(whole, null);
            }
            t.Texture = plan != null ? BuildingBaker.Bake(kit, new[] { plan }, t.Sprites, true) : null;
            return t.Sprites.Count > 0 ? t.Sprites[0] : null;
        }
    }
}
