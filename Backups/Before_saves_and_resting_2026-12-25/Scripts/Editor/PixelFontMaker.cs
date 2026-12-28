using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using TrainIdle.Data;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TextCore;
using UnityEngine.TextCore.LowLevel;

namespace TrainIdle.EditorTools
{
    /// <summary>
    /// Turns a pixel font (.ttf / .otf) into a TextMeshPro font that stays sharp: every letter is stored at exactly its own
    /// pixel size, together with two looks (dark edge, dark outline). TrainIdle ▸ UI ▸ Pixel Font does it for the font
    /// selected in the Project window and puts it on every text of the game.
    /// </summary>
    public static class PixelFontMaker
    {
        public const string FontPath = "Assets/_Project/Fonts/QuestSquare.ttf";
        private const string ShaderName = "TrainIdle/UI/Pixel Text";
        private const string PrefabDir = "Assets/_Project/Prefabs";
        private const int AtlasSize = 512, Padding = 3;

        /// <summary>
        /// Signs the game uses that a pixel font often doesn't have, drawn like its letters: # = ink, the last row stands
        /// <c>up</c> pixels above the line the letters stand on.
        /// </summary>
        private static readonly (char sign, int up, string[] rows)[] Signs =
        {
            ('★', 0, new[] { "...#...", "...#...", "#######", ".#####.", "..###..", ".##.##.", ".#...#." }),
            ('✗', 1, new[] { "#...#", ".#.#.", "..#..", ".#.#.", "#...#" }),
            ('✓', 1, new[] { "....#", "...#.", "#.#..", ".#..." }),
            ('↻', 0, new[] { "..###.#", ".#...##", "#...###", "#......", "#.....#", ".#...#.", "..###.." }),
            ('▸', 1, new[] { "#..", "##.", "###", "##.", "#.." }),
            ('◂', 1, new[] { "..#", ".##", "###", ".##", "..#" }),
        };

        // ------------------------------------------------------------------ Menu

        [MenuItem("TrainIdle/UI/Pixel Font: Use The Selected Font Everywhere", priority = 22)]
        public static void UseSelected()
        {
            Font f = Selection.activeObject as Font;
            if (f == null)
            {
                EditorUtility.DisplayDialog("Pixel Font", "Select a pixel font (.ttf or .otf) in the Project window first.", "OK");
                return;
            }
            if (!EditorUtility.DisplayDialog("Pixel Font", $"Put \"{f.name}\" on every text of the game?\n\nAll prefabs and the open scene are changed and saved.", "Use it", "Cancel")) return;
            Debug.Log($"[TrainIdle] {UseEverywhere(f)}");
        }

        [MenuItem("TrainIdle/UI/Pixel Font: Use The Selected Font Everywhere", true)]
        private static bool CanUseSelected() => Selection.activeObject is Font && !EditorApplication.isPlayingOrWillChangePlaymode;

        /// <summary>Makes the TextMeshPro font, puts it in the theme and on every text. Returns what it did.</summary>
        public static string UseEverywhere(Font source)
        {
            UiTheme theme = AssetDatabase.LoadAssetAtPath<UiTheme>(WidgetHudBuilder.ThemeAssetPath);
            if (theme == null) return "No UI theme found.";
            Material oldEdge = theme.fontEdge, oldOutline = theme.fontOutline;
            if (!Make(source, out TMP_FontAsset font, out Material edge, out Material outline, theme.textEdge))
                return $"\"{source.name}\" could not be read. Turn on Include Font Data in its import settings.";
            SetTheme(theme, font, edge, outline);

            int count = 0;
            bool Swap(TMP_Text t)
            {
                if (t.font == font) return false;
                Material m = t.fontSharedMaterial, look = m != null && m == oldEdge ? edge : m != null && m == oldOutline ? outline : font.material;
                t.font = font;
                t.fontSharedMaterial = look;
                EditorUtility.SetDirty(t);
                count++;
                return true;
            }
            foreach (string path in PrefabPaths())
            {
                GameObject root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    bool changed = false;
                    foreach (TMP_Text t in root.GetComponentsInChildren<TMP_Text>(true)) changed |= Swap(t);
                    if (changed) PrefabUtility.SaveAsPrefabAsset(root, path);
                }
                finally
                {
                    PrefabUtility.UnloadPrefabContents(root);
                }
            }
            bool scene = false;
            foreach (TMP_Text t in Object.FindObjectsByType<TMP_Text>(FindObjectsInactive.Include, FindObjectsSortMode.None)) scene |= Swap(t);
            if (scene) EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            AssetDatabase.SaveAssets();
            return $"\"{font.name}\" is on {count} texts. Letters of another size than before: run TrainIdle ▸ UI ▸ Rebuild Widget UI, it fits the boxes to them.";
        }

