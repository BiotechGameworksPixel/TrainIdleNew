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
    /// <summary>
    /// The i button with a window's help page, and the tooltip. The texts below are only what a rebuild starts with:
    /// afterwards they are normal text objects in PF_Panel_* ▸ HelpPage.
    /// </summary>
    public static partial class WidgetHudBuilder
    {
        private static (string topic, string text)[] HelpFor(WidgetPanelId id)
        {
            switch (id)
            {
                case WidgetPanelId.Settings: return new[]
                {
                    ("Options", "Pick a page on the left. Changes count at once. Hold the mouse on an option for a second to read more about it."),
                    ("Window", "How the widget sits on your desktop: on top, hidden, locked, tray icon, monitor."),
                    ("Corner map", "Only the map and the wear slider, in a corner of the screen. The small button beside the money switches it on and off."),
                    ("Panels", "Drag a window by its header. Here you choose how windows open, snap and close."),
                    ("Size and position", "How big and wide the widget is, and how far above the taskbar."),
                    ("Look", "See-through, fading, motion, day and night, weather."),
                    ("Notifications", "Which messages you get, and quiet hours."),
                    ("Performance", "Frame rate while you use the widget and while you don't. Lower saves power."),
                    ("Audio and Game", "Volumes, how numbers are written, how often the game saves."),
                    ("Hotkeys", "Keys that work while another app is in front."),
                    ("Controls", "Keys for the windows and the horn, while the game is in front."),
                    ("Saves", "Three games side by side. Each keeps dated backups you can go back to."),
                };
                case WidgetPanelId.Profile: return new[]
                {
                    ("Money", "What you have, what all lines earn per minute, and what you have earned so far."),
                    ("Train lines", "Every line and what its train is doing. Show puts that train on the strip."),
                    ("Welfare", "The bar fills with the freight you deliver in the region. Higher Welfare opens stations."),
                    ("New lines", "Deliveries to a new station pay extra for a while. The bonus fades out."),
                };
                case WidgetPanelId.Shop: return new[]
                {
                    ("Tabs and cards", "One tab for each kind of thing. A card shows the short version: hold the mouse on it for a second to read the rest."),
                    ("Wagons", "For the train you are looking at. The arrows on the control panel switch trains."),
                    ("Tiers", "A locomotive pulls wagons up to its own tier."),
                    ("Per minute", "What your line would earn more or less with that wagon or locomotive."),
                    ("New line", "Buying a locomotive starts a new train line with it. Give it a route and wagons next."),
                    ("Swap", "Puts the locomotive in front of the train you are looking at. The old one is traded in, the route and the wagons that fit stay."),
                    ("Research", "You can't build this model yet. The button shows it in the tech tree."),
                };
                case WidgetPanelId.Quests: return new[]
                {
                    ("Contracts", "Goals with a reward. The bar shows how far you are. Press Claim when it is full."),
                    ("Manager XP", "Contracts also level up your Manager, who brings more train lines."),
                    ("Travel events", "They come up while a train travels. Pick one of the two answers before the time is up."),
                };
                case WidgetPanelId.Inventory: return new[]
                {
                    ("Trains and Wagons", "Every locomotive and wagon you own, on all trains. Open train takes you to the train it is on."),
                    ("Filter and sort", "The upper buttons pick what the list shows. The lower ones put it in order. Click the same one again to turn the order around."),
                    ("Cargo hold", "On the Materials tab. What the train carries: deliveries for the towns, and materials for you."),
                    ("Bar", "Deliveries first, then materials. Past the mark the train is overloaded."),
                    ("Store", "Moves materials into the Universal Storage. This works at a station. On the way, it waits for the next stop."),
                    ("Auto-store", "Does that at every stop by itself."),
                    ("Universal Storage", "Shared by every station. Building and upgrading take their materials from here. Load puts something on a train that stands at a station."),
                };
                case WidgetPanelId.Train: return new[]
                {
                    ("Level upgrades", "Up makes the locomotive faster and a wagon hold more, until the model's cap."),
                    ("Tech", "Opens the model in the tech tree. Upgrades there count for every copy you own."),
                    ("Condition", "Driving wears the train and slows it down, but never below the mark on the bar."),
                    ("Stops and the horn", "At every station people get on and off and freight is unloaded and loaded. The horn on the console makes everybody hurry, so the train leaves much sooner."),
                    ("Rest", "A worn train rests at the end of its line, longer the more worn it is. Resting is free. Finish ends it now for money."),
                    ("Check-Up", "The train runs faster and wears less for a while."),
                    ("Auto-Repair", "Shorter rests for a small fee."),
                    ("Sell and Retire", "Sell takes off one wagon. Retire sells the whole train and frees its line."),
                };
                case WidgetPanelId.Route: return new[]
                {
                    ("Plan", "Add stations from the list or click them on the map."),
                    ("Ping-Pong / Loop", "There and back, or round and round."),
                    ("Apply Route", "Gives the plan to the train you are looking at."),
                };
                case WidgetPanelId.Fleet: return new[]
                {
                    ("Train lines", "What each line is doing, what it earns, and how much of its time it rests."),
                    ("Needs", "Something is wrong with the line. The button beside Upgrades helps."),
                    ("Busy towns", "A town pays less when many of your lines share it."),
                    ("New line", "Build a locomotive in the Shop. Your Manager's level decides how many lines you can have."),
                    ("Manager", "Gets XP from trips, deliveries, contracts, research, new lines and Welfare. The list shows what the next levels bring."),
                };
                case WidgetPanelId.Research: return new[]
                {
                    ("Trees", "One tab each for locomotives, passenger wagons, cargo wagons and builds."),
                    ("Builds", "What your railway is good at. Iron Mare, Steel Duke, Diesel Engines and Electrification give build points. A rank costs one point, opens that path's later models and makes its trains better. You can take your points back for a price."),
                    ("Boxes", "Click one to see the model, what it needs and its upgrades. Green is researched. Black ones are unknown until you research a model connected to them."),
                    ("Moving around", ResearchMoving),
                    ("Research slots", "How many projects run at the same time. They go on while the game is closed."),
                    ("Upgrades", "Count for every copy of the model you own."),
                    ("After research", "Build the model in the Shop."),
                };
                case WidgetPanelId.Map: return new[]
                {
                    ("Current route", "The stops of the line named at the top left. The arrows there switch lines."),
                    ("New route", "Click towns in the order the train should visit them. It drives through the grey towns on the way. Click one in the list to stop there, click again to drive through."),
                    ("Ping-Pong / Loop", "There and back, or round and round. You can change only this and keep the stops."),
                    ("Cancel, Clear, Apply", "Cancel keeps the old route. Clear starts the new one again. Apply gives it to the train."),
                    ("Towns", "Hold the mouse on a town to see what it wants. It pays extra to trains that bring what it asks for."),
                    ("Opening towns", "Towns next to yours show their price. Click one to pay and open it."),
                    ("Moving around", "Scroll to zoom, drag to move. The button under + and - shows the whole world."),
                    ("Regions", "The name at the bottom is the region you look at. Its arrows take you to the others."),
                };
                default: return null;
            }
        }

        /// <summary>The i beside the close button and the page it opens. Windows without help texts get neither.</summary>
        private const string ResearchMoving = "Hold the left or the middle mouse button on the board and move the mouse. The wheel goes up and down.";

        private static bool AddHelp(RectTransform window, WidgetPanel panel)
        {
            (string topic, string text)[] topics = HelpFor(panel.Id);
            RectTransform body = window.Find("Body") as RectTransform, close = window.Find("CloseButton") as RectTransform;
            if (topics == null || body == null || close == null) return false;

            Vector2 corner = new Vector2(1f, 1f);
            Image face = MakeImage("InfoButton", window, theme.infoButton.normal, false, raycast: true);
            Place(face.rectTransform, corner, corner, corner, close.anchoredPosition - P(19f, 0f), P(20f, 21f));
            face.transform.SetSiblingIndex(close.GetSiblingIndex());
            Button button = face.gameObject.AddComponent<Button>();
            SwapSprites(button, face, theme.infoButton);

            // Where the contents are.
            RectTransform page = MakeRect("HelpPage", window);
            page.anchorMin = body.anchorMin;
            page.anchorMax = body.anchorMax;
            page.pivot = body.pivot;
            page.offsetMin = body.offsetMin;
            page.offsetMax = body.offsetMax;

            RectTransform list = MakeList("Topics", page, vertical: true, horizontal: false, out _, out RectTransform content);
            Stretch(list, P(0f, 22f), P(0f, -1f));
            UnityEngine.UI.VerticalLayoutGroup vl = content.gameObject.AddComponent<UnityEngine.UI.VerticalLayoutGroup>();
            vl.spacing = P(4f);
            vl.childControlWidth = true;
            vl.childControlHeight = true;
            vl.childForceExpandWidth = true;
            vl.childForceExpandHeight = false;
            content.gameObject.AddComponent<UnityEngine.UI.ContentSizeFitter>().verticalFit = UnityEngine.UI.ContentSizeFitter.FitMode.PreferredSize;

            FillTopics(content, topics);

            UiButton back = MakeButton("BackButton", page, "Got it", big: true);
            Vector2 low = new Vector2(1f, 0f);
            Place((RectTransform)back.transform, low, low, low, Vector2.zero, P(70f, 19f));
            page.gameObject.SetActive(false);

            System.Collections.Generic.List<GameObject> hides = new System.Collections.Generic.List<GameObject> { body.gameObject };
            foreach (string other in new[] { "Tabs", "Status" })
                if (window.Find(other) != null) hides.Add(window.Find(other).gameObject);
            panel.ConfigureHelp(button, page.gameObject, back, hides.ToArray());
            return true;
        }

        private static void FillTopics(RectTransform content, (string topic, string text)[] topics)
        {
            foreach ((string topic, string text) in topics)
            {
                RectTransform row = MakeRect(topic.Replace(" / ", " or "), content);
                UnityEngine.UI.HorizontalLayoutGroup hl = row.gameObject.AddComponent<UnityEngine.UI.HorizontalLayoutGroup>();
                hl.spacing = P(6f);
                hl.childControlWidth = true;
                hl.childControlHeight = true;
                hl.childForceExpandWidth = false;
                hl.childForceExpandHeight = false;

                Text name = MakeText("Topic", row, topic, Normal, theme.textAccent, TextAnchor.UpperLeft, face: Face.Head);
                name.Wrapped();
                UnityEngine.UI.LayoutElement nameLe = name.gameObject.AddComponent<UnityEngine.UI.LayoutElement>();
                nameLe.minWidth = nameLe.preferredWidth = P(92f);
                nameLe.flexibleWidth = 0f;

                Text what = MakeText("Text", row, text, Normal, theme.textMuted, TextAnchor.UpperLeft);
                what.Wrapped();
                UnityEngine.UI.LayoutElement whatLe = what.gameObject.AddComponent<UnityEngine.UI.LayoutElement>();
                whatLe.minWidth = whatLe.preferredWidth = P(100f);
                whatLe.flexibleWidth = 1f;
            }
        }

        /// <summary>Plate for the tooltip, over everything else in the HUD.</summary>
        private static UiTooltip BuildTooltip(RectTransform hud)
        {
            RectTransform root = MakeRect("Tooltip", hud);
            Stretch(root, Vector2.zero, Vector2.zero);
            CanvasGroup group = root.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            group.interactable = false;
            Vector2 middle = new Vector2(0.5f, 0.5f);
            Image plate = MakeImage("Plate", root, theme.namePlate, true);
            Place(plate.rectTransform, middle, middle, new Vector2(0f, 1f), Vector2.zero, P(180f, 16f));
            Text label = MakeText("Text", plate.rectTransform, "What the option under the mouse does", Normal, theme.textOnPlate, TextAnchor.UpperLeft);
            Stretch(label.rectTransform, P(7f, 3f), P(-7f, -3f));
            label.Wrapped();
            plate.gameObject.SetActive(false);
            UiTooltip tip = root.gameObject.AddComponent<UiTooltip>();
            tip.Configure(plate.rectTransform, label, P(200f), P(2f), U);
            return tip;
        }

        /// <summary>
        /// Adds the i buttons, help pages and tooltips to the prefabs and the HUD as they are, without rebuilding them: hand
        /// edits stay. What is there already is left alone. Returns what it added.
        /// </summary>
        public static string AddHelpAndTooltips(Canvas canvas)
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

            System.Collections.Generic.List<string> names = new System.Collections.Generic.List<string>();
            foreach (PanelSpec spec in Panels) names.Add(spec.Name);
            names.Add(ResearchPanelName);
            names.Add(MapPanelName);
            foreach (string name in names)
                EditPrefab(PanelPrefabPath(name), root =>
                {
                    WidgetPanel panel = root.GetComponent<WidgetPanel>();
                    if (panel == null || panel.HasHelp || !AddHelp((RectTransform)root.transform, panel)) return false;
                    if (root.transform.Find("Status") is RectTransform status)
                    {
                        // The status line in the title band makes room for the i.
                        status.offsetMax -= P(19f, 0f);
                    }
                    log.Append(name).Append(" help; ");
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
