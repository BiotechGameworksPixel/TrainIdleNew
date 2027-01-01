using TrainIdle.Data;
using TrainIdle.Game.UI;
using UnityEditor;
using UnityEngine;
using Image = UnityEngine.UI.Image;
using Text = TMPro.TextMeshProUGUI;

namespace TrainIdle.EditorTools
{
    /// <summary>
    /// Every window has a board of its own: cork for the Contracts, a crate for the Inventory, steel for the Settings and so
    /// on. The pictures are the theme's Boards slots. They share the kit's UIBase layout (icon plate, title band, rim), so
    /// a board can be swapped without moving anything in the window.
    /// </summary>
    public static partial class WidgetHudBuilder
    {
        /// <summary>Left, bottom, right and top border in art pixels, the same as UIBase. What lies between them repeats.</summary>
        private static readonly Vector4 BoardBorder = new Vector4(25f, 6f, 7f, 28f);

        private static Sprite BoardOf(string window)
        {
            Sprite own = null;
            switch (window)
            {
                case "Profile": own = theme.boardProfile; break;
                case "Shop": own = theme.boardShop; break;
                case "Quests": own = theme.boardQuests; break;
                case "Settings": own = theme.boardSettings; break;
                case "Inventory": own = theme.boardInventory; break;
                case "Fleet": own = theme.boardFleet; break;
                case "Map": case "Route": own = theme.boardMap; break;
                case "Research": own = theme.boardResearch; break;
            }
            return own != null ? own : theme.panelFrame;
        }

        /// <summary>The boards repeat their grain, so its pixels keep their size in every window. UIBase is plain and is stretched.</summary>
        private static void DressBoard(Image frame, string window)
        {
            Sprite board = BoardOf(window);
            Dress(frame, board, true);
            if (board != theme.panelFrame) frame.type = Image.Type.Tiled;
        }

        // ------------------------------------------------------------------ Pages of the Settings

        private const string SettingsTabPrefabPath = WidgetPrefabDir + "/PF_SettingsTab.prefab";

        /// <summary>PF_SettingsTab: a variant of the list row with its own border and a lighter inside for the open page. Everything else follows the row.</summary>
        private static UiListRow SettingsTabPrefab()
        {
            UiListRow existing = AssetDatabase.LoadAssetAtPath<UiListRow>(SettingsTabPrefabPath);
            if (existing != null) return existing; // may hold hand edits
            GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(RowPrefabPath));
            try
            {
                SerializedObject row = new SerializedObject(go.GetComponent<UiListRow>());
                Dress((Image)row.FindProperty("frame").objectReferenceValue, theme.settingsTab, true);
                row.FindProperty("normalFrame").objectReferenceValue = theme.settingsTab;
                row.FindProperty("highlightFrame").objectReferenceValue = theme.settingsTabPressed;
                row.FindProperty("plainLeft").floatValue = P(8f); // clear of the border
                row.FindProperty("arrowSlotWidth").floatValue = P(17f);
                RectTransform arrow = ((Image)row.FindProperty("openArrow").objectReferenceValue).rectTransform;
                arrow.anchoredPosition = new Vector2(P(-5f), arrow.anchoredPosition.y);
                row.ApplyModifiedPropertiesWithoutUndo();
                return PrefabUtility.SaveAsPrefabAsset(go, SettingsTabPrefabPath).GetComponent<UiListRow>();
            }
            finally { Object.DestroyImmediate(go); }
        }

        private const string SettingsRowPrefabPath = WidgetPrefabDir + "/PF_SettingsRow.prefab";

