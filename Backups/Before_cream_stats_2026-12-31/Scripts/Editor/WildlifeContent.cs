using System.Collections.Generic;
using System.IO;
using System.Linq;
using TrainIdle.Data;
using TrainIdle.Game.UI;
using UnityEditor;
using UnityEngine;
using Image = UnityEngine.UI.Image;

namespace TrainIdle.EditorTools
{
    /// <summary>
    /// Wildlife set-up: the station birds (Pigeon, Sparrow critters + the default Station Wildlife settings), the bird
    /// view on the strip's station, ready-made ambient parallax layers (far birds in a V, crows, butterflies) and the
    /// extra rail / sleeper looks. Everything it makes is an ordinary asset you can edit or replace.
    /// Art lives in Assets/_Project/Art/Wildlife and Art/Parallax/Track (one PNG per frame; swap any of them).
    /// </summary>
    public static class WildlifeContent
    {
        public const string ArtDir = "Assets/_Project/Art/Wildlife";
        public const string TrackArtDir = "Assets/_Project/Art/Parallax/Track";
        public const string DataDir = "Assets/_Project/Data/Wildlife";
        public const string DefaultSettingsPath = DataDir + "/Wildlife_StationBirds.asset";
        public const string PigeonPath = DataDir + "/Critter_Pigeon.asset";
        public const string SparrowPath = DataDir + "/Critter_Sparrow.asset";
        public static readonly string[] AmbientKinds = { "Far birds", "Crows", "Butterflies", "Front butterflies" };

        [MenuItem("TrainIdle/Art/Wildlife/Create Wildlife Content", priority = 47)]
        public static void CreateFromMenu()
        {
            string report = EnsureAll(addAmbientToAutumnForest: true);
            Debug.Log("[TrainIdle] Wildlife: " + report);
            EditorUtility.DisplayDialog("Wildlife", report, "OK");
        }

        /// <summary>Creates whatever is missing (never overwrites your edits) and wires the strip. Returns a report.</summary>
        public static string EnsureAll(bool addAmbientToAutumnForest)
        {
            List<string> done = new List<string>();
            ParallaxContent.EnsureFolder(DataDir);
            CritterDef pigeon = EnsurePigeon(done);
            CritterDef sparrow = EnsureSparrow(done);
            StationWildlifeDef settings = EnsureSettings(pigeon, sparrow, done);
            done.Add(InstallInStrip(settings));
            if (addAmbientToAutumnForest) done.Add(AddAmbientLayers(AssetDatabase.LoadAssetAtPath<ParallaxBackgroundDef>(ParallaxContent.AutumnForestPath)));
            AssetDatabase.SaveAssets();
            return string.Join("\n", done.Where(d => !string.IsNullOrEmpty(d)));
        }

        // ------------------------------------------------------------------ Critters

        public static Sprite Art(string name)
        {
            foreach (string dir in new[] { ArtDir, TrackArtDir })
            {
                string p = dir + "/" + name + ".png";
                Sprite s = AssetDatabase.LoadAssetAtPath<Sprite>(p);
                if (s != null) return s;
                if (File.Exists(p))
                {
                    if (AssetImporter.GetAtPath(p) is TextureImporter ti && ti.textureType != TextureImporterType.Sprite)
                    {
                        PixelArtSpritePostprocessor.ConfigureAsPixelArtSprite(ti);
                        ti.SaveAndReimport();
                    }
                    s = AssetDatabase.LoadAssetAtPath<Sprite>(p);
                    if (s != null) return s;
                }
            }
            return null;
        }

        private static CritterAnim Anim(float fps, bool loop, params string[] frames) =>
            new CritterAnim { fps = fps, loop = loop, frames = frames.Select(Art).Where(s => s != null).ToList() };

        private static CritterDef EnsurePigeon(List<string> done)
        {
            CritterDef c = AssetDatabase.LoadAssetAtPath<CritterDef>(PigeonPath);
            if (c != null) return c;
            c = ScriptableObject.CreateInstance<CritterDef>();
            c.displayName = "Pigeon";
            c.idle = Anim(4f, true, "Spr_Pigeon_Idle_0", "Spr_Pigeon_Idle_0", "Spr_Pigeon_Idle_0", "Spr_Pigeon_Idle_0",
                "Spr_Pigeon_Idle_0", "Spr_Pigeon_Idle_0", "Spr_Pigeon_Idle_0", "Spr_Pigeon_Idle_1");
            c.fidgets = new List<CritterAnim>
            {
                Anim(8f, false, "Spr_Pigeon_Peck_0", "Spr_Pigeon_Peck_1", "Spr_Pigeon_Peck_0", "Spr_Pigeon_Peck_1", "Spr_Pigeon_Peck_0"),
                Anim(4f, false, "Spr_Pigeon_Look_0", "Spr_Pigeon_Look_0", "Spr_Pigeon_Look_0", "Spr_Pigeon_Look_0", "Spr_Pigeon_Look_0", "Spr_Pigeon_Look_0"),
            };
            c.fidgetEveryMin = 1.5f; c.fidgetEveryMax = 5f;
            c.fly = Anim(12f, true, "Spr_Pigeon_Fly_0", "Spr_Pigeon_Fly_1", "Spr_Pigeon_Fly_2", "Spr_Pigeon_Fly_1");
            c.spritesFaceRight = true;
            c.scale = 2f;
            c.shadeJitter = 0.08f;
            c.reactMin = 0.05f; c.reactMax = 0.6f;
            c.speedMin = 110f; c.speedMax = 160f;
            c.climb = 0.8f; c.takeoffTime = 0.4f; c.wobble = 3f; c.wobbleRate = 2.2f;
            c.landingSpeed = 85f;
            AssetDatabase.CreateAsset(c, PigeonPath);
            done.Add("made Critter_Pigeon");
            return c;
        }

