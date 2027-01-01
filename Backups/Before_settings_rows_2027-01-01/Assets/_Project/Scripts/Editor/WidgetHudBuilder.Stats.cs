using System;
using System.Collections.Generic;
using TMPro;
using TrainIdle.Data;
using TrainIdle.Game.UI;
using UnityEditor;
using UnityEngine;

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
            (typeof(TrainPartCard), "text"),
            (typeof(ShopCard), "stats"),
            (typeof(ShopCard), "note"),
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
            return log;
        }

        /// <summary>Without a <paramref name="plate"/> the stats only get their colours: for texts on a plate of their own.</summary>
        private static void PlatesBehind(TMP_Text text, UiStat[] looks, Sprite plate)
        {
            Transform parent = text.transform.parent;
            StatPlates plates = null;
            foreach (StatPlates p in parent.GetComponentsInChildren<StatPlates>(true)) if (p.Text == text) plates = p;
            if (plates == null)
            {
                RectTransform rt = MakeRect(text.name + "Plates", parent);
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
        }
    }
}