        /// <summary>PF_SettingsRow: a variant of the list row with square corners, for rows that share their border.</summary>
        private static UiListRow SettingsRowPrefab()
        {
            UiListRow existing = AssetDatabase.LoadAssetAtPath<UiListRow>(SettingsRowPrefabPath);
            if (existing != null) return existing; // may hold hand edits
            GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(RowPrefabPath));
            try
            {
                SerializedObject row = new SerializedObject(go.GetComponent<UiListRow>());
                Dress((Image)row.FindProperty("frame").objectReferenceValue, theme.settingsRow, true);
                row.FindProperty("normalFrame").objectReferenceValue = theme.settingsRow;
                row.FindProperty("highlightFrame").objectReferenceValue = theme.settingsRowHighlight;
                row.ApplyModifiedPropertiesWithoutUndo();
                StyleSettingsRow(go);
                return PrefabUtility.SaveAsPrefabAsset(go, SettingsRowPrefabPath).GetComponent<UiListRow>();
            }
            finally { Object.DestroyImmediate(go); }
        }

        /// <summary>The tabs have the heavy font, the settings the thin one. What a setting is set to, and the text under its name, are brown-red.</summary>
        private static void StyleSettingsRow(GameObject go)
        {
            SerializedObject row = new SerializedObject(go.GetComponent<UiListRow>());
            SetFont((Text)row.FindProperty("title").objectReferenceValue, Ink.Plain, Face.Text);
            SerializedObject stepper = new SerializedObject(row.FindProperty("stepper").objectReferenceValue);
            foreach (Object t in new[] { row.FindProperty("subtitle").objectReferenceValue,
                stepper.FindProperty("choiceText").objectReferenceValue, stepper.FindProperty("sliderText").objectReferenceValue })
                if (t is Text value) value.color = theme.statLead.text;
            AddKeyCaps(go.GetComponent<UiListRow>());
        }

        private const float KeyCapHeight = 16f, KeySlotRight = 21f;

        /// <summary>The caps of an action's keys, left of the button that brings the default back. Does nothing when they are there.</summary>
        private static void AddKeyCaps(UiListRow row)
        {
            if (row.transform.Find("Keys") != null) return;
            Vector2 right = new Vector2(1f, 0.5f);
            Image hit = MakeImage("Keys", row.transform, null, false, raycast: true); // all caps and what is between them are one button
            hit.color = new Color(1f, 1f, 1f, 0f);
            Place(hit.rectTransform, right, right, right, P(-KeySlotRight, 0f), P(15f, KeyCapHeight));
            Image[] caps = new Image[4]; // Ctrl, Alt, Shift and the key
            TMPro.TMP_Text[] labels = new TMPro.TMP_Text[caps.Length];
            for (int i = 0; i < caps.Length; i++)
            {
                caps[i] = MakeImage($"Cap_{i}", hit.rectTransform, theme.keyCap.normal, true);
                Place(caps[i].rectTransform, right, right, right, Vector2.zero, P(15f, KeyCapHeight));
                Text label = MakeText("Key", caps[i].rectTransform, "W", Normal, theme.textMain, TextAnchor.MiddleCenter, face: Face.Head);
                label.OneLine(cut: false);
                label.raycastTarget = false;
                Stretch(label.rectTransform, Vector2.zero, Vector2.zero);
                label.rectTransform.anchoredPosition = P(0f, 1f); // on the face of the cap, over its lower edge
                labels[i] = label;
            }
            UiKeyCaps keys = hit.gameObject.AddComponent<UiKeyCaps>();
            keys.Configure(caps, labels, theme.keyCap, theme.keyCapWaiting, theme.textMain, theme.textLight, U, P(15f), P(10f));
            row.ConfigureKeys(keys, P(KeySlotRight));
            hit.gameObject.SetActive(false);
        }

        /// <summary>Settings with four pages: key caps on the rows, a narrower window, no i button and no tour.</summary>
        public static string ApplySimpleSettings()
        {
            foreach (string name in new[] { "KeyCap_Normal", "KeyCap_Hover", "KeyCap_Pressed", "KeyCap_Waiting" }) ImportSliced($"{ExtrasDir}/{name}.png", new Vector4(5f, 6f, 5f, 5f));
            theme = EnsureTheme();
            EditPrefab(SettingsRowPrefabPath, root => { AddKeyCaps(root.GetComponent<UiListRow>()); return true; });
            EditPrefab(PanelPrefabPath("Settings"), root =>
            {
                WidgetPanel panel = root.GetComponent<WidgetPanel>();
                if (panel.HelpButton != null) Object.DestroyImmediate(panel.HelpButton.gameObject);
                panel.ConfigureTour(null, null);
                return true;
            });
            AssetDatabase.DeleteAsset(UiTourContent.PathFor(WidgetPanelId.Settings));
            return SizeWindows();
        }

        private const string ContractRowPrefabPath = WidgetPrefabDir + "/PF_ContractRow.prefab";

        /// <summary>PF_ContractRow: a variant of the list row with a text at its right end for what the contract pays.</summary>
        private static UiListRow ContractRowPrefab()
        {
            UiListRow existing = AssetDatabase.LoadAssetAtPath<UiListRow>(ContractRowPrefabPath);
            if (existing != null) return existing; // may hold hand edits
            GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(RowPrefabPath));
            try
            {
                Text aside = MakeText("Aside", go.transform.Find("Content"), "Pays", Normal, theme.textMuted, TextAnchor.MiddleLeft);
                aside.OneLine(cut: false);
                aside.raycastTarget = false;
                RectTransform rt = aside.rectTransform;
                rt.anchorMin = new Vector2(1f, 0f);
                rt.anchorMax = Vector2.one;
                rt.pivot = new Vector2(1f, 0.5f);
                rt.sizeDelta = P(80f, 0f);
                rt.anchoredPosition = P(-4f, 0f);
                PlatesBehind(aside, theme.StatLooks, theme.statGroup);
                go.GetComponent<UiListRow>().ConfigureAside(aside);
                return PrefabUtility.SaveAsPrefabAsset(go, ContractRowPrefabPath).GetComponent<UiListRow>();
            }
            finally { Object.DestroyImmediate(go); }
        }

        /// <summary>Gives the list of the existing Contracts window its own rows.</summary>
        public static string ApplyContractRows()
        {
            theme = EnsureTheme();
            bool done = false;
            EditPrefab(PanelPrefabPath("Quests"), root =>
            {
                if (!(root.transform.Find("Body/LeftColumn") is RectTransform list)) return false;
                UseRows(list, ContractRowPrefab());
                return done = true;
            });
            AssetDatabase.SaveAssets();
            return done ? "rows set" : "no list found";
        }

        /// <summary>Puts the settings of the existing Settings window right under each other, one line between them.</summary>
        public static string ApplySettingsRows()
        {
            foreach (string name in new[] { "SettingsRow", "SettingsRowHighlight" }) ImportSliced($"{ExtrasDir}/{name}.png", Vector4.one * 2f);
            theme = EnsureTheme();
            bool done = false;
            EditPrefab(PanelPrefabPath("Settings"), root =>
            {
                if (!(root.transform.Find("Body/RightColumn") is RectTransform options)) return false;
                JoinRows(options, SettingsRowPrefab());
                return done = true;
            });
            EditPrefab(SettingsRowPrefabPath, root => { StyleSettingsRow(root); return true; });
            AssetDatabase.SaveAssets();
            return done ? "rows set" : "no options list found";
        }

        /// <summary>Gives the page list of the existing Settings window its tabs.</summary>
        public static string ApplySettingsTabs()
        {
            foreach (string name in new[] { "SettingsTab", "SettingsTabPressed" }) ImportSliced($"{ExtrasDir}/{name}.png", new Vector4(5f, 6f, 5f, 5f));
            theme = EnsureTheme();
            bool done = false;
            EditPrefab(PanelPrefabPath("Settings"), root =>
            {
                if (!(root.transform.Find("Body/LeftColumn") is RectTransform pages)) return false;
                MakePageMenu(pages);
                return done = true;
            });
            AssetDatabase.SaveAssets();
            return done ? "tabs set" : "no page list found";
        }

        /// <summary>Puts the boards on the existing windows without rebuilding them: only the picture behind each window changes.</summary>
        public static string ApplyBoards()
        {
            foreach (string guid in AssetDatabase.FindAssets("Board_ t:Texture2D", new[] { ExtrasDir })) ImportBoard(AssetDatabase.GUIDToAssetPath(guid));
            theme = EnsureTheme();
            string log = "";
            foreach (string window in new[] { "Profile", "Shop", "Quests", "Settings", "Inventory", "Fleet", "Map", "Route", "Research" })
                EditPrefab(PanelPrefabPath(window), root =>
                {
                    if (!root.TryGetComponent(out Image frame)) return false;
                    DressBoard(frame, window);
                    log += $"{window} {frame.sprite.name}; ";
                    return true;
                });
            AssetDatabase.SaveAssets();
            return log;
        }

        private static void ImportBoard(string path) => ImportSliced(path, BoardBorder);

        private static void ImportSliced(string path, Vector4 border)
        {
            if (!(AssetImporter.GetAtPath(path) is TextureImporter import) || import.spriteBorder == border) return;
            import.textureType = TextureImporterType.Sprite;
            import.spriteImportMode = SpriteImportMode.Single;
            import.spritePixelsPerUnit = 50f;
            import.spriteBorder = border;
            import.filterMode = FilterMode.Point;
            import.mipmapEnabled = false;
            import.textureCompression = TextureImporterCompression.Uncompressed;
            import.npotScale = TextureImporterNPOTScale.None;
            TextureImporterSettings s = new TextureImporterSettings();
            import.ReadTextureSettings(s);
            s.spriteMeshType = SpriteMeshType.FullRect;
            import.SetTextureSettings(s);
            import.SaveAndReimport();
        }
    }
}
