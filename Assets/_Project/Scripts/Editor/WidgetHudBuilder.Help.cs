using TrainIdle.Data;
using TrainIdle.Game.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Button = UnityEngine.UI.Button;
using Image = UnityEngine.UI.Image;
using Text = TMPro.TextMeshProUGUI;

namespace TrainIdle.EditorTools
{
    /// <summary>The tooltip, on list rows and in the HUD. (The windows' i buttons: WidgetHudBuilder.Tours.cs.)</summary>
    public static partial class WidgetHudBuilder
    {
        /// <summary>Plate for the tooltip, over everything else in the HUD.</summary>
        private static UiTooltip BuildTooltip(RectTransform hud)
        {
            RectTransform root = MakeRect("Tooltip", hud);
            Stretch(root, Vector2.zero, Vector2.zero);
            CanvasGroup group = root.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            group.interactable = false;
            Vector2 middle = new Vector2(0.5f, 0.5f);
            Image plate = MakeImage("Plate", root, theme.tooltipPlate, true);
            Place(plate.rectTransform, middle, middle, new Vector2(0f, 1f), Vector2.zero, P(180f, 16f));
            Text label = MakeText("Text", plate.rectTransform, "What the option under the mouse does", Normal, theme.textLight, TextAnchor.UpperLeft);
            Stretch(label.rectTransform, P(7f, 3f), P(-7f, -3f));
            label.Wrapped();
            plate.gameObject.SetActive(false);
            UiTooltip tip = root.gameObject.AddComponent<UiTooltip>();
            tip.Configure(plate.rectTransform, label, P(200f), P(2f), U);
            return tip;
        }

        /// <summary>
        /// Adds the tooltips to the row prefab and the HUD as they are, without rebuilding them: hand
        /// edits stay. What is there already is left alone. Returns what it added.
        /// </summary>
        public static string AddTooltips(Canvas canvas)
        {
            theme = EnsureTheme();
            System.Text.StringBuilder log = new System.Text.StringBuilder();

            EditPrefab(RowPrefabPath, root =>
            {
                UiListRow row = root.GetComponent<UiListRow>();
                if (row == null || root.GetComponent<UiTooltipTarget>() != null) return false;
                row.ConfigureTooltip(root.AddComponent<UiTooltipTarget>());
                log.Append("row tooltip; ");
                return true;
            });

            EditPrefab(PartCardPrefabPath, root =>
            {
                TrainPartCard card = root.GetComponent<TrainPartCard>();
                if (card == null || card.HasTooltip) return false;
                card.ConfigureTooltip(root.AddComponent<UiTooltipTarget>());
                log.Append("train part tooltip; ");
                return true;
            });

            WidgetHudController hud = canvas != null ? canvas.GetComponentInChildren<WidgetHudController>(true) : null;
            if (hud != null && hud.GetComponentInChildren<UiTooltip>(true) == null)
            {
                BuildTooltip((RectTransform)hud.transform);
                EditorSceneManager.MarkSceneDirty(canvas.gameObject.scene);
                log.Append("tooltip in the scene");
            }
            AssetDatabase.SaveAssets();
            return log.ToString();
        }

        /// <summary>Puts the theme's tooltip plate and light text on the tooltip in the scene and on the tour; nothing else is touched.</summary>
        public static void RestyleTooltips(Canvas canvas)
        {
            theme = EnsureTheme();
            EditPrefab(TourPrefabPath, root =>
            {
                Transform plate = root.transform.Find("Plate");
                plate.GetComponent<Image>().sprite = theme.tooltipPlate;
                Style(plate.Find("Title").GetComponent<Text>(), Normal, theme.textLight, TextAnchor.UpperLeft, Ink.Edge, face: Face.Head);
                Style(plate.Find("Text").GetComponent<Text>(), Normal, theme.textLight, TextAnchor.UpperLeft);
                Style(plate.Find("Count").GetComponent<Text>(), Normal, theme.textLightMuted, TextAnchor.MiddleCenter);
                return true;
            });
            UiTooltip tip = canvas.GetComponentInChildren<UiTooltip>(true);
            Image back = tip.transform.Find("Plate").GetComponent<Image>();
            back.sprite = theme.tooltipPlate;
            EditorUtility.SetDirty(back);
            Style(back.transform.Find("Text").GetComponent<Text>(), Normal, theme.textLight, TextAnchor.UpperLeft);
            EditorSceneManager.MarkSceneDirty(canvas.gameObject.scene);
            AssetDatabase.SaveAssets();
        }

        private static void EditPrefab(string path, System.Func<GameObject, bool> edit)
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(path) == null) return;
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                if (edit(root)) PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }
    }
}