        private static CritterDef EnsureSparrow(List<string> done)
        {
            CritterDef c = AssetDatabase.LoadAssetAtPath<CritterDef>(SparrowPath);
            if (c != null) return c;
            c = ScriptableObject.CreateInstance<CritterDef>();
            c.displayName = "Sparrow";
            c.idle = Anim(2f, true, "Spr_Sparrow_Idle_0");
            c.fidgets = new List<CritterAnim>
            {
                Anim(10f, false, "Spr_Sparrow_Peck_0", "Spr_Sparrow_Idle_0", "Spr_Sparrow_Peck_0", "Spr_Sparrow_Idle_0"),
                Anim(8f, false, "Spr_Sparrow_Hop_0", "Spr_Sparrow_Hop_0"),
            };
            c.fidgetEveryMin = 0.6f; c.fidgetEveryMax = 2.5f;
            c.fly = Anim(16f, true, "Spr_Sparrow_Fly_0", "Spr_Sparrow_Fly_1", "Spr_Sparrow_Fly_2", "Spr_Sparrow_Fly_1");
            c.spritesFaceRight = true;
            c.scale = 2f;
            c.shadeJitter = 0.06f;
            c.reactMin = 0f; c.reactMax = 0.3f;
            c.speedMin = 140f; c.speedMax = 200f;
            c.climb = 1.1f; c.takeoffTime = 0.25f; c.wobble = 4f; c.wobbleRate = 3.5f;
            c.landingSpeed = 110f;
            AssetDatabase.CreateAsset(c, SparrowPath);
            done.Add("made Critter_Sparrow");
            return c;
        }

        private static StationWildlifeDef EnsureSettings(CritterDef pigeon, CritterDef sparrow, List<string> done)
        {
            StationWildlifeDef d = AssetDatabase.LoadAssetAtPath<StationWildlifeDef>(DefaultSettingsPath);
            if (d != null) return d;
            d = ScriptableObject.CreateInstance<StationWildlifeDef>();
            d.species = new List<CritterDef> { pigeon, sparrow };
            d.weights = new List<float> { 0.6f, 0.4f };
            d.mixSpecies = false;
            d.presence = 0.85f;
            d.birdsMin = 2; d.birdsMax = 5;
            d.perches = new List<Vector2>(StationWildlifeDef.DefaultPerches);
            AssetDatabase.CreateAsset(d, DefaultSettingsPath);
            done.Add("made Wildlife_StationBirds (default station birds)");
            return d;
        }

        // ------------------------------------------------------------------ Strip