        /// <summary>The theme's font: made from QuestSquare when there is none yet.</summary>
        public static void EnsureThemeFont(UiTheme theme)
        {
            if (theme == null || (theme.font != null && theme.fontEdge != null && theme.fontOutline != null)) return;
            Font source = AssetDatabase.LoadAssetAtPath<Font>(FontPath);
            if (source == null)
            {
                Debug.LogWarning($"[TrainIdle] {FontPath} not found: the texts keep TextMeshPro's own font.");
                return;
            }
            if (Make(source, out TMP_FontAsset font, out Material edge, out Material outline, theme.textEdge)) SetTheme(theme, font, edge, outline);
        }

        private static void SetTheme(UiTheme theme, TMP_FontAsset font, Material edge, Material outline)
        {
            theme.font = font;
            theme.fontEdge = edge;
            theme.fontOutline = outline;
            EditorUtility.SetDirty(theme);
            AssetDatabase.SaveAssetIfDirty(theme);

            // New TextMeshPro texts made by hand start with this font too.
            if (TMP_Settings.instance == null) return;
            SerializedObject so = new SerializedObject(TMP_Settings.instance);
            SerializedProperty p = so.FindProperty("m_defaultFontAsset");
            if (p == null || p.objectReferenceValue == font) return;
            p.objectReferenceValue = font;
            so.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssetIfDirty(TMP_Settings.instance);
        }

        public static IEnumerable<string> PrefabPaths() =>
            AssetDatabase.FindAssets("t:Prefab", new[] { PrefabDir }).Select(AssetDatabase.GUIDToAssetPath);

        // ------------------------------------------------------------------ Font asset

