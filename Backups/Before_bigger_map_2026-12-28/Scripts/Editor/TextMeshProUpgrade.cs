using System;
using System.Collections.Generic;
using TMPro;
using TrainIdle.Data;
using TrainIdle.Game.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace TrainIdle.EditorTools
{
    /// <summary>
    /// TrainIdle ▸ UI ▸ Switch Old Texts To TextMeshPro: replaces every old "Text" component in the game's prefabs and the
    /// open scene with TextMeshPro on the same object (same words, colour, alignment), in the theme's pixel font. Safe to
    /// run again: it only touches old texts, e.g. one you added by hand.
    /// </summary>
    public static class TextMeshProUpgrade
    {
        /// <summary>Fields that point at a text, and the child it is (or sits in).</summary>
        private static readonly (Type type, string field, string child)[] Links =
        {
            (typeof(BottomStripWorldView), "payoutToastText", "PayoutToast"),
            (typeof(MiniMapWidgetView), "topTabLabel", "TopModeTab"),
            (typeof(MiniMapWidgetView), "zoomTitleLabel", "ZoomBadge"),
            (typeof(MiniMapWidgetView), "closeUpInfoText", "TelemetryText"),
            (typeof(MapStationPinView), "cityNameLabel", "CityName"),
            (typeof(GroundPickupVisualView), "promptLabel", "CalloutBadge"),
            (typeof(StationVisualView), "signLabel", "StationSign"),
        };

        [MenuItem("TrainIdle/UI/Switch Old Texts To TextMeshPro", priority = 23)]
        public static void RunFromMenu() => Debug.Log($"[TrainIdle] {Run()}");

        public static string Run()
        {
            UiTheme theme = AssetDatabase.LoadAssetAtPath<UiTheme>(WidgetHudBuilder.ThemeAssetPath);
            PixelFontMaker.EnsureThemeFont(theme);

            // Prefabs used inside other prefabs first, so the outer ones see them already switched.
            List<string> paths = new List<string>
            {
                WidgetPrefabAndSceneBuilder.MapPinPrefabPath, WidgetPrefabAndSceneBuilder.StationViewPrefabPath,
                WidgetPrefabAndSceneBuilder.GroundPickupPrefabPath, WidgetPrefabAndSceneBuilder.LocoViewPrefabPath,
                WidgetPrefabAndSceneBuilder.WagonViewPrefabPath,
            };
            foreach (string p in PixelFontMaker.PrefabPaths())
                if (!paths.Contains(p)) paths.Add(p);

            int texts = 0, links = 0;
            foreach (string path in paths)
            {
                if (AssetDatabase.LoadAssetAtPath<GameObject>(path) == null) continue;
                GameObject root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    int t = Convert(root, theme), l = Relink(root);
                    if (t + l > 0) PrefabUtility.SaveAsPrefabAsset(root, path);
                    texts += t;
                    links += l;
                }
                finally
                {
                    PrefabUtility.UnloadPrefabContents(root);
                }
            }

            Scene scene = SceneManager.GetActiveScene();
            int inScene = 0;
            foreach (GameObject root in scene.GetRootGameObjects()) inScene += Convert(root, theme) + Relink(root);
            if (inScene > 0) EditorSceneManager.MarkSceneDirty(scene);
            AssetDatabase.SaveAssets();
            return $"{texts} old texts in prefabs are TextMeshPro now ({links} links renewed), {inScene} changes in the scene.";
        }

        /// <summary>Old texts of this object and its children, except those that belong to another prefab.</summary>
        private static int Convert(GameObject root, UiTheme theme)
        {
            int n = 0;
            foreach (UnityEngine.UI.Text old in root.GetComponentsInChildren<UnityEngine.UI.Text>(true))
            {
                if (PrefabUtility.IsPartOfPrefabInstance(old) && !PrefabUtility.IsAddedComponentOverride(old)
                    && !PrefabUtility.IsAddedGameObjectOverride(old.gameObject)) continue;
                GameObject go = old.gameObject;
                string words = old.text;
                Color color = old.color;
                TextAnchor align = old.alignment;
                bool click = old.raycastTarget, on = old.enabled, wrap = old.horizontalOverflow == HorizontalWrapMode.Wrap;
                float size = old.fontSize;
                bool outlined = false;
                foreach (UnityEngine.UI.Shadow effect in go.GetComponents<UnityEngine.UI.Shadow>()) // Outline is one too
                {
                    outlined = true;
                    Object.DestroyImmediate(effect, true);
                }
                Object.DestroyImmediate(old, true);

                TextMeshProUGUI t = go.AddComponent<TextMeshProUGUI>();
                TMP_FontAsset font = theme == null ? null : theme.textFont != null ? theme.textFont : theme.font;
                if (font != null)
                {
                    t.font = font;
                    Material edge = font == theme.font ? theme.fontEdge : theme.textFontEdge;
                    if (outlined && edge != null) t.fontSharedMaterial = edge;
                }
                t.text = words;
                t.color = color;
                t.fontSize = size;
                t.alignment = UiText.Align(align);
                if (wrap) t.Wrapped();
                else t.OneLine(false);
                t.parseCtrlCharacters = false;
                t.raycastTarget = click;
                t.enabled = on;
                if (theme != null && go.GetComponent<PixelText>() == null)
                    go.AddComponent<PixelText>().Configure(theme.textPixel, theme.ArtPixel);
                EditorUtility.SetDirty(go);
                n++;
            }
            return n;
        }

        /// <summary>Fills text fields that lost their text when it was replaced.</summary>
        private static int Relink(GameObject root)
        {
            int n = 0;
            foreach ((Type type, string field, string child) in Links)
                foreach (Component c in root.GetComponentsInChildren(type, true))
                {
                    SerializedObject so = new SerializedObject(c);
                    SerializedProperty p = so.FindProperty(field);
                    if (p == null || p.objectReferenceValue != null) continue;
                    TMP_Text t = Find(c.transform, child);
                    if (t == null) continue;
                    p.objectReferenceValue = t;
                    so.ApplyModifiedPropertiesWithoutUndo();
                    n++;
                }
            return n;
        }

        private static TMP_Text Find(Transform root, string child)
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                if (t.name == child) return t.GetComponentInChildren<TMP_Text>(true);
            return null;
        }
    }
}