        /// <summary>Puts a StationWildlifeView + "Birds" layer on the strip prefab's station and wires it to the strip.</summary>
        public static string InstallInStrip(StationWildlifeDef settings)
        {
            string path = ParallaxContent.StripPrefabPath;
            if (!File.Exists(path)) return path + " not found.";
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            string report;
            try
            {
                BottomStripWorldView strip = root.GetComponent<BottomStripWorldView>();
                if (strip == null) return "Strip has no BottomStripWorldView.";
                SerializedObject so = new SerializedObject(strip);
                StationVisualView station = so.FindProperty("stationView").objectReferenceValue as StationVisualView;
                if (station == null) station = root.GetComponentInChildren<StationVisualView>(true);
                if (station == null) return "Strip has no station view.";
                RectTransform sRoot = station.RootRect;
                Transform t = sRoot.Find("Birds");
                RectTransform birds = t != null ? (RectTransform)t : (RectTransform)new GameObject("Birds", typeof(RectTransform)).transform;
                if (t == null) birds.SetParent(sRoot, false);
                birds.anchorMin = Vector2.zero; birds.anchorMax = Vector2.one;
                birds.pivot = Vector2.zero;
                birds.offsetMin = Vector2.zero; birds.offsetMax = Vector2.zero;
                birds.SetAsLastSibling();
                bool had = sRoot.TryGetComponent(out StationWildlifeView view);
                if (!had) view = sRoot.gameObject.AddComponent<StationWildlifeView>();
                SerializedObject vso = new SerializedObject(view);
                if (vso.FindProperty("settings").objectReferenceValue == null) vso.FindProperty("settings").objectReferenceValue = settings;
                vso.FindProperty("building").objectReferenceValue = station.BuildingImage;
                vso.FindProperty("birdLayer").objectReferenceValue = birds;
                vso.ApplyModifiedPropertiesWithoutUndo();
                so.FindProperty("stationWildlife").objectReferenceValue = view;
                so.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(root, path);
                report = had ? "strip station birds: already set up (re-wired)" : "strip: added station birds (StationWildlifeView on the station)";
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
            return report;
        }

        // ------------------------------------------------------------------ Ambient parallax layers

        /// <summary>A ready-made wildlife layer with its sprites, or null when the art is missing.</summary>
        public static ParallaxLayerDef MakeAmbientLayer(string kind)
        {
            ParallaxLayerDef l;
            switch (kind)
            {
                case "Far birds":
                {
                    Sprite a = Art("Spr_FarBird_0"), b = Art("Spr_FarBird_1"), c = Art("Spr_FarBird_2");
                    if (a == null) return null;
                    l = new ParallaxLayerDef { name = "Far birds", sprite = a, variants = new List<Sprite> { b, c, b } };
                    ParallaxSimulatorWindow.ApplyOccasionalPreset(l, "Far birds (V)");
                    l.shadeJitter = 0.05f;
                    break;
                }
                case "Crows":
                {
                    Sprite a = Art("Spr_Crow_Fly_0"), b = Art("Spr_Crow_Fly_1"), c = Art("Spr_Crow_Fly_2");
                    if (a == null) return null;
                    l = new ParallaxLayerDef { name = "Crows", sprite = a, variants = new List<Sprite> { b, c, b } };
                    ParallaxSimulatorWindow.ApplyOccasionalPreset(l, "Crows");
                    l.spritesFaceRight = true;
                    break;
                }
                case "Butterflies":
                case "Front butterflies":
                {
                    string[] colours = { "Orange", "White", "Blue" };
                    List<Sprite> open = colours.Select(n => Art($"Spr_Butterfly_{n}_0")).ToList();
                    if (open[0] == null) return null;
                    l = new ParallaxLayerDef { name = kind, sprite = open[0], variants = open.Skip(1).ToList(), weights = new List<float> { 1f, 1f, 0.6f } };
                    ParallaxSimulatorWindow.ApplyOccasionalPreset(l, "Butterflies");
                    // Each colour flaps on its own (per-sprite animation), starting at a random point.
                    l.spriteAnims = colours.Select(n => new ParallaxSpriteAnim
                    {
                        frames = new List<Sprite> { Art($"Spr_Butterfly_{n}_1") },
                        fps = 7f, randomStart = true,
                    }).ToList();
                    l.pick = ParallaxPickMode.Random;
                    l.faceMovement = false;
                    if (kind == "Front butterflies")
                    {
                        l.inFrontOfTrain = true;
                        l.parallax = 1.25f; l.y = 14f; l.yJitter = 10f;
                        l.intervalMin = 25f; l.intervalMax = 60f; l.maxActive = 1; l.groupMax = 1;
                        l.scale = 2f;
                    }
                    else
                    {
                        l.isGround = true;
                    }
                    break;
                }
                default:
                    return null;
            }
            return l;
        }

        /// <summary>Adds the ambient wildlife layers to a background (skips ones it already has by name).</summary>
        public static string AddAmbientLayers(ParallaxBackgroundDef def)
        {
            if (def == null) return "AutumnForest background not found (ambient layers skipped)";
            Undo.RecordObject(def, "Add wildlife layers");
            List<string> added = new List<string>();
            foreach (string kind in new[] { "Far birds", "Crows", "Butterflies" })
            {
                if (def.layers.Any(x => x != null && x.name == kind)) continue;
                ParallaxLayerDef l = MakeAmbientLayer(kind);
                if (l == null) continue;
                def.layers.Insert(InsertIndex(def, l), l);
                added.Add(kind);
            }
            if (added.Count == 0) return $"{def.DisplayName}: wildlife layers already there";
            EditorUtility.SetDirty(def);
            return $"{def.DisplayName}: added {string.Join(", ", added)}";
        }

        /// <summary>Same depth rule as the simulator's Add layer.</summary>
        public static int InsertIndex(ParallaxBackgroundDef def, ParallaxLayerDef layer)
        {
            if (layer.inFrontOfTrain) return def.layers.Count;
            int at = 0;
            if (layer.isGround)
            {
                for (int i = 0; i < def.layers.Count; i++)
                    if (def.layers[i] != null && !def.layers[i].inFrontOfTrain) at = i + 1;
                return at;
            }
            for (int i = 0; i < def.layers.Count; i++)
            {
                ParallaxLayerDef l = def.layers[i];
                if (l == null || l.inFrontOfTrain || l.isGround) break;
                if (l.mode == ParallaxLayerMode.Stretch || l.parallax <= layer.parallax) at = i + 1;
            }
            return at;
        }
    }
}