        /// <summary>
        /// Creates "&lt;name&gt; Pixel.asset" and its two looks next to the font, or updates them in place (what uses them keeps working).
        /// </summary>
        public static bool Make(Font source, out TMP_FontAsset font, out Material edge, out Material outline, Color edgeColor)
        {
            font = null; edge = null; outline = null;
            Shader shader = Shader.Find(ShaderName);
            int height = PixelHeight(source);
            if (source == null || shader == null || height <= 0) return false;

            TMP_FontAsset made = TMP_FontAsset.CreateFontAsset(source, height, Padding, GlyphRenderMode.RASTER, AtlasSize, AtlasSize, AtlasPopulationMode.Dynamic, false);
            if (made == null) return false;
            made.TryAddCharacters(CharactersOf(source, height));
            WholePixels(made);
            AddSigns(made);
            FitLines(made);
            made.boldStyle = 0f; // a pixel font has no in-between weights
            made.boldSpacing = 0f;
            made.atlasPopulationMode = AtlasPopulationMode.Static; // everything is in it; the game never has to add letters

            string dir = Path.GetDirectoryName(AssetDatabase.GetAssetPath(source)).Replace('\\', '/');
            string name = $"{source.name} Pixel", path = $"{dir}/{name}.asset";
            Texture2D atlas = made.atlasTextures[0];
            Material plain = made.material;
            atlas.name = $"{name} Atlas";
            atlas.filterMode = FilterMode.Point;
            plain.shader = shader;
            plain.name = $"{name} Material";
            made.name = name;

            font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
            if (font == null)
            {
                AssetDatabase.CreateAsset(made, path);
                AssetDatabase.AddObjectToAsset(atlas, made);
                AssetDatabase.AddObjectToAsset(plain, made);
                font = made;
            }
            else
            {
                Texture2D oldAtlas = font.atlasTextures != null && font.atlasTextures.Length > 0 ? font.atlasTextures[0] : null;
                Material oldPlain = font.material;
                EditorUtility.CopySerialized(made, font);
                if (oldAtlas != null) { EditorUtility.CopySerialized(atlas, oldAtlas); atlas = oldAtlas; }
                else AssetDatabase.AddObjectToAsset(atlas, font);
                if (oldPlain != null) plain = oldPlain;
                else AssetDatabase.AddObjectToAsset(plain, font);
                font.atlasTextures = new[] { atlas };
                font.material = plain;
                font.name = name;
                font.ReadFontAssetDefinition();
            }
            plain.SetTexture(ShaderUtilities.ID_MainTex, atlas);
            EditorUtility.SetDirty(plain);
            EditorUtility.SetDirty(font);

            // TextMeshPro lists materials whose name starts like the font under "Material Preset".
            edge = Look($"{dir}/{name} - Edge.mat", shader, atlas, 1f, edgeColor);
            outline = Look($"{dir}/{name} - Outline.mat", shader, atlas, 2f, edgeColor);
            AssetDatabase.SaveAssets();
            return true;
        }

