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
    /// Parallax setup helpers: the AutumnForest example (sprites from the old TrainIdler project), creating a
    /// background from a folder of PNGs, and installing the layered view into the bottom strip prefab.
    /// </summary>
    public static class ParallaxContent
    {
        public const string ParallaxArtDir = "Assets/_Project/Art/Parallax";
        public const string ParallaxDataDir = "Assets/_Project/Data/Parallax";
        public const string AutumnForestPath = ParallaxDataDir + "/Parallax_AutumnForest.asset";
        public const string StripPrefabPath = "Assets/_Project/Prefabs/World/PF_BottomTrainStrip.prefab";

        [MenuItem("TrainIdle/Art/Create AutumnForest Parallax Example", priority = 46)]
        public static void CreateAutumnForestFromMenu()
        {
            ParallaxBackgroundDef def = EnsureAutumnForest(overwrite: false);
            if (def == null) return;
            InstallInStrip(def);
            Selection.activeObject = def;
            Debug.Log("[TrainIdle] AutumnForest parallax background created and set as the strip's background.");
        }

        // ------------------------------------------------------------------ Example

        /// <summary>The AutumnForest set as an example background (layer values are a starting point to tune).</summary>
        public static ParallaxBackgroundDef EnsureAutumnForest(bool overwrite)
        {
            string dir = ParallaxArtDir + "/AutumnForest";
            if (!AssetDatabase.IsValidFolder(dir))
            {
                Debug.LogError($"[TrainIdle] {dir} is missing: copy the AutumnForest PNGs there first.");
                return null;
            }
            EnsureFolder(ParallaxDataDir);
            ParallaxBackgroundDef def = AssetDatabase.LoadAssetAtPath<ParallaxBackgroundDef>(AutumnForestPath);
            bool isNew = def == null;
            if (isNew)
            {
                def = ScriptableObject.CreateInstance<ParallaxBackgroundDef>();
                AssetDatabase.CreateAsset(def, AutumnForestPath);
            }
            if (!isNew && !overwrite && def.layers.Count > 0) return def;

            SerializedObject so = new SerializedObject(def);
            so.FindProperty("id").stringValue = "parallax_autumn_forest";
            so.FindProperty("displayName").stringValue = "Autumn Forest";
            so.FindProperty("description").stringValue = "Example background from the TrainIdler AutumnForest set.";
            so.ApplyModifiedPropertiesWithoutUndo();

            Sprite S(string file) => LoadSprites($"{dir}/{file}.png").FirstOrDefault();
            List<Sprite> clouds2 = LoadSprites($"{dir}/Clouds2.png");
            Sprite sky = AssetDatabase.LoadAssetAtPath<Sprite>(ParallaxArtDir + "/PlaceholderSky.png");

            def.pixelScale = 1f;
            def.backgroundColor = new Color(0f, 0f, 0f, 0f);
            def.layers = new List<ParallaxLayerDef>
            {
                L("Sky", sky, ParallaxLayerMode.Stretch, 0f, 0f, 0f),
                Scatter("Small clouds", clouds2, 150f, 0.01f, 3f, 60f, 260f, seed: 3),
                L("Big clouds", S("Clouds1"), ParallaxLayerMode.Tile, 0.02f, 6f, 140f, gap: 160f),
                L("Back mountains", S("BackMountains"), ParallaxLayerMode.Tile, 0.04f, 0f, 70f, gap: 40f),
                L("Front mountains", S("FrontMountains"), ParallaxLayerMode.Tile, 0.08f, 0f, 62f),
                L("Front mountains 2", S("FrontMountains2"), ParallaxLayerMode.Tile, 0.12f, 0f, 56f, gap: 30f, offset: 200f),
                L("Forest far", S("ForestParallax3"), ParallaxLayerMode.Tile, 0.2f, 0f, 60f),
                L("Forest mid", S("ForestParallax2"), ParallaxLayerMode.Tile, 0.28f, 0f, 54f, flip: true),
                L("Forest near", S("ForestParallax1"), ParallaxLayerMode.Tile, 0.36f, 0f, 48f),
                L("Plains", S("Plains"), ParallaxLayerMode.Tile, 0.5f, 0f, 44f),
                L("Bushes", S("Bushes"), ParallaxLayerMode.Tile, 0.7f, 0f, 46f, gap: 120f),
                L("Telegraph poles", S("Poles"), ParallaxLayerMode.Tile, 0.9f, 0f, 58f, gap: 0f, enabled: false),
                L("Foreground bushes", S("Bushes"), ParallaxLayerMode.Tile, 1.4f, 0f, 2f, gap: 520f, front: true, enabled: false),
            };
            def.MarkChanged();
            EditorUtility.SetDirty(def);
            AssetDatabase.SaveAssets();
            ProjectTools.RebuildDatabase();
            return def;
        }

        private static ParallaxLayerDef L(string name, Sprite sprite, ParallaxLayerMode mode, float parallax, float drift, float y,
            float gap = 0f, float offset = 0f, bool flip = false, bool front = false, bool enabled = true) => new ParallaxLayerDef
        {
            name = name, sprite = sprite, mode = mode, parallax = parallax, drift = drift, y = y, gap = gap,
            startOffset = offset, flipAlternate = flip, inFrontOfTrain = front, enabled = enabled && sprite != null,
        };

        private static ParallaxLayerDef Scatter(string name, List<Sprite> sprites, float y, float parallax, float drift,
            float gap, float gapMax, int seed)
        {
            ParallaxLayerDef l = L(name, sprites.FirstOrDefault(), ParallaxLayerMode.Scatter, parallax, drift, y, gap);
            l.gapMax = gapMax;
            l.seed = seed;
            l.variants = sprites.Skip(1).ToList();
            return l;
        }

        // ------------------------------------------------------------------ From a folder

        /// <summary>
        /// A new background with one layer per sprite in a folder, in file-name order (rename files 01_Sky, 02_Clouds, …
        /// to control the order). Parallax speeds are guessed from the names and spread from far to near.
        /// </summary>
        public static ParallaxBackgroundDef CreateFromFolder(string folder, string assetPath)
        {
            List<string> pngs = Directory.GetFiles(folder, "*.png").Select(p => p.Replace('\\', '/')).OrderBy(p => p).ToList();
            if (pngs.Count == 0) return null;
            EnsureFolder(Path.GetDirectoryName(assetPath).Replace('\\', '/'));
            ParallaxBackgroundDef def = ScriptableObject.CreateInstance<ParallaxBackgroundDef>();
            AssetDatabase.CreateAsset(def, assetPath);
            SerializedObject so = new SerializedObject(def);
            so.FindProperty("id").stringValue = "parallax_" + Path.GetFileName(folder).ToLowerInvariant();
            so.FindProperty("displayName").stringValue = ObjectNames.NicifyVariableName(Path.GetFileName(folder));
            so.ApplyModifiedPropertiesWithoutUndo();

            for (int i = 0; i < pngs.Count; i++)
            {
                List<Sprite> sprites = LoadSprites(pngs[i]);
                if (sprites.Count == 0) continue;
                string name = Path.GetFileNameWithoutExtension(pngs[i]);
                string lower = name.ToLowerInvariant();
                float t = pngs.Count > 1 ? (float)i / (pngs.Count - 1) : 0.5f;
                ParallaxLayerDef layer = new ParallaxLayerDef
                {
                    name = ObjectNames.NicifyVariableName(name),
                    sprite = sprites[0],
                    variants = sprites.Skip(1).ToList(),
                    parallax = Mathf.Round(Mathf.Lerp(0.03f, 0.8f, t) * 100f) / 100f,
                    y = 48f,
                };
                if (lower.Contains("sky")) { layer.mode = ParallaxLayerMode.Stretch; layer.parallax = 0f; layer.y = 0f; }
                else if (lower.Contains("cloud")) { layer.parallax = 0.02f; layer.drift = 5f; layer.y = 140f; layer.gap = 120f; }
                else if (lower.Contains("mountain")) layer.y = 60f;
                if (sprites.Count > 1 && layer.mode == ParallaxLayerMode.Tile) { layer.mode = ParallaxLayerMode.Scatter; layer.gap = 40f; layer.gapMax = 300f; }
                def.layers.Add(layer);
            }
            def.MarkChanged();
            EditorUtility.SetDirty(def);
            AssetDatabase.SaveAssets();
            ProjectTools.RebuildDatabase();
            return def;
        }

        /// <summary>Every sprite in a PNG (sliced sheets give several; sorted by name).</summary>
        public static List<Sprite> LoadSprites(string path)
        {
            List<Sprite> list = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().OrderBy(s => s.name, new NaturalOrder()).ToList();
            return list;
        }

        private sealed class NaturalOrder : IComparer<string>
        {
            public int Compare(string a, string b) => EditorUtility.NaturalCompare(a ?? "", b ?? "");
        }

        // ------------------------------------------------------------------ Strip installation

        /// <summary>
        /// Makes sure the strip prefab has the layered view (ParallaxFill + ParallaxBack behind the ground, ParallaxFront
        /// in front of the train), wires it to BottomStripWorldView, and sets <paramref name="def"/> as the default
        /// background. The scene instance follows the prefab.
        /// </summary>
        public static bool InstallInStrip(ParallaxBackgroundDef def)
        {
            if (!File.Exists(StripPrefabPath))
            {
                Debug.LogError($"[TrainIdle] {StripPrefabPath} not found.");
                return false;
            }
            GameObject root = PrefabUtility.LoadPrefabContents(StripPrefabPath);
            try
            {
                BottomStripWorldView strip = root.GetComponent<BottomStripWorldView>();
                RectTransform rt = (RectTransform)root.transform;

                RectTransform fill = FindOrMakeLayerRoot(rt, "ParallaxFill");
                if (!fill.TryGetComponent(out Image fillImg)) fillImg = fill.gameObject.AddComponent<Image>();
                fillImg.raycastTarget = false;
                fillImg.color = new Color(0f, 0f, 0f, 0f);
                fill.SetSiblingIndex(0);

                RectTransform back = FindOrMakeLayerRoot(rt, "ParallaxBack");
                back.SetSiblingIndex(1);
                if (!back.TryGetComponent(out UnityEngine.UI.RectMask2D _)) back.gameObject.AddComponent<UnityEngine.UI.RectMask2D>();

                RectTransform front = FindOrMakeLayerRoot(rt, "ParallaxFront");
                if (!front.TryGetComponent(out UnityEngine.UI.RectMask2D _)) front.gameObject.AddComponent<UnityEngine.UI.RectMask2D>();
                Transform train = rt.Find("TrainVisual");
                Transform pickup = rt.Find("GroundPickup");
                int frontIndex = train != null ? train.GetSiblingIndex() + 1 : rt.childCount - 1;
                if (pickup != null) frontIndex = Mathf.Max(frontIndex, pickup.GetSiblingIndex() + 1);
                front.SetSiblingIndex(Mathf.Min(frontIndex, rt.childCount - 1));

                if (!back.TryGetComponent(out ParallaxBackgroundView view)) view = back.gameObject.AddComponent<ParallaxBackgroundView>();
                view.Configure(back, front, fillImg);
                view.SetBackground(def);
                WireGround(rt, view);
                if (strip != null)
                {
                    SerializedObject so = new SerializedObject(strip);
                    so.FindProperty("parallaxView").objectReferenceValue = view;
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
                PrefabUtility.SaveAsPrefabAsset(root, StripPrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }

            // Scene instance: clear stale overrides of the view's background so the prefab value shows.
            BottomStripWorldView sceneStrip = Object.FindFirstObjectByType<BottomStripWorldView>(FindObjectsInactive.Include);
            if (sceneStrip != null && sceneStrip.ParallaxView != null && sceneStrip.ParallaxView.Background != def)
            {
                sceneStrip.ParallaxView.SetBackground(def);
                EditorUtility.SetDirty(sceneStrip.ParallaxView);
                UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(sceneStrip.gameObject.scene);
            }
            if (Application.isPlaying && sceneStrip != null && sceneStrip.ParallaxView != null) sceneStrip.ParallaxView.SetBackground(def);
            return true;
        }

        /// <summary>
        /// Gives the strip prefab a ParallaxGround container (where Ground layers are drawn: over the station's base,
        /// under the train) and tells the view which built-in ground objects to hide when a background has its own ground.
        /// Returns a short report.
        /// </summary>
        public static string InstallGroundInStrip()
        {
            if (!File.Exists(StripPrefabPath)) return $"{StripPrefabPath} not found.";
            GameObject root = PrefabUtility.LoadPrefabContents(StripPrefabPath);
            string report;
            try
            {
                ParallaxBackgroundView view = root.GetComponentInChildren<ParallaxBackgroundView>(true);
                if (view == null) return "Strip has no parallax view yet (install a background first).";
                bool had = view.GroundRoot != null;
                WireGround((RectTransform)root.transform, view);
                PrefabUtility.SaveAsPrefabAsset(root, StripPrefabPath);
                report = had ? "Strip ground container: already there (re-wired)." : "Strip: added the ParallaxGround container for Ground layers.";
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
            return report;
        }

        private static void WireGround(RectTransform strip, ParallaxBackgroundView view)
        {
            RectTransform ground = FindOrMakeLayerRoot(strip, "ParallaxGround");
            if (!ground.TryGetComponent(out UnityEngine.UI.RectMask2D _)) ground.gameObject.AddComponent<UnityEngine.UI.RectMask2D>();
            Transform grass = strip.Find("GrassStrip");
            Transform pickup = strip.Find("GroundPickup");
            Transform train = strip.Find("TrainVisual");
            Transform anchor = grass != null ? grass : (pickup != null ? pickup : train);
            if (anchor != null)
            {
                int target = anchor.GetSiblingIndex();
                if (ground.GetSiblingIndex() < target) target--; // moving down the list shifts the anchor up by one
                ground.SetSiblingIndex(Mathf.Max(0, target));
            }
            List<GameObject> builtIn = new List<GameObject>();
            foreach (string name in new[] { "GrassStrip", "Ballast", "SleeperLayer", "SteelRail" })
            {
                Transform t = strip.Find(name);
                if (t != null) builtIn.Add(t.gameObject);
            }
            view.ConfigureGround(ground, builtIn);
            WireSmooth(strip, view);
            EditorUtility.SetDirty(view);
        }

        public const string SmoothMaterialPath = ParallaxArtDir + "/Mat_PixelArtSmooth.mat";

        /// <summary>The material for smooth (sub-pixel) pixel-art movement, made if missing.</summary>
        public static Material EnsureSmoothMaterial()
        {
            Material m = AssetDatabase.LoadAssetAtPath<Material>(SmoothMaterialPath);
            if (m != null) return m;
            Shader sh = Shader.Find("TrainIdle/UI/Pixel Art Smooth");
            if (sh == null) { Debug.LogWarning("[TrainIdle] Shader 'TrainIdle/UI/Pixel Art Smooth' not found: strip stays on whole-pixel steps."); return null; }
            EnsureFolder(ParallaxArtDir);
            m = new Material(sh) { name = "Mat_PixelArtSmooth" };
            AssetDatabase.CreateAsset(m, SmoothMaterialPath);
            return m;
        }

        /// <summary>
        /// Smooth scrolling in the strip: the parallax containers, the built-in ground, the station and the pickup get a
        /// nested canvas with Pixel Perfect off (the main canvas snaps to whole pixels) and the Pixel Art Smooth material.
        /// </summary>
        private static void WireSmooth(RectTransform strip, ParallaxBackgroundView view)
        {
            Material mat = EnsureSmoothMaterial();
            List<GameObject> extras = new List<GameObject>();
            foreach (string name in new[] { "StationDepot", "GroundPickup" })
            {
                Transform t = strip.Find(name);
                if (t != null) extras.Add(t.gameObject);
            }
            view.ConfigureSmooth(mat, extras);
            if (mat == null) return;
            List<GameObject> all = new List<GameObject>(extras);
            foreach (string name in new[] { "ParallaxBack", "ParallaxGround", "ParallaxFront", "GrassStrip", "Ballast", "SleeperLayer", "SteelRail" })
            {
                Transform t = strip.Find(name);
                if (t != null) all.Add(t.gameObject);
            }
            foreach (GameObject go in all)
            {
                Canvas c = go.GetComponent<Canvas>();
                if (c == null) c = go.AddComponent<Canvas>();
                c.overridePixelPerfect = true;
                c.pixelPerfect = false;
                if (go.GetComponent<UnityEngine.UI.GraphicRaycaster>() == null) go.AddComponent<UnityEngine.UI.GraphicRaycaster>();
                bool images = !go.name.StartsWith("Parallax"); // generated layers get it from the view
                if (!images) continue;
                foreach (Image img in go.GetComponentsInChildren<Image>(true))
                    if (img.material == img.defaultMaterial) img.material = mat;
            }
        }

        [MenuItem("TrainIdle/Art/Smooth Strip Scrolling (set up)", priority = 48)]
        public static void SetUpSmoothFromMenu() => Debug.Log("[TrainIdle] " + InstallGroundInStrip());

        private static RectTransform FindOrMakeLayerRoot(RectTransform parent, string name)
        {
            Transform t = parent.Find(name);
            RectTransform rt = t != null ? (RectTransform)t : (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            if (t == null) rt.SetParent(parent, false);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = Vector2.zero;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            return rt;
        }

        public static void EnsureFolder(string folderPath)
        {
            if (AssetDatabase.IsValidFolder(folderPath)) return;
            string parent = Path.GetDirectoryName(folderPath)?.Replace('\\', '/');
            string leaf = Path.GetFileName(folderPath);
            if (!string.IsNullOrEmpty(parent) && !AssetDatabase.IsValidFolder(parent)) EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, leaf);
        }
    }
}
