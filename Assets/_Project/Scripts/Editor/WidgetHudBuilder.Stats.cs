using System;
using System.Collections.Generic;
using TMPro;
using TrainIdle.Data;
using TrainIdle.Game.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore;

namespace TrainIdle.EditorTools
{
    /// <summary>The plates behind groups of stats.</summary>
    public static partial class WidgetHudBuilder
    {
        /// <summary>The texts that can show them.</summary>
        private static readonly (Type owner, string field)[] StatTexts =
        {
            (typeof(PanelColumn), "info"),
            (typeof(UiListRow), "subtitle"),
            (typeof(UiListRow), "aside"),
            (typeof(TrainPartCard), "text"),
            (typeof(TownCardView), "traits"),
            (typeof(TownCardView), "fit"),
            (typeof(MiniMapWidgetView), "closeUpInfoText"),
            (typeof(MapPanel), "note"),
        };

        /// <summary>
        /// Puts a <see cref="StatPlates"/> object right before (so behind) every text that shows stats, in the UI prefabs as
        /// they are: hand edits stay. Those that are there get the theme's sprites and colours. Returns what it did.
        /// </summary>
        public static string AddStatPlates()
        {
            theme = EnsureTheme();
            UiStat[] looks = theme.StatLooks;
            string log = "";
            foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { WidgetPrefabAndSceneBuilder.UiPrefabDir }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                EditPrefab(path, root =>
                {
                    int count = 0;
                    foreach (StatPlates p in root.GetComponentsInChildren<StatPlates>(true)) // also those that only colour a text
                    {
                        if (PrefabUtility.IsPartOfPrefabInstance(p)) continue;
                        p.SetLooks(looks);
                        count++;
                    }
                    foreach ((Type owner, string field) in StatTexts)
                        foreach (Component c in root.GetComponentsInChildren(owner, true))
                        {
                            TMP_Text text = new SerializedObject(c).FindProperty(field)?.objectReferenceValue as TMP_Text;
                            if (text == null || PrefabUtility.IsPartOfPrefabInstance(text)) continue;
                            PlatesBehind(text, looks, theme.statGroup);
                            count++;
                        }
                    if (count > 0) log += $"{root.name} {count}; ";
                    return count > 0;
                });
            }
            AssetDatabase.SaveAssets();
            return log + UpdateShopCard(); // it has plates of two kinds
        }

        // ------------------------------------------------------------------ Small pictures in front of a stat

        private const string StatIconSheet = ExtrasDir + "/StatIcons.png", StatIconAsset = ExtrasDir + "/StatIcons.asset";
        /// <summary>The cells of the sheet from left to right: "money", then resource ids. Each is 12 x 10 art pixels with an empty pixel around it.</summary>
        private static readonly string[] StatIconNames = { "money", "scrap_steel", "brass_gears", Stat.NoIcon };

        /// <summary>Makes the pictures ready for every text. No prefab is changed.</summary>
        public static string AddStatIcons()
        {
            theme = EnsureTheme();
            TMP_SpriteAsset icons = MakeStatIcons();
            AssetDatabase.SaveAssets();
            return $"{icons.spriteCharacterTable.Count} pictures";
        }

        /// <summary>The sheet as a sprite asset for texts: one pixel of it is one art pixel of the kit, and it stands in the middle of the capitals.</summary>
        private static TMP_SpriteAsset MakeStatIcons()
        {
            const int w = 12, h = 10, edge = 1, gap = 3;
            ImportSliced(StatIconSheet, new Vector4(1f, 1f, 1f, 1f)); // the border only tells that it was imported
            Texture2D sheet = AssetDatabase.LoadAssetAtPath<Texture2D>(StatIconSheet);

            TMP_SpriteAsset icons = AssetDatabase.LoadAssetAtPath<TMP_SpriteAsset>(StatIconAsset);
            if (icons == null)
            {
                icons = ScriptableObject.CreateInstance<TMP_SpriteAsset>();
                AssetDatabase.CreateAsset(icons, StatIconAsset);
                Material look = new Material(Shader.Find("TextMeshPro/Sprite")) { name = "StatIcons Material" };
                AssetDatabase.AddObjectToAsset(look, icons);
                icons.material = look;
            }
            icons.spriteSheet = sheet;
            icons.material.SetTexture(ShaderUtilities.ID_MainTex, sheet);

            FaceInfo face = theme.textFont != null ? theme.textFont.faceInfo : theme.font.faceInfo;
            float em = 8f * theme.textPixel; // a font size is 8 pixels of the font
            float cap = face.capLine / face.pointSize * face.scale * em, top = Mathf.Round(cap + h) * 0.5f; // on half art pixels

            SerializedObject so = new SerializedObject(icons);
            so.FindProperty("m_Version").stringValue = "1.1.0";
            SerializedProperty f = so.FindProperty("m_FaceInfo");
            f.FindPropertyRelative("m_PointSize").floatValue = em;
            f.FindPropertyRelative("m_Scale").floatValue = 1f;
            f.FindPropertyRelative("m_LineHeight").floatValue = h + 2f;
            f.FindPropertyRelative("m_AscentLine").floatValue = top + 1f;
            f.FindPropertyRelative("m_DescentLine").floatValue = top - h - 1f;
            so.ApplyModifiedPropertiesWithoutUndo();

            icons.spriteGlyphTable.Clear();
            icons.spriteCharacterTable.Clear();
            for (int i = 0; i < StatIconNames.Length; i++)
            {
                TMP_SpriteGlyph glyph = new TMP_SpriteGlyph((uint)i, new GlyphMetrics(w, h, 0f, top, w + gap),
                    new GlyphRect(i * (w + 2 * edge) + edge, edge, w, h), 1f, 0);
                icons.spriteGlyphTable.Add(glyph);
                icons.spriteCharacterTable.Add(new TMP_SpriteCharacter(0xFFFE, glyph) { name = StatIconNames[i], scale = 1f });
            }
            icons.UpdateLookupTables();
            EditorUtility.SetDirty(icons);
            theme.statIcons = icons;
            EditorUtility.SetDirty(theme);
            SerializedObject texts = new SerializedObject(TMP_Settings.instance);
            texts.FindProperty("m_defaultSpriteAsset").objectReferenceValue = icons;
            texts.ApplyModifiedPropertiesWithoutUndo();
            return icons;
        }

        /// <summary>Without a <paramref name="plate"/> the stats only get their colours: for texts on a plate of their own.</summary>
        /// <param name="called">For a text with plates of more than one kind.</param>
        private static StatPlates PlatesBehind(TMP_Text text, UiStat[] looks, Sprite plate, string called = null)
        {
            Transform parent = text.transform.parent;
            StatPlates plates = null;
            foreach (StatPlates p in parent.GetComponentsInChildren<StatPlates>(true)) if (p.Text == text && (called == null ? plates == null : p.name == called)) plates = p;
            if (plates == null)
            {
                RectTransform rt = MakeRect(called ?? text.name + "Plates", parent);
                rt.SetSiblingIndex(text.transform.GetSiblingIndex());
                rt.gameObject.AddComponent<UnityEngine.UI.LayoutElement>().ignoreLayout = true;
                plates = rt.gameObject.AddComponent<StatPlates>();
            }
            RectTransform to = text.rectTransform, me = plates.rectTransform;
            me.anchorMin = to.anchorMin;
            me.anchorMax = to.anchorMax;
            me.pivot = to.pivot;
            me.sizeDelta = to.sizeDelta;
            me.anchoredPosition = to.anchoredPosition;
            plates.Configure(text, looks, plate, U);
            text.richText = true;
            return plates;
        }
    }
}