        private static Material Look(string path, Shader shader, Texture atlas, float mode, Color color)
        {
            Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
            bool isNew = m == null;
            if (isNew) m = new Material(shader);
            m.SetTexture(ShaderUtilities.ID_MainTex, atlas);
            if (isNew)
            {
                m.SetFloat("_EdgeMode", mode);
                m.SetColor("_EdgeColor", color);
                AssetDatabase.CreateAsset(m, path);
            }
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>
        /// The height a pixel font is drawn at (its em in font pixels): the smallest size at which every letter measures whole
        /// pixels. 0 = the font can't be read; 16 = none found, probably not a pixel font.
        /// </summary>
        public static int PixelHeight(Font source)
        {
            const int zoom = 20;
            if (source == null) return 0;
            for (int size = 5; size <= 40; size++)
            {
                if (FontEngine.LoadFontFace(source, size * zoom, 0) != FontEngineError.Success) return 0;
                bool whole = true;
                foreach (char c in "AaBbEeGgHhMmRrSsWw0123456789.,+-")
                {
                    if (!FontEngine.TryGetGlyphWithUnicodeValue(c, GlyphLoadFlags.LOAD_NO_BITMAP | GlyphLoadFlags.LOAD_NO_HINTING, out Glyph g)) continue;
                    GlyphMetrics m = g.metrics;
                    foreach (float v in new[] { m.width, m.height, m.horizontalBearingX, m.horizontalBearingY, m.horizontalAdvance })
                        if (Mathf.Abs(v / zoom - Mathf.Round(v / zoom)) > 0.09f) { whole = false; break; }
                    if (!whole) break;
                }
                if (whole) return size;
            }
            return 16;
        }

        /// <summary>Every letter and sign the font has, up to the arrows, shapes and dingbats.</summary>
        private static uint[] CharactersOf(Font source, int height)
        {
            List<uint> list = new List<uint>();
            if (FontEngine.LoadFontFace(source, height, 0) != FontEngineError.Success) return list.ToArray();
            for (uint u = 0x20; u < 0x2800; u++)
                if (FontEngine.TryGetGlyphIndex(u, out uint index) && index != 0) list.Add(u);
            return list.ToArray();
        }

        /// <summary>
        /// Letter sizes and distances on whole font pixels, and a narrower space: pixel fonts often have one as wide as a
        /// letter; 3 pixels reads better and saves room.
        /// </summary>
        private static void WholePixels(TMP_FontAsset font)
        {
            foreach (Glyph g in font.glyphTable)
            {
                GlyphMetrics m = g.metrics;
                g.metrics = new GlyphMetrics(Mathf.Round(m.width), Mathf.Round(m.height), Mathf.Round(m.horizontalBearingX),
                    Mathf.Round(m.horizontalBearingY), Mathf.Round(m.horizontalAdvance));
            }
            foreach (uint u in new uint[] { 0x20, 0xA0 })
            {
                if (!font.characterLookupTable.TryGetValue(u, out TMP_Character c) || c.glyph == null) continue;
                GlyphMetrics m = c.glyph.metrics;
                if (m.horizontalAdvance <= 3f) continue;
                m.horizontalAdvance = 3f;
                c.glyph.metrics = m;
            }
        }

        private static void AddSigns(TMP_FontAsset font)
        {
            Texture2D atlas = font.atlasTextures[0];
            byte[] ink = atlas.GetRawTextureData(); // one byte per pixel, bottom row first
            int width = atlas.width;
            uint index = 60000;
            foreach ((char sign, int up, string[] rows) in Signs)
            {
                index++;
                if (font.characterLookupTable.ContainsKey(sign)) continue;
                int w = rows[0].Length, h = rows.Length;
                if (!FindRoom(ink, width, atlas.height, w + 2 * Padding, h + 2 * Padding, out int x, out int y)) break;
                x += Padding;
                y += Padding;
                for (int r = 0; r < h; r++)
                    for (int c = 0; c < w; c++)
                        if (rows[r][c] == '#') ink[(y + h - 1 - r) * width + x + c] = 255;

                Glyph glyph = new Glyph(index, new GlyphMetrics(w, h, 0f, h + up, w + 1f), new GlyphRect(x, y, w, h), 1f, 0);
                font.glyphTable.Add(glyph);
                font.characterTable.RemoveAll(ch => ch.unicode == sign);
                font.characterTable.Add(new TMP_Character(sign, font, glyph));
            }
            atlas.LoadRawTextureData(ink);
            atlas.Apply(false, false);
            font.ReadFontAssetDefinition();
        }

        private static bool FindRoom(byte[] ink, int width, int height, int w, int h, out int atX, out int atY)
        {
            for (int y = height - h; y >= 0; y -= 2)
                for (int x = 0; x + w <= width; x += 2)
                {
                    bool free = true;
                    for (int j = y; j < y + h && free; j++)
                        for (int i = x; i < x + w; i++)
                            if (ink[j * width + i] != 0) { free = false; break; }
                    if (free) { atX = x; atY = y; return true; }
                }
            atX = atY = 0;
            return false;
        }

        /// <summary>
        /// Lines as close as the letters allow, and capitals in the middle of a box: as much room above them (accents) as the
        /// tails of g, p, y take below.
        /// </summary>
        private static void FitLines(TMP_FontAsset font)
        {
            float Top(char c) => font.characterLookupTable.TryGetValue(c, out TMP_Character ch) ? ch.glyph.metrics.horizontalBearingY : 0f;
            float Low(char c) => font.characterLookupTable.TryGetValue(c, out TMP_Character ch) ? ch.glyph.metrics.height - ch.glyph.metrics.horizontalBearingY : 0f;
            float cap = Top('H'), small = Top('x'), tail = Mathf.Max(1f, "gjpqyQ,".Max(Low));
            FaceInfo f = font.faceInfo;
            f.scale = 1f;
            f.baseline = 0f;
            f.capLine = cap;
            f.meanLine = small;
            f.ascentLine = cap + tail;
            f.descentLine = -tail;
            f.lineHeight = cap + 2f * tail;
            f.underlineOffset = -tail;
            f.underlineThickness = 1f;
            f.strikethroughOffset = Mathf.Floor(small * 0.5f);
            f.strikethroughThickness = 1f;
            font.faceInfo = f;
        }
    }
}
