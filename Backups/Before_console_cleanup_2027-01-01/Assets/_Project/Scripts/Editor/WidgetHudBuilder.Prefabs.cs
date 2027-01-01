using System;
using System.Collections.Generic;
using System.IO;
using TMPro;
using TrainIdle.Data;
using TrainIdle.Game.UI;
using UnityEditor;
using UnityEngine;
using Button = UnityEngine.UI.Button;
using Image = UnityEngine.UI.Image;
using Text = TMPro.TextMeshProUGUI;
using Object = UnityEngine.Object;

namespace TrainIdle.EditorTools
{
    /// <summary>
    /// The prefab half of <see cref="WidgetHudBuilder"/>. Sizes are written in art pixels: P() turns them into UI units with
    /// the theme's pixel size. Texts are TextMeshPro in the theme's pixel font, at one of two sizes: Normal and Big (font
    /// pixels per art pixel, see <see cref="PixelText"/>). Sprites that must not be stretched (tech plate, icons, arrows,
    /// close, checkbox, knobs, the orange button's height) are placed at exactly their pixel size.
    /// </summary>
    public static partial class WidgetHudBuilder
    {
        private enum BarKind { None, Progress, Condition, Cargo }

        /// <summary>The strip's world is drawn 1.5× by default: plates in it are a third smaller to get the HUD's pixel size.</summary>
        private const float StripZoom = 1.5f;

        // ------------------------------------------------------------------ Art pixels → UI units

        /// <summary>UI units per art pixel (UiTheme ▸ Pixels Per Unit Multiplier; 2.5 at 0.8).</summary>
        private static float U => theme.ArtPixel;
        private static float P(float artPixels) => artPixels * theme.ArtPixel;
        private static Vector2 P(float x, float y) => new Vector2(x * theme.ArtPixel, y * theme.ArtPixel);

        /// <summary>Text sizes: art pixels per font pixel. Normal is for nearly everything, Big for window titles.</summary>
        private static float Normal => theme.textPixel;
        private static float Big => theme.titlePixel;

        /// <summary>Height of a line of normal text in art pixels, room for tails and accents included.</summary>
        private static float Line => theme.font != null ? theme.font.faceInfo.lineHeight * theme.textPixel : 8f;

        /// <summary>
        /// How a text is drawn: plain, with a dark shadow (on buttons and metal), with a dark line all around (on scenery), or with
        /// a white one (window titles and headings).
        /// </summary>
        private enum Ink { Plain, Edge, Outline, Contour }

        /// <summary>Which of the theme's two fonts: Head for titles, headings, names, buttons and plates, Text for everything you read.</summary>
        private enum Face { Text, Head }

        private struct ColumnSpec
        {
            public BarKind Bar;
            public int Footers;
            public ColumnSpec(BarKind bar, int footers) { Bar = bar; Footers = footers; }
        }

        private struct PanelSpec
        {
            public string Name;
            public Type Component;
            /// <summary>Theme field with the icon for the plate.</summary>
            public Func<UiTheme, Sprite> Icon;
            public bool RightSide;
            public ColumnSpec Left;
            public ColumnSpec Right;
            /// <summary>Window size in art pixels; zero = <see cref="PanelSize"/>. Even widths keep the columns on whole pixels. The height follows the content in the game.</summary>
            public Vector2 Size;
            /// <summary>Only the left column, over the whole width.</summary>
            public bool OneColumn;
            /// <summary>Width of the left column in art pixels (0 = equal columns).</summary>
            public float LeftWidth;
            /// <summary>The right column stands under the left one: a narrow, high window.</summary>
            public bool Stacked;
            /// <summary>Most height the right column's list asks for in art pixels (0 = all of it): the left one sets the window's height.</summary>
            public float RightListMost;
        }

        private static readonly PanelSpec[] Panels =
        {
            new PanelSpec { Name = "Profile", Component = typeof(ProfilePanel), Icon = t => t.iconProfile, RightSide = false,
                Left = new ColumnSpec(BarKind.None, 1), Right = new ColumnSpec(BarKind.None, 0), Size = new Vector2(238f, 208f), Stacked = true },
            new PanelSpec { Name = "Shop", Component = typeof(ShopPanel), Icon = t => t.iconShop, RightSide = false,
                Left = new ColumnSpec(BarKind.None, 0), OneColumn = true, Size = ShopPanelSize },
            new PanelSpec { Name = "Quests", Component = typeof(QuestsPanel), Icon = t => t.iconQuests, RightSide = false,
                Left = new ColumnSpec(BarKind.None, 1), OneColumn = true, Size = new Vector2(300f, 208f) },
            new PanelSpec { Name = "Settings", Component = typeof(SettingsPanel), Icon = t => t.iconSettings, RightSide = false,
                Left = new ColumnSpec(BarKind.None, 0), Right = new ColumnSpec(BarKind.None, 0),
                Size = new Vector2(384f, 244f), LeftWidth = 109f, RightListMost = 198f },
            new PanelSpec { Name = "Inventory", Component = typeof(InventoryPanel), Icon = t => t.iconInventory, RightSide = true,
                Left = new ColumnSpec(BarKind.Cargo, 2), Right = new ColumnSpec(BarKind.None, 1), Size = InventoryPanelSize },
            new PanelSpec { Name = "Route", Component = typeof(RoutePanel), Icon = t => t.iconMap, RightSide = true,
                Left = new ColumnSpec(BarKind.None, 3), OneColumn = true, Size = new Vector2(186f, 208f) },
            new PanelSpec { Name = "Fleet", Component = typeof(FleetPanel), Icon = t => t.iconLines, RightSide = true,
                Left = new ColumnSpec(BarKind.Condition, 1), Right = new ColumnSpec(BarKind.None, 2),
                Size = new Vector2(430f, 230f), LeftWidth = 160f },
            new PanelSpec { Name = "Welcome", Component = typeof(WelcomePanel), Icon = t => t.iconProfile, RightSide = false,
                Left = new ColumnSpec(BarKind.None, 1), OneColumn = true, Size = new Vector2(250f, 190f) },
        };

        public static string PanelPrefabPath(string name) => $"{WidgetPrefabDir}/PF_Panel_{name}.prefab";

        // ------------------------------------------------------------------ Map device, strip (existing prefabs)

        /// <summary>
        /// The kit's map device around the existing map: body, see-through screen, rim on top, money plate, map icon,
        /// zoom buttons and the place name on the lower rim. The region map keeps its own size and is scaled to fit.
        /// </summary>
        private static void DressMiniMapPrefab()
        {
            string path = WidgetPrefabAndSceneBuilder.MiniMapPrefabPath;
            if (!File.Exists(path)) return;
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                RectTransform rt = (RectTransform)root.transform;
                Place(rt, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), Vector2.zero, P(MapWidth, MapHeight + MoneyPlateRise));

                RectTransform device = rt.Find("DeviceFrame") as RectTransform;
                RectTransform screen = device != null ? device.Find("MapScreen") as RectTransform : null;
                if (device == null || screen == null) return;

                // Body: the kit's device at its own size.
                Place(device, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), Vector2.zero, P(MapWidth, MapHeight));
                SetSprite(device, theme.consoleMap, true);
                device.GetComponent<Image>().raycastTarget = true;

                // Screen: the see-through part of the rim (152 × 90 art pixels).
                screen.anchorMin = Vector2.zero;
                screen.anchorMax = Vector2.one;
                screen.offsetMin = P(20f, 22f);
                screen.offsetMax = P(-11f, -16f);
                Image screenImg = screen.GetComponent<Image>();
                screenImg.sprite = null;
                screenImg.color = new Color32(0x41, 0x3D, 0x53, 0xFF);
                screenImg.raycastTarget = false;

                // The region map keeps the size it is drawn at; the view scales it down to the screen.
                if (screen.Find("RegionLayer") is RectTransform region)
                    Place(region, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, MapContent.MapSize());

                Image rim = EnsureImage(device, "Rim", theme.consoleMapRim, true, false);
                Stretch(rim.rectTransform, Vector2.zero, Vector2.zero);
                rim.transform.SetSiblingIndex(screen.GetSiblingIndex() + 1);

                // Map icon and zoom buttons, over the rim.
                RectTransform buttons = device.Find("ScreenButtons") as RectTransform;
                if (buttons == null) buttons = MakeRect("ScreenButtons", device);
                buttons.anchorMin = Vector2.zero;
                buttons.anchorMax = Vector2.one;
                buttons.offsetMin = screen.offsetMin;
                buttons.offsetMax = screen.offsetMax;
                buttons.SetAsLastSibling();

                Transform icon = FindDeep(device, "RouteIconButton");
                Image iconImg = icon != null ? icon.GetComponent<Image>() : EnsureImage(buttons, "RouteIconButton", theme.iconMap, false, true);
                iconImg.transform.SetParent(buttons, false);
                iconImg.sprite = theme.iconMap;
                iconImg.type = Image.Type.Simple;
                iconImg.raycastTarget = true;
                Place(iconImg.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), P(4f, -4f), P(18f, 18f));
                Button iconBtn = iconImg.GetComponent<Button>();
                if (iconBtn == null) iconBtn = iconImg.gameObject.AddComponent<Button>();
                PlainButton(iconBtn, iconImg);
                AddNudge(iconImg.gameObject, iconBtn, iconImg.rectTransform);

                // Half on the rim, like keys of the device: the towns near the map's edge stay free.
                DressZoomButton(FindDeep(device, "ZoomInButton"), buttons, theme.signPlus, P(4f, -6f));
                DressZoomButton(FindDeep(device, "ZoomOutButton"), buttons, theme.signMinus, P(4f, -21f));

                // Place name on the rim under the screen.
                Transform badge = FindDeep(device, "ZoomBadge");
                Image badgeImg = null;
                Text title = null;
                if (badge != null)
                {
                    badge.SetParent(device, false);
                    badge.SetAsLastSibling();
                    badgeImg = badge.GetComponent<Image>();
                    badgeImg.sprite = null;
                    badgeImg.color = new Color(1f, 1f, 1f, 0f);
                    badgeImg.raycastTarget = false;
                    Place((RectTransform)badge, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), P(4.5f, 4f), P(-20f, 14f));
                    title = badge.GetComponentInChildren<Text>(true);
                    title.text = "Pine Valley  ·  Welfare 0";
                    Style(title, Normal, theme.textLight, TextAnchor.MiddleCenter, Ink.Edge, face: Face.Head);
                    title.OneLine(cut: true);
                }
                LineSwitchView lines = EnsureLineSwitch(device);

                // Money plate.
                if (rt.Find("TopModeTab") is RectTransform tab)
                {
                    Place(tab, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), P(-1.5f, 0f), P(148f, 14f));
                    tab.SetAsLastSibling();
                    SetSprite(tab, theme.namePlate, true);
                    Text money = tab.GetComponentInChildren<Text>(true);
                    money.text = "$0   +$0/min";
                    Style(money, Normal, theme.textOnPlate, TextAnchor.MiddleCenter, face: Face.Head);
                    Stretch(money.rectTransform, P(2f, 2f), P(-1f, -1f));
                    money.OneLine(cut: true);
                    Button tabBtn = tab.GetComponent<Button>();
                    PlainButton(tabBtn, tab.GetComponent<Image>());
                    AddHoverRing(tab.gameObject);
                }

                AddCornerParts(rt);
                DressMapLayers(screen);
                foreach (MapStationPinView pin in root.GetComponentsInChildren<MapStationPinView>(true)) DressPin(pin);
                DressTrainMarker(root.transform);

                MiniMapWidgetView view = root.GetComponent<MiniMapWidgetView>();
                if (view != null)
                {
                    view.ConfigureLineSprites(theme.mapTrackLine, theme.mapRouteHighlight);
                    view.ConfigureMarkers(theme.badge, P(7f), P(7f, 12f), 1f);
                    view.ConfigureDevice(rim, badgeImg, title);
                    view.ConfigureLineSwitch(lines);
                    SerializedObject so = new SerializedObject(view);
                    SetColor(so, "defaultTrackColor", Color.white);
                    SetColor(so, "scenicTrackColor", new Color(0.90f, 1.00f, 0.88f, 1f));
                    SetColor(so, "activeRouteHighlightColor", Color.white);
                    SetColor(so, "lockedTrackColor", new Color(1f, 1f, 1f, 0.5f));
                    so.ApplyModifiedPropertiesWithoutUndo();
                    view.FitRegionNow();
                }

                ApplyFont(root);
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        /// <summary>
        /// A station pin at the kit's pixel size, and its name (shown on the big map): light with a dark outline, readable
        /// over land, water and rails.
        /// </summary>
        private static void DressPin(MapStationPinView pin)
        {
            if (pin == null) return;
            if (pin.PinIconImage != null && pin.PinIconImage.sprite != null)
            {
                pin.PinRect.sizeDelta = P(pin.PinIconImage.sprite.rect.width, pin.PinIconImage.sprite.rect.height);
                EditorUtility.SetDirty(pin.PinRect);
            }
            Text label = pin.CityNameLabel as Text;
            if (label == null) return;
            Style(label, Normal, theme.textLight, TextAnchor.UpperCenter, Ink.Outline, face: Face.Head);
            label.rectTransform.sizeDelta = new Vector2(P(60f), P(8f));
            label.OneLine(cut: false);
            EditorUtility.SetDirty(label);
        }

        /// <summary>The little train on the map, at the kit's pixel size.</summary>
        private static void DressTrainMarker(Transform map)
        {
            Transform t = FindDeep(map, "TrainMarker");
            if (t == null || !t.TryGetComponent(out Image img) || img.sprite == null) return;
            img.rectTransform.sizeDelta = P(img.sprite.rect.width, img.sprite.rect.height);
            EditorUtility.SetDirty(img.rectTransform);
        }

        /// <summary>The same for pins the game adds for new stations.</summary>
        private static void DressPinPrefab()
        {
            string path = WidgetPrefabAndSceneBuilder.MapPinPrefabPath;
            if (!File.Exists(path)) return;
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                DressPin(root.GetComponent<MapStationPinView>());
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static void DressZoomButton(Transform t, RectTransform parent, Sprite sign, Vector2 pos)
        {
            if (t == null) return;
            t.SetParent(parent, false);
            Vector2 size = P(13f, 14f);
            Place((RectTransform)t, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), pos, size);
            Image img = t.GetComponent<Image>();
            Dress(img, theme.squareButton.normal, true);
            Button b = t.GetComponent<Button>();
            SwapSprites(b, img, theme.squareButton);
            Text old = t.GetComponentInChildren<Text>(true);
            if (old != null) Object.DestroyImmediate(old.gameObject);
            Image s = EnsureImage(t, "Sign", sign, false, false);
            Place(s.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), P(0f, 0.5f), P(9f, 9f));
            LookPressedWhenOff(b, theme.squareButton);
            AddNudge(t.gameObject, b, s.rectTransform, whenOff: true);
        }

        /// <summary>The world overview and the train close-up on the small screen (152 × 90 art pixels).</summary>
        private static void DressMapLayers(RectTransform screen)
        {
            Vector2 middle = new Vector2(0.5f, 0.5f);
            Transform global = screen.Find("GlobalLayer");
            if (global != null)
            {
                foreach ((string name, Vector2 at, float length) in new[] { ("GlobalLink_1", P(-8.75f, 5f), 58f), ("GlobalLink_2", P(1.25f, -13.75f), 73.5f) })
                {
                    if (!(global.Find(name) is RectTransform link)) continue;
                    SetSprite(link, theme.pipe, true);
                    link.anchoredPosition = at;
                    link.sizeDelta = P(length, 3f);
                }
                if (global.Find("RegionPineValley") is RectTransform pine)
                {
                    SetSprite(pine, theme.buttonGo.normal, true);
                    SwapSprites(pine.GetComponent<Button>(), pine.GetComponent<Image>(), theme.buttonGo);
                    Place(pine, middle, middle, middle, P(-35f, -7f), P(52f, 22f));
                    Text label = pine.GetComponentInChildren<Text>(true);
                    label.text = "Pine Valley";
                    Style(label, Normal, theme.textLight, TextAnchor.MiddleCenter, Ink.Edge, face: Face.Head);
                    AddNudge(pine.gameObject, pine.GetComponent<Button>(), label.rectTransform);
                }
                foreach ((string name, string text, Vector2 at) in new[]
                         { ("RegionFrostpeak", "Frostpeak\nCold · locked", P(18f, 18f)), ("RegionSunscorch", "Sunscorch\nHot · locked", P(38f, -20f)) })
                {
                    if (!(global.Find(name) is RectTransform node)) continue;
                    SetSprite(node, theme.buttonOff, true);
                    Place(node, middle, middle, middle, at, P(56f, 20f));
                    Text label = node.GetComponentInChildren<Text>(true);
                    label.text = text;
                    Style(label, Normal, theme.textMain, TextAnchor.MiddleCenter);
                }
            }

            if (screen.Find("CloseUpLayer/TelemetryCard") is RectTransform card)
            {
                card.offsetMin = P(4f, 4f);
                card.offsetMax = P(-12f, -4f);
                SetSprite(card, theme.row, true);
                if (card.Find("TelemetryText") is RectTransform info)
                {
                    Stretch(info, P(22f, 9f), P(-3f, -3f)); // the map icon stays free
                    Text text = info.GetComponent<Text>();
                    Style(text, Normal, theme.textMain, TextAnchor.UpperLeft);
                    text.Wrapped(cut: true);
                }
                if (card.Find("ProgressBarBg") is RectTransform bar)
                {
                    Place(bar, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), P(0f, 4f), P(-8f, 3f));
                    SetSprite(bar, theme.barEmpty, true);
                    SetSprite(bar.Find("Fill"), theme.barFill, true);
                }
            }
        }

        private static void DressBottomStripPrefab()
        {
            string path = WidgetPrefabAndSceneBuilder.BottomStripPrefabPath;
            if (!File.Exists(path)) return;
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                PlaceStrip(root.GetComponent<BottomStripWorldView>());
                SetSprite(root.transform.Find("BottomBar"), theme.stripBottomBar, true, kit: false);
                Transform ballast = root.transform.Find("Ballast");
                SetSprite(ballast, theme.stripBallast, false, kit: false);
                if (ballast != null && ballast.TryGetComponent(out Image bi)) bi.type = Image.Type.Tiled;

                if (root.transform.Find("BreakdownBanner") is RectTransform banner)
                {
                    SetSprite(banner, theme.buttonDanger.normal, true);
                    banner.sizeDelta = P(76f, 14f);
                    Text label = banner.GetComponentInChildren<Text>(true);
                    label.text = "WORN — 20% slower";
                    Style(label, Normal, theme.textLight, TextAnchor.MiddleCenter, Ink.Edge, face: Face.Head);
                    label.OneLine(cut: true);
                    Stretch(label.rectTransform, P(4f, 2f), P(-4f, -1f));
                }
                // "+$1.2K": keeps its colours, with a dark edge so it reads on a bright sky.
                if (root.transform.Find("PayoutToast") is RectTransform payout && payout.TryGetComponent(out Text amount))
                {
                    Style(amount, Big, amount.color, TextAnchor.MiddleCenter, Ink.Outline, face: Face.Head);
                    amount.OneLine(cut: false);
                }
                AddStopObjects(root);
                ApplyFont(root);
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        /// <summary>The name plate hangs on the roof, clear of the windows (px above the building's foot).</summary>
        private const float StationSignY = 70f;

        /// <summary>The station's name on its building: on a name plate.</summary>
        private static void DressStationPrefab()
        {
            string path = WidgetPrefabAndSceneBuilder.StationViewPrefabPath;
            if (!File.Exists(path)) return;
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                if (!(root.transform.Find("StationSign") is RectTransform sign)) return;
                SetSprite(sign, theme.namePlate, true);
                sign.GetComponent<Image>().pixelsPerUnitMultiplier = theme.pixelsPerUnitMultiplier * StripZoom;
                sign.sizeDelta = P(112f, 14f) / StripZoom;
                sign.anchoredPosition = new Vector2(0f, StationSignY);
                Text label = sign.GetComponentInChildren<Text>(true);
                Style(label, Normal, theme.textOnPlate, TextAnchor.MiddleCenter, zoom: StripZoom, face: Face.Head);
                label.OneLine(cut: true);
                Stretch(label.rectTransform, P(4f, 2f) / StripZoom, P(-4f, -1f) / StripZoom);
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        // ------------------------------------------------------------------ List row

        private static UiListRow BuildRowPrefab()
        {
            const float height = 26f, iconSlot = 27f, pad = 2f, arrowUp = 0.5f; // arrows are 17 high: half a pixel up = on the grid
            float titleLine = P(Line);
            GameObject go = new GameObject("PF_UiListRow", typeof(RectTransform));
            RectTransform rt = (RectTransform)go.transform;
            rt.sizeDelta = P(150f, height);
            Image frame = go.AddComponent<Image>();
            Dress(frame, theme.row, true);
            frame.raycastTarget = true;
            Button whole = go.AddComponent<Button>();
            PlainButton(whole, frame);

            // Icon and texts: this part fades on a locked row, the buttons don't.
            RectTransform content = MakeRect("Content", rt);
            Stretch(content, Vector2.zero, Vector2.zero);
            CanvasGroup group = content.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;

            Vector2 left = new Vector2(0f, 0.5f), right = new Vector2(1f, 0.5f), rightLow = new Vector2(1f, 0f);
            Image plate = MakeImage("IconPlate", content, theme.iconPlate, true);
            Place(plate.rectTransform, left, left, left, P(4f, 0f), P(20f, 20f));
            Image icon = MakeImage("Icon", content, theme.iconInventory, false);
            Place(icon.rectTransform, left, left, left, P(6f, 0f), P(16f, 16f));
            icon.preserveAspect = true;

            RectTransform textArea = MakeRect("TextArea", content);
            Stretch(textArea, P(iconSlot, pad), P(-4f, -pad));

            Text title = MakeText("Title", textArea, "Row title", Normal, theme.textMain, TextAnchor.UpperLeft, face: Face.Head);
            title.rectTransform.anchorMin = new Vector2(0f, 1f);
            title.rectTransform.anchorMax = new Vector2(1f, 1f);
            title.rectTransform.offsetMin = new Vector2(0f, -titleLine);
            title.rectTransform.offsetMax = Vector2.zero;
            title.OneLine(cut: true);

            Text subtitle = MakeText("Subtitle", textArea, "Subtitle", Normal, theme.textMuted, TextAnchor.UpperLeft);
            Stretch(subtitle.rectTransform, P(0f, 3f), new Vector2(0f, -titleLine)); // room for the bar below it

            UiBar bar = MakeBar("Bar", textArea, new[] { theme.barFill }, markers: 0);
            RectTransform brt = (RectTransform)bar.transform;
            brt.anchorMin = new Vector2(0f, 0f);
            brt.anchorMax = new Vector2(1f, 0f);
            brt.offsetMin = Vector2.zero;
            brt.offsetMax = P(0f, 3f);

            UiButton a = MakeButton("ButtonA", rt, "Action", big: false);
            Place((RectTransform)a.transform, rightLow, rightLow, rightLow, P(-3f, pad), P(41f, 14f));
            AddViewSign(a);
            UiButton b = MakeButton("ButtonB", rt, "Other", big: false);
            Place((RectTransform)b.transform, rightLow, rightLow, rightLow, P(-45f, pad), P(41f, 14f));

            UiToggle toggle = MakeCheckbox("Checkbox", rt);
            Place((RectTransform)toggle.transform, right, right, right, P(-6f, 0f), P(12f, 12f));

            UiStepper stepper = MakeStepper("Stepper", rt, 122f, plate: false);
            Place((RectTransform)stepper.transform, right, right, right, P(-4f, arrowUp), P(122f, 17f));

            Image arrow = MakeImage("OpenArrow", rt, theme.arrowRight.normal, false);
            Place(arrow.rectTransform, right, right, right, P(-4f, arrowUp), P(12f, 17f));

            UiHoverOutline ring = AddHoverRing(go);

            UiListRow row = go.AddComponent<UiListRow>();
            row.Configure(frame, icon, plate.gameObject, textArea, title, subtitle, bar, a, b, toggle, stepper, whole, ring, arrow, group,
                theme.row, theme.rowHighlight, theme.arrowRight.normal, theme.arrowRight.pressed);
            row.ConfigureSizes(U, P(height), P(20f), titleLine, P(3f), P(iconSlot), P(6f), P(20f), P(125f), P(16f));
            row.ConfigureButtons(P(36f), P(28f), P(72f));
            row.ConfigureTooltip(go.AddComponent<UiTooltipTarget>());
            AddMark(row);
            // What an ordinary row shows: icon, texts, bar, one button.
            b.gameObject.SetActive(false);
            toggle.gameObject.SetActive(false);
            stepper.gameObject.SetActive(false);
            arrow.gameObject.SetActive(false);
            return SavePrefab<UiListRow>(go, RowPrefabPath);
        }

        // ------------------------------------------------------------------ Rails and control panel

        private static void BuildLeftRailPrefab()
        {
            RectTransform rt = MakeRailRoot("PF_LeftRail", mirrored: true);
            Place(rt, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero, P(RailWidth, RailHeight));
            (WidgetPanelId id, Sprite icon, string name)[] buttons =
            {
                (WidgetPanelId.Quests, theme.iconQuests, "QuestsButton"),      // the star
                (WidgetPanelId.Shop, theme.iconShop, "ShopButton"),
                (WidgetPanelId.Profile, theme.iconProfile, "ProfileButton"),   // the conductor's cap
                (WidgetPanelId.Settings, theme.iconSettings, "SettingsButton"),
            };
            for (int i = 0; i < buttons.Length; i++)
                MakeRailButton(buttons[i].name, rt, buttons[i].id, buttons[i].icon, P(2f, -1f - i * 26f));
            SavePrefab<RectTransform>(rt.gameObject, LeftRailPrefabPath);
        }

        /// <summary>Top to bottom: Map, Fleet manager, Inventory, Tech tree.</summary>
        private static void BuildTrainRailPrefab()
        {
            RectTransform rt = MakeRailRoot("PF_TrainRail", mirrored: false);
            Place(rt, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), P(-(ControlWidth + MapWidth), 0f), P(RailWidth, RailHeight));
            (WidgetPanelId id, Sprite icon, string name)[] buttons =
            {
                (WidgetPanelId.Map, theme.iconMap, "MapButton"),
                (WidgetPanelId.Fleet, theme.iconLines, "FleetButton"),
                (WidgetPanelId.Inventory, theme.iconInventory, "InventoryButton"),
                (WidgetPanelId.Research, theme.iconResearch, "ResearchButton"),
            };
            for (int i = 0; i < buttons.Length; i++)
                MakeRailButton(buttons[i].name, rt, buttons[i].id, buttons[i].icon, P(3f, -1f - i * 26f));
            SavePrefab<RectTransform>(rt.gameObject, TrainRailPrefabPath);
        }

        private static RectTransform MakeRailRoot(string name, bool mirrored)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            RectTransform rt = (RectTransform)go.transform;
            Image post = MakeImage("Post", rt, theme.consoleRail, true, raycast: true);
            Stretch(post.rectTransform, Vector2.zero, Vector2.zero);
            if (mirrored) post.rectTransform.localScale = new Vector3(-1f, 1f, 1f);
            return rt;
        }

        /// <summary>Square kit button (24 × 25 art pixels) with an 18 × 18 icon centred on its face, and an exclamation mark.</summary>
        private static WidgetRailButton MakeRailButton(string name, RectTransform parent, WidgetPanelId id, Sprite iconSprite, Vector2 pos)
        {
            Image bg = MakeImage(name, parent, theme.squareButton.normal, true, raycast: true);
            Place(bg.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), pos, P(24f, 25f));
            Button btn = bg.gameObject.AddComponent<Button>();
            SwapSprites(btn, bg, theme.squareButton);

            Image icon = MakeImage("Icon", bg.rectTransform, iconSprite, false);
            Place(icon.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), P(0f, 0.5f), P(18f, 18f));
            icon.preserveAspect = true;
            UiPressNudge nudge = AddNudge(bg.gameObject, btn, icon.rectTransform);

            Image badge = MakeImage("Badge", bg.rectTransform, theme.badge, false);
            Place(badge.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), P(1f, 1f), P(7f, 16f));
            badge.gameObject.SetActive(false);

            WidgetRailButton rb = bg.gameObject.AddComponent<WidgetRailButton>();
            rb.Configure(id, btn, bg, nudge, theme.squareButton, badge.gameObject);
            if (id == WidgetPanelId.None)
            {
                // Free slot for a later feature: visible but inert.
                btn.interactable = false;
                bg.gameObject.AddComponent<CanvasGroup>().alpha = 0.6f;
            }
            return rb;
        }

        /// <summary>Instruments from the kit's slider and scrollbar (see <see cref="ControlPanelView"/>).</summary>
        private static void BuildControlPanelPrefab()
        {
            GameObject go = new GameObject("PF_ControlPanel", typeof(RectTransform));
            RectTransform rt = (RectTransform)go.transform;
            Place(rt, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), P(-MapWidth, 0f), P(ControlWidth, ControlHeight));
            Image body = MakeImage("Body", rt, theme.consoleControl, true, raycast: true);
            Stretch(body.rectTransform, Vector2.zero, Vector2.zero);

            Vector2 topLeft = new Vector2(0f, 1f);
            // Left = brake (up is off), right = speed (middle is normal).
            Image brakeTrack = MakeImage("BrakeTrack", rt, theme.scrollTrack, true);
            Place(brakeTrack.rectTransform, topLeft, topLeft, topLeft, P(10f, -LeverTop), P(4f, 44f));
            Image brake = MakeImage("Lever", brakeTrack.rectTransform, theme.scrollHandle.normal, false);
            Center(brake.rectTransform, P(16f, 10f));
            brake.rectTransform.anchoredPosition = P(0f, 22f);

            Image speedTrack = MakeImage("SpeedTrack", rt, theme.scrollTrack, true);
            Place(speedTrack.rectTransform, topLeft, topLeft, topLeft, P(31f, -LeverTop), P(4f, 44f));
            Image speed = MakeImage("Lever", speedTrack.rectTransform, theme.scrollHandle.normal, false);
            Center(speed.rectTransform, P(16f, 10f));

            ControlPanelView view = go.AddComponent<ControlPanelView>();
            DressLevers(view, brakeTrack, brake, speedTrack, speed);

            view.Configure(brakeTrack.GetComponent<UiLever>(), speedTrack.GetComponent<UiLever>(),
                speedTrack.transform.Find("HotMark") as RectTransform, speedTrack.transform.Find("SlowMark") as RectTransform, U);
            DressWear(view, rt);
            AddResets(view, rt);
            AddHornButton(rt);
            AddSpeedDisplay(view, rt);
            SavePrefab<RectTransform>(go, ControlPanelPrefabPath);
        }

        /// <summary>Upper end of the two lever tracks, from the panel's top (art pixels).</summary>
        private const float LeverTop = 32f;

        /// <summary>The slider on top: how worn out the train is, and the percent (or what a lever does) under it.</summary>
        private static void DressWear(ControlPanelView view, RectTransform panel)
        {
            Vector2 topLeft = new Vector2(0f, 1f);
            Transform old = panel.Find("WearBar");
            Image bar = old != null ? old.GetComponent<Image>() : MakeImage("WearBar", panel, theme.barEmpty, true);
            if (old == null) Place(bar.rectTransform, topLeft, topLeft, topLeft, P(4f, -3f), P(36f, 3f));
            bar.raycastTarget = true; // for the tooltip
            bar.raycastPadding = new Vector4(-4f, -4f, -4f, -4f) * U;

            Transform inner = bar.transform.Find("Inside");
            RectTransform inside = inner as RectTransform;
            if (inside == null)
            {
                inside = MakeRect("Inside", bar.rectTransform);
                Stretch(inside, P(1f, 1f), P(-1f, -1f));
            }
            Image fill = EnsureImage(inside, "Fill", null, false, false);
            Stretch(fill.rectTransform, Vector2.zero, Vector2.zero);
            fill.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            fill.color = new Color32(0xF0, 0xB0, 0x3C, 0xFF);
            inside.SetAsFirstSibling();

            Image knob = EnsureImage(bar.transform, "Knob", theme.sliderKnob.normal, false, false);
            Center(knob.rectTransform, P(10f, 10f));
            knob.rectTransform.anchoredPosition = P(0f, 0.5f); // 10 high on a bar of 3: on whole pixels again
            knob.transform.SetAsLastSibling();

            Transform oldText = panel.Find("Readout");
            Text text = oldText != null ? oldText.GetComponent<Text>() : MakeText("Readout", panel, "Worn 50%", Normal, theme.textLight, TextAnchor.MiddleCenter, Ink.Edge);
            if (oldText == null) Place(text.rectTransform, topLeft, topLeft, topLeft, P(1f, -8f), P(42f, 9f));
            text.OneLine(cut: false);

            UiTooltipTarget tip = bar.GetComponent<UiTooltipTarget>();
            if (tip == null) tip = bar.gameObject.AddComponent<UiTooltipTarget>();
            tip.Text = "How worn out this train is";
            view.ConfigureWear(knob.rectTransform, fill, text);
        }

        /// <summary>A round button under each lever that puts it back to normal. Existing ones are left as they are.</summary>
        private static bool AddResets(ControlPanelView view, RectTransform panel)
        {
            Button Reset(string name, float middle, string help)
            {
                if (panel.Find(name) is Transform old) return old.GetComponent<Button>();
                Image img = MakeImage(name, panel, theme.leverReset.normal, false, raycast: true);
                Vector2 topLeft = new Vector2(0f, 1f);
                Place(img.rectTransform, topLeft, topLeft, new Vector2(0.5f, 1f), P(middle, -87f), P(12f, 15f));
                Button b = img.gameObject.AddComponent<Button>();
                SwapSprites(b, img, theme.leverReset);
                img.gameObject.AddComponent<UiTooltipTarget>().Text = help;
                return b;
            }

            bool added = panel.Find("BrakeReset") == null || panel.Find("SpeedReset") == null;
            view.ConfigureResets(Reset("BrakeReset", 12f, "Lets the brake go."), Reset("SpeedReset", 33f, "Back to normal speed."));
            return added;
        }

        /// <summary>Puts the two reset buttons into the existing control panel prefab, without rebuilding it.</summary>
        public static bool AddLeverResets()
        {
            theme = EnsureTheme();
            bool added = false;
            EditPrefab(ControlPanelPrefabPath, root =>
            {
                ControlPanelView view = root.GetComponent<ControlPanelView>();
                return added = view != null && theme.leverReset.IsSet && AddResets(view, (RectTransform)root.transform);
            });
            return added;
        }

        /// <summary>Under the map: the selected train line on a plate between two arrows. An existing one is left as it is.</summary>
        private static LineSwitchView EnsureLineSwitch(RectTransform device)
        {
            // The place's name was here before; the plate shows the town under the mouse now.
            if (device.Find("ZoomBadge") is RectTransform badge) badge.gameObject.SetActive(false);
            if (device.Find("LineSwitch") is RectTransform there && there.TryGetComponent(out LineSwitchView old)) return old;

            Vector2 bottom = new Vector2(0.5f, 0f);
            RectTransform row = MakeRect("LineSwitch", device);
            Place(row, bottom, bottom, bottom, P(4.5f, 2f), P(152f, 17f));
            Button previous = MakeArrow("PreviousLine", row, theme.arrowLeft);
            Place((RectTransform)previous.transform, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero, P(12f, 17f));
            Button next = MakeArrow("NextLine", row, theme.arrowRight);
            Place((RectTransform)next.transform, Vector2.zero, Vector2.zero, Vector2.zero, P(140f, 0f), P(12f, 17f));
            Image plate = MakeImage("LinePlate", row, theme.namePlate, true);
            Place(plate.rectTransform, Vector2.zero, Vector2.zero, Vector2.zero, P(14f, 1f), P(124f, 14f));
            Text line = MakeText("LineName", plate.rectTransform, "Train 1", Normal, theme.textOnPlate, TextAnchor.MiddleCenter, face: Face.Head);
            Stretch(line.rectTransform, P(3f, 2f), P(-3f, -1f));
            line.OneLine(cut: true);
            LineSwitchView view = row.gameObject.AddComponent<LineSwitchView>();
            view.Configure(previous, next, line);
            return view;
        }

        /// <summary>
        /// Changes the existing control panel and map device prefabs without rebuilding them: the top slider shows the wear,
        /// the line's arrows and plate move from the panel to under the map. Hand edits to everything else stay.
        /// </summary>
        public static string MoveLineSwitchUnderMap()
        {
            theme = EnsureTheme();
            System.Text.StringBuilder log = new System.Text.StringBuilder();
            EditPrefab(ControlPanelPrefabPath, root =>
            {
                ControlPanelView view = root.GetComponent<ControlPanelView>();
                RectTransform panel = (RectTransform)root.transform;
                if (view == null || panel.Find("Readout") != null) return false;
                foreach (string gone in new[] { "PreviousLine", "NextLine", "LineNumber", "LinePlate" })
                    if (panel.Find(gone) is Transform t) Object.DestroyImmediate(t.gameObject);
                if (panel.Find("TripBar") is Transform bar) bar.name = "WearBar";
                foreach (string lever in new[] { "BrakeTrack", "SpeedTrack" }) // room for the percent
                    if (panel.Find(lever) is RectTransform l) l.anchoredPosition = new Vector2(l.anchoredPosition.x, P(LeverTop) * -1f);
                DressWear(view, panel);
                log.Append("control panel; ");
                return true;
            });
            EditPrefab(WidgetPrefabAndSceneBuilder.MiniMapPrefabPath, root =>
            {
                MiniMapWidgetView view = root.GetComponent<MiniMapWidgetView>();
                if (view == null || !(root.transform.Find("DeviceFrame") is RectTransform device) || device.Find("LineSwitch") != null) return false;
                view.ConfigureLineSwitch(EnsureLineSwitch(device));
                log.Append("map device; ");
                return true;
            });
            return log.Length > 0 ? log.ToString() : "nothing to do";
        }

        /// <summary>
        /// Makes the two handles draggable and paints the speed track: red where the engine gets hot, blue where
        /// passengers get bored, a light notch at normal speed.
        /// </summary>
        private static void DressLevers(ControlPanelView view, Image brakeTrack, Image brake, Image speedTrack, Image speed)
        {
            UiLever Lever(Image track, Image grip)
            {
                track.raycastTarget = true;
                track.raycastPadding = new Vector4(-6f, -5f, -6f, -5f) * U; // the handle is wider than its track
                UiLever lever = track.GetComponent<UiLever>();
                if (lever == null) lever = track.gameObject.AddComponent<UiLever>();
                lever.Configure(grip.rectTransform, theme.scrollHandle, U);
                return lever;
            }

            RectTransform Mark(string name, Color color, float edge, Vector2 size)
            {
                Transform old = speedTrack.transform.Find(name);
                Image m = old != null ? old.GetComponent<Image>() : MakeImage(name, speedTrack.rectTransform, null, false);
                m.color = color;
                Vector2 at = new Vector2(0.5f, edge);
                Place(m.rectTransform, at, at, at, Vector2.zero, size);
                m.transform.SetAsFirstSibling(); // under the handle
                return m.rectTransform;
            }

            RectTransform hot = Mark("HotMark", new Color32(0xE8, 0x3B, 0x2E, 0xFF), 1f, P(2f, 11f));
            RectTransform slow = Mark("SlowMark", new Color32(0x4F, 0x8F, 0xD6, 0xFF), 0f, P(2f, 11f));
            Mark("NormalMark", theme.textLight, 0.5f, P(8f, 2f));
            view.ConfigureLevers(Lever(brakeTrack, brake), Lever(speedTrack, speed), hot, slow);
        }

        /// <summary>
        /// Turns the two instruments of an existing control panel prefab into levers, without rebuilding it: hand edits to its
        /// look and places stay.
        /// </summary>
        public static bool AddConsoleLevers()
        {
            GameObject asset = AssetDatabase.LoadAssetAtPath<GameObject>(ControlPanelPrefabPath);
            if (asset == null || asset.GetComponentInChildren<UiLever>(true) != null) return false;
            if (theme == null) theme = AssetDatabase.LoadAssetAtPath<UiTheme>(ThemeAssetPath);
            GameObject root = PrefabUtility.LoadPrefabContents(ControlPanelPrefabPath);
            try
            {
                Transform left = root.transform.Find("SpeedTrack"), right = root.transform.Find("ConditionTrack");
                ControlPanelView view = root.GetComponent<ControlPanelView>();
                if (left == null || right == null || view == null) return false;
                left.name = "BrakeTrack";
                right.name = "SpeedTrack";
                Image brake = left.Find("Lever").GetComponent<Image>(), speed = right.Find("Lever").GetComponent<Image>();
                brake.rectTransform.anchoredPosition = new Vector2(brake.rectTransform.anchoredPosition.x, ((RectTransform)left).rect.height * 0.5f);
                DressLevers(view, left.GetComponent<Image>(), brake, right.GetComponent<Image>(), speed);
                PrefabUtility.SaveAsPrefabAsset(root, ControlPanelPrefabPath);
                return true;
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        // ------------------------------------------------------------------ Windows

        /// <summary>
        /// A window on the kit's UIBase: icon on the metal plate, title in the band, close button in the corner, a
        /// header to drag it by, and the empty body on the paper area. <paramref name="size"/> is in art pixels. Windows
        /// from the right rail stand above it and the control panel, next to the map device.
        /// </summary>
        private static RectTransform MakeWindow(string name, string titleText, Sprite iconSprite, Vector2 size, bool rightSide,
            out Text title, out Button close, out PanelDragHandle handle, out RectTransform body)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            RectTransform rt = (RectTransform)go.transform;
            if (rightSide)
                Place(rt, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), P(-(MapWidth + 3f), ControlHeight + 3f), P(size.x, size.y));
            else
                Place(rt, Vector2.zero, Vector2.zero, Vector2.zero, new Vector2(P(RailWidth + 2f), PanelBottom), P(size.x, size.y));
            Image frame = go.AddComponent<Image>();
            DressBoard(frame, name.Replace("PF_Panel_", ""));
            frame.raycastTarget = true;

            Image drag = MakeImage("DragArea", rt, null, false, raycast: true);
            drag.color = new Color(1f, 1f, 1f, 0f);
            Place(drag.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, P(0f, 19f));
            handle = drag.gameObject.AddComponent<PanelDragHandle>();

            Image icon = MakeImage("Icon", rt, iconSprite, false);
            Place(icon.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), P(2f, -6f), P(18f, 18f));
            icon.preserveAspect = true;

            title = MakeText("Title", rt, titleText, Big, theme.textTitle, TextAnchor.MiddleLeft, Ink.Contour, Face.Head);
            Place(title.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), P(27f, -3f), P(150f, 12f));
            title.OneLine(cut: false);

            Image closeImg = MakeImage("CloseButton", rt, theme.closeButton.normal, false, raycast: true);
            Place(closeImg.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), P(-1f, 1f), P(20f, 21f));
            close = closeImg.gameObject.AddComponent<Button>();
            SwapSprites(close, closeImg, theme.closeButton);

            body = MakeRect("Body", rt);
            Stretch(body, P(BodyLeft, BodyBottom), P(-BodyRight, -BodyTop)); // below the icon plate
            return rt;
        }

        private static void BuildPanelPrefab(PanelSpec spec, UiListRow rowPrefab)
        {
            RectTransform rt = MakeWindow($"PF_Panel_{spec.Name}", spec.Name, spec.Icon(theme), spec.Size.sqrMagnitude > 1f ? spec.Size : PanelSize,
                spec.RightSide, out Text title, out Button close, out PanelDragHandle handle, out RectTransform body);
            UnityEngine.UI.HorizontalLayoutGroup hl = body.gameObject.AddComponent<UnityEngine.UI.HorizontalLayoutGroup>();
            hl.spacing = P(8f);
            hl.childControlWidth = true;
            hl.childControlHeight = true;
            hl.childForceExpandWidth = false;
            hl.childForceExpandHeight = true;

            PanelColumn left = MakeColumn("LeftColumn", body, spec.Left, rowPrefab);
            if (spec.LeftWidth > 0f && left.TryGetComponent(out UnityEngine.UI.LayoutElement leftLe))
            {
                leftLe.minWidth = leftLe.preferredWidth = P(spec.LeftWidth);
                leftLe.flexibleWidth = 0f;
            }
            PanelColumn right = spec.OneColumn ? null : MakeColumn("RightColumn", body, spec.Right, rowPrefab);
            WidgetPanel panel = (WidgetPanel)rt.gameObject.AddComponent(spec.Component);
            if (panel is InventoryPanel inventory) AddInventoryTabs(rt, inventory, rowPrefab);
            if (panel is ShopPanel shop) AddShopTabs(rt, shop, left, BuildShopCardPrefab());
            if (panel is ProfilePanel profile) AddProfileTabs(rt, profile, rowPrefab);
            if (panel is RoutePanel route) AddRouteMode(left.transform, route);
            if (panel is FleetPanel fleet) { AddParts(fleet, right, BuildPartCardPrefab()); AddLineName(fleet, left); }
            FinishPanel(rt, panel, title, close, left, right, handle);
            SizeWindow(rt, spec);
            if (spec.Name == "Profile") RoomForMarks(rt);
            SavePrefab<RectTransform>(rt.gameObject, PanelPrefabPath(spec.Name));
        }

        private static void FinishPanel(RectTransform rt, WidgetPanel panel, Text title, Button close, PanelColumn left, PanelColumn right, PanelDragHandle handle)
        {
            panel.Configure(title, close, left, right);
            title.text = panel.Title;
            AddInfoButton(rt, panel);
            SerializedObject so = new SerializedObject(panel);
            SerializedProperty dh = so.FindProperty("dragHandle");
            if (dh == null) return;
            dh.objectReferenceValue = handle;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>Heading, info text, optional bar, scrolling list and footer buttons.</summary>
        private static PanelColumn MakeColumn(string name, Transform parent, ColumnSpec spec, UiListRow rowPrefab)
        {
            RectTransform rt = MakeRect(name, parent);
            // Equal columns regardless of how long their text is.
            UnityEngine.UI.LayoutElement colLe = rt.gameObject.AddComponent<UnityEngine.UI.LayoutElement>();
            colLe.minWidth = 100f;
            colLe.preferredWidth = 100f;
            colLe.flexibleWidth = 1f;
            colLe.layoutPriority = 2;
            UnityEngine.UI.VerticalLayoutGroup vl = rt.gameObject.AddComponent<UnityEngine.UI.VerticalLayoutGroup>();
            vl.spacing = P(2f);
            vl.childControlWidth = true;
            vl.childControlHeight = true;
            vl.childForceExpandWidth = true;
            vl.childForceExpandHeight = false;

            Text header = MakeText("Header", rt, "Header", Normal, theme.textTitle, TextAnchor.MiddleLeft, Ink.Contour, Face.Head);
            LayoutHeight(header.gameObject, P(Line));
            header.OneLine(cut: true);

            Text info = MakeText("Info", rt, "Info", Normal, theme.textMuted, TextAnchor.UpperLeft);

            UiBar bar = null;
            if (spec.Bar != BarKind.None)
            {
                Sprite[] fills;
                switch (spec.Bar)
                {
                    case BarKind.Condition: fills = new[] { theme.barFillGood, theme.barFill, theme.barFillBad }; break;
                    case BarKind.Cargo: fills = new[] { theme.barFillInfo, theme.barFill, theme.barFillBad }; break;
                    default: fills = new[] { theme.barFill }; break;
                }
                bar = MakeLabeledBar("Bar", rt, fills);
            }

            RectTransform list = MakeList("List", rt, vertical: true, horizontal: false, out UnityEngine.UI.ScrollRect scroll, out RectTransform content);
            UnityEngine.UI.LayoutElement listLe = list.gameObject.AddComponent<UnityEngine.UI.LayoutElement>();
            listLe.minHeight = P(26f);
            listLe.flexibleHeight = 1f;
            UnityEngine.UI.VerticalLayoutGroup cl = content.gameObject.AddComponent<UnityEngine.UI.VerticalLayoutGroup>();
            cl.spacing = P(2f);
            cl.childControlWidth = true;
            cl.childControlHeight = true;
            cl.childForceExpandWidth = true;
            cl.childForceExpandHeight = false;
            UnityEngine.UI.ContentSizeFitter fit = content.gameObject.AddComponent<UnityEngine.UI.ContentSizeFitter>();
            fit.verticalFit = UnityEngine.UI.ContentSizeFitter.FitMode.PreferredSize;

            Text empty = MakeText("EmptyHint", list, "Nothing here yet.", Normal, theme.textMuted, TextAnchor.UpperLeft);
            Stretch(empty.rectTransform, P(0f, 3f), P(-Gutter, -2f)); // clear of the scrollbar
            empty.gameObject.SetActive(false);

            GameObject footerRoot = null;
            List<UiButton> footers = new List<UiButton>();
            if (spec.Footers > 0)
            {
                RectTransform footer = MakeRect("Footer", rt);
                LayoutHeight(footer.gameObject, P(19f)); // the orange button's own height
                UnityEngine.UI.HorizontalLayoutGroup fl = footer.gameObject.AddComponent<UnityEngine.UI.HorizontalLayoutGroup>();
                fl.spacing = P(3f);
                fl.childControlWidth = true;
                fl.childControlHeight = true;
                fl.childForceExpandWidth = true;
                fl.childForceExpandHeight = true;
                for (int i = 0; i < spec.Footers; i++)
                {
                    UiButton f = MakeButton($"FooterButton_{i}", footer, "Action", big: true);
                    UnityEngine.UI.LayoutElement le = f.gameObject.AddComponent<UnityEngine.UI.LayoutElement>();
                    le.minWidth = P(49f); // narrower and the orange button's shine would be squeezed
                    le.preferredWidth = P(49f);
                    le.flexibleWidth = 1f;
                    footers.Add(f);
                }
                footerRoot = footer.gameObject;
            }

            PanelColumn col = rt.gameObject.AddComponent<PanelColumn>();
            col.Configure(header, info, bar, list.gameObject, content, rowPrefab, empty, footerRoot, footers.ToArray());
            return col;
        }

        /// <summary>Scroll area: masked viewport, content and the kit's scrollbar(s) that hide when everything fits.</summary>
        private static RectTransform MakeList(string name, Transform parent, bool vertical, bool horizontal, out UnityEngine.UI.ScrollRect scroll, out RectTransform content)
        {
            Image area = MakeImage(name, parent, null, false, raycast: true);
            area.color = new Color(1f, 1f, 1f, 0f); // catches the mouse wheel between rows
            scroll = area.gameObject.AddComponent<UnityEngine.UI.ScrollRect>();
            scroll.horizontal = horizontal;
            scroll.vertical = vertical;
            scroll.movementType = UnityEngine.UI.ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = P(14f);
            area.gameObject.AddComponent<UiDragCapture>();

            RectTransform viewport = MakeRect("Viewport", area.rectTransform);
            Stretch(viewport, P(0f, horizontal ? GutterBelow : 0f), P(vertical ? -Gutter : 0f, 0f));
            viewport.gameObject.AddComponent<UnityEngine.UI.RectMask2D>();

            content = MakeRect("Content", viewport);
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = new Vector2(horizontal ? 0f : 1f, 1f);
            content.pivot = new Vector2(horizontal ? 0f : 0.5f, 1f);
            content.anchoredPosition = Vector2.zero;
            content.sizeDelta = horizontal ? new Vector2(800f, 600f) : Vector2.zero;
            scroll.viewport = viewport;
            scroll.content = content;

            if (vertical) MakeScrollbar(area.rectTransform, scroll, false, horizontal ? GutterBelow : 0f);
            if (horizontal) MakeScrollbar(area.rectTransform, scroll, true, vertical ? Gutter : 0f);
            return area.rectTransform;
        }

        /// <summary>Art pixels a list gives up for its scrollbar: at the right, and below for a sideways one.</summary>
        private const float Gutter = 18f, GutterBelow = 12f;

        private static void MakeScrollbar(RectTransform area, UnityEngine.UI.ScrollRect scroll, bool horizontal, float endGap)
        {
            RectTransform bar = MakeRect(horizontal ? "ScrollbarBottom" : "Scrollbar", area);
            if (horizontal) Place(bar, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0f), Vector2.zero, P(-endGap, 10f));
            else Place(bar, new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(1f, 1f), Vector2.zero, P(16f, -endGap));

            Image parts = MakeImage("Parts", bar, null, false, raycast: true);
            parts.color = new Color(1f, 1f, 1f, 0f);
            Stretch(parts.rectTransform, Vector2.zero, Vector2.zero);
            Image track = MakeImage("Track", parts.rectTransform, horizontal ? theme.barEmpty : theme.scrollTrack, true, raycast: true);
            Image handle;
            if (horizontal)
            {
                Place(track.rectTransform, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f), P(0f, 0.5f), P(0f, 3f));
                handle = MakeImage("Handle", track.rectTransform, theme.sliderKnob.normal, false, raycast: true);
                Place(handle.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), P(0f, -0.5f), P(10f, 10f));
            }
            else
            {
                Place(track.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), Vector2.zero, P(4f, 0f));
                handle = MakeImage("Handle", track.rectTransform, theme.sliderKnob.normal, false, raycast: true);
                Place(handle.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), Vector2.zero, P(10f, 10f));
            }
            UiScrollbar sb = bar.gameObject.AddComponent<UiScrollbar>();
            sb.Configure(scroll, track.rectTransform, handle.rectTransform, parts.gameObject, horizontal, P(horizontal ? GutterBelow : Gutter), U);
            SwapSprites(sb, handle, theme.sliderKnob);
            bar.gameObject.AddComponent<UiDragCapture>();
        }

        // ------------------------------------------------------------------ Research (tech tree)

        /// <summary>One box of the tree: the kit's TechPlate, icon, title, status, progress, and a big picture for when it is zoomed far out.</summary>
        private static TechSlotCard BuildTechCardPrefab()
        {
            GameObject go = new GameObject("PF_TechSlotCard", typeof(RectTransform));
            RectTransform rt = (RectTransform)go.transform;
            Image frame = go.AddComponent<Image>();
            Dress(frame, theme.techPlate, true); // only its plain middle changes size
            frame.raycastTarget = true;
            Button btn = go.AddComponent<Button>();
            PlainButton(btn, frame);

            RectTransform inner = MakeRect("Content", rt);
            Stretch(inner, Vector2.zero, Vector2.zero);
            CanvasGroup group = inner.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;

            Text title = MakeText("Title", inner, "Model", Normal, theme.textLight, TextAnchor.MiddleLeft, Ink.Edge, face: Face.Head);

            Image icon = MakeImage("Icon", inner, theme.iconLines, false);
            icon.preserveAspect = true;

            Text status = MakeText("Status", inner, "", Normal, theme.textLight, TextAnchor.UpperLeft, Ink.Edge);

            UiBar bar = MakeBar("Progress", inner, new[] { theme.barFill }, markers: 0);
            bar.gameObject.SetActive(false);

            Image picked = MakeImage("Selected", rt, theme.outline, true);
            Stretch(picked.rectTransform, P(-2f, -2f), P(2f, 2f));
            picked.gameObject.SetActive(false);
            AddHoverRing(go);

            TechSlotCard card = go.AddComponent<TechSlotCard>();
            card.Configure(btn, frame, icon, picked, title, status, bar, group);
            AddLock(card, inner);
            LayOutTechCard(card);
            return SavePrefab<TechSlotCard>(go, TechCardPrefabPath);
        }

        /// <summary>
        /// Puts the parts of a box in their places: the picture on the left, beside it two lines for the name and one for the
        /// status, the lock on the picture's corner. Adds the big picture of the far zoom if it isn't there.
        /// </summary>
        private static void LayOutTechCard(TechSlotCard card)
        {
            RectTransform rt = card.Rect, inner = (RectTransform)rt.Find("Content");
            TechTreeLayout sizes = new TechTreeLayout();
            sizes.SetArtPixel(U);
            rt.sizeDelta = new Vector2(sizes.CellWidth, sizes.CellHeight);
            Vector2 topLeft = new Vector2(0f, 1f), topRight = new Vector2(1f, 1f);
            Text title = inner.Find("Title").GetComponent<Text>(), status = inner.Find("Status").GetComponent<Text>();
            Place(title.rectTransform, topLeft, topRight, topLeft, P(29f, -4f), P(-31f, 17f));
            title.alignment = UiText.Align(TextAnchor.MiddleLeft);
            title.Wrapped(cut: true);
            Place(status.rectTransform, topLeft, topRight, topLeft, P(29f, -21f), P(-31f, 9f));
            status.OneLine(cut: true);
            Place((RectTransform)inner.Find("Icon"), topLeft, topLeft, topLeft, P(4f, -6f), P(24f, 24f));
            Place((RectTransform)inner.Find("Progress"), Vector2.zero, new Vector2(1f, 0f), Vector2.zero, P(29f, 3f), P(-35f, 3f));
            if (inner.Find("Lock") is RectTransform sign) Place(sign, Vector2.zero, Vector2.zero, Vector2.zero, P(3f, 3f), P(11f, 13f));
            if (card.HasBrief) return;
            Image big = MakeImage("BriefIcon", inner, null, false);
            Vector2 middle = new Vector2(0.5f, 0.5f);
            Place(big.rectTransform, middle, middle, middle, Vector2.zero, P(72f, 30f));
            big.preserveAspect = true;
            big.transform.SetSiblingIndex(inner.Find("Icon").GetSiblingIndex() + 1); // the lock goes over it
            big.gameObject.SetActive(false);
            card.ConfigureBrief(big, card.gameObject.AddComponent<UiTooltipTarget>());
        }

        /// <summary>The + and − of the map in the upper right corner of the tree's board; the wheel zooms instead of scrolling.</summary>
        private static void AddTreeZoom(RectTransform grid, TechTreeGridView view)
        {
            grid.GetComponent<UnityEngine.UI.ScrollRect>().scrollSensitivity = 0f;
            Button Corner(string name, Sprite sign, float y)
            {
                if (grid.Find(name) is Transform there) return there.GetComponent<Button>();
                Button b = MakeSquareButton(name, grid, sign, P(17f, 18f), P(9f, 9f));
                Place((RectTransform)b.transform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), P(-6f, y), P(17f, 18f));
                return b;
            }
            Button plus = Corner("ZoomInButton", theme.signPlus, -6f), minus = Corner("ZoomOutButton", theme.signMinus, -25f);
            view.ConfigureZoom(plus, minus, P(25f));
        }

        /// <summary>Smaller boxes and the zoom for the research window as it is, without rebuilding it.</summary>
        public static void AddResearchZoom()
        {
            theme = EnsureTheme();
            EditPrefab(TechCardPrefabPath, root =>
            {
                LayOutTechCard(root.GetComponent<TechSlotCard>());
                return true;
            });
            EditPrefab(PanelPrefabPath(ResearchPanelName), root =>
            {
                TechTreeGridView view = root.GetComponentInChildren<TechTreeGridView>(true);
                AddTreeZoom((RectTransform)view.transform, view);
                return true;
            });
        }

        private static bool AddLock(TechSlotCard card, RectTransform inner)
        {
            if (card.HasLock) return false;
            Image sign = MakeImage("Lock", inner, theme.techLock, false);
            Vector2 corner = new Vector2(1f, 0f);
            Place(sign.rectTransform, corner, corner, corner, P(-7f, 7f), P(11f, 13f));
            sign.gameObject.SetActive(false);
            card.ConfigureLock(sign);
            return true;
        }

        /// <summary>The tabs stand on the upper edge of the tree's board, right of the window's icon plate.</summary>
        private const float TabsLeft = 24f, TabWidth = 92f, TabsTop = 21f, TabHeight = 14f;

        private static void PlaceTabs(RectTransform tabBar) =>
            Place(tabBar, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), P(TabsLeft, -TabsTop), P(4f * (TabWidth + 2f) - 2f, TabHeight));

        /// <summary>The status line has the title band to itself: from the title to the i.</summary>
        private static void PlaceResearchStatus(RectTransform status) =>
            Place(status, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), P(-43f, -3f), P(-(100f + 43f), 12f));

        /// <summary>The board behind the tree: its frame, the pattern that moves along, dragging with both buttons and no scrollbars.</summary>
        private static void DressTreeBoard(RectTransform grid, TechTreeGridView view)
        {
            Stretch(grid, Vector2.zero, P(-(ResearchDetailWidth + 7f), -(TabsTop + TabHeight - BodyTop)));
            Dress(grid.GetComponent<Image>(), theme.treeBoard, true);
            UnityEngine.UI.ScrollRect scroll = grid.GetComponent<UnityEngine.UI.ScrollRect>();
            scroll.horizontalScrollbar = null;
            scroll.verticalScrollbar = null;
            foreach (string bar in new[] { "Scrollbar", "ScrollbarBottom" })
                if (grid.Find(bar) != null) Object.DestroyImmediate(grid.Find(bar).gameObject);
            Stretch(scroll.viewport, P(3f, 3f), P(-3f, -3f));

            float repeat = theme.treePattern != null ? P(theme.treePattern.rect.width) : P(32f);
            Image pattern = EnsureImage(scroll.viewport, "Pattern", theme.treePattern, false, raycast: false);
            pattern.type = Image.Type.Tiled;
            pattern.transform.SetAsFirstSibling();
            RectTransform sheet = pattern.rectTransform; // one repeat bigger than the board, hung up by its upper left corner
            Stretch(sheet, Vector2.zero, Vector2.zero);
            sheet.pivot = new Vector2(0f, 1f);
            sheet.offsetMin = new Vector2(0f, -repeat);
            sheet.offsetMax = new Vector2(repeat, 0f);
            view.ConfigureBoard(pattern.rectTransform, repeat, theme.textLight);
            if (grid.GetComponent<UiMiddlePan>() == null) grid.gameObject.AddComponent<UiMiddlePan>();
        }

        /// <summary>
        /// Changes the research window and its boxes as they are to the board look, without rebuilding them: board, tabs on
        /// its edge, no scrollbars, lock sign. Returns what it changed.
        /// </summary>
        public static string PutTreeOnBoard()
        {
            theme = EnsureTheme();
            System.Text.StringBuilder log = new System.Text.StringBuilder();
            if (theme.treeBoard == null || theme.treePattern == null || theme.techLock == null) return "sprites missing";
            EditPrefab(TechCardPrefabPath, root =>
            {
                TechSlotCard card = root.GetComponent<TechSlotCard>();
                bool added = card != null && root.transform.Find("Content") is RectTransform inner && AddLock(card, inner);
                if (added) log.Append("lock; ");
                return added;
            });
            EditPrefab(PanelPrefabPath(ResearchPanelName), root =>
            {
                TechTreeGridView view = root.GetComponentInChildren<TechTreeGridView>(true);
                if (view == null) return false;
                RectTransform grid = (RectTransform)view.transform;
                DressTreeBoard(grid, view);
                if (root.transform.Find("Tabs") is RectTransform tabs) PlaceTabs(tabs);
                if (root.transform.Find("Status") is RectTransform status) PlaceResearchStatus(status);
                Text template = grid.Find("LabelTemplate") != null ? grid.Find("LabelTemplate").GetComponent<Text>() : null;
                if (template != null) Style(template, Normal, theme.textLight, TextAnchor.MiddleLeft, Ink.Edge, face: Face.Head);
                log.Append("board, tabs; ");
                return true;
            });
            return log.ToString();
        }

        /// <summary>
        /// PF_Panel_Research: the tree on its board with one tab per tree on the upper edge, the detail column on the right
        /// and a status line in the title band.
        /// </summary>

        private static void BuildResearchPanelPrefab(UiListRow rowPrefab, TechSlotCard cardPrefab)
        {
            RectTransform rt = MakeWindow($"PF_Panel_{ResearchPanelName}", ResearchPanelName, theme.iconResearch, ResearchPanelSize, false,
                out Text title, out Button close, out PanelDragHandle handle, out RectTransform body);

            // Tabs (one per tree; spare ones hide themselves).
            RectTransform tabBar = MakeRect("Tabs", rt);
            PlaceTabs(tabBar);
            UnityEngine.UI.HorizontalLayoutGroup tl = tabBar.gameObject.AddComponent<UnityEngine.UI.HorizontalLayoutGroup>();
            tl.spacing = P(2f);
            tl.childControlWidth = true;
            tl.childControlHeight = true;
            tl.childForceExpandWidth = false;
            tl.childForceExpandHeight = true;
            List<UiButton> tabs = new List<UiButton>();
            for (int i = 0; i < 4; i++)
            {
                UiButton b = MakeButton($"Tab_{i}", tabBar, "Tab", big: false);
                b.gameObject.AddComponent<UnityEngine.UI.LayoutElement>().preferredWidth = P(TabWidth);
                tabs.Add(b);
            }

            Text status = MakeText("Status", rt, "", Normal, theme.textMuted, TextAnchor.MiddleRight);
            PlaceResearchStatus(status.rectTransform);
            status.OneLine(cut: true);

            RectTransform grid = MakeList("TreeGrid", body, vertical: true, horizontal: true, out UnityEngine.UI.ScrollRect scroll, out RectTransform content);
            // Label template lives outside Content (Content is cleared on every rebuild).
            Text template = MakeText("LabelTemplate", grid, "Label", Normal, theme.textLight, TextAnchor.MiddleLeft, Ink.Edge, face: Face.Head);
            template.gameObject.SetActive(false);

            TechTreeGridView view = grid.gameObject.AddComponent<TechTreeGridView>();
            view.Configure(scroll, content, cardPrefab, template, theme.eraFrame, theme.namePlate, theme.namePlateQuiet, U);
            DressTreeBoard(grid, view);
            AddTreeZoom(grid, view);

            // Detail column on the right (progress bar + one footer for Research / Cancel / Craft).
            PanelColumn detail = MakeColumn("DetailColumn", body, new ColumnSpec(BarKind.Progress, 1), rowPrefab);
            DockRight((RectTransform)detail.transform, ResearchDetailWidth);

            TechTreePanel panel = rt.gameObject.AddComponent<TechTreePanel>();
            FinishPanel(rt, panel, title, close, null, detail, handle);
            panel.ConfigureResearch(view, tabs.ToArray(), status);
            SavePrefab<RectTransform>(rt.gameObject, PanelPrefabPath(ResearchPanelName));
        }

        // ------------------------------------------------------------------ Map (big world map)

        /// <summary>
        /// PF_Panel_Map: the masked map viewport (MapZoomPan + Content that the map is copied into at runtime) inside the
        /// kit's screen rim, with zoom buttons, line arrows, region arrows and the town card; on the right what the route brings.
        /// </summary>
        private static void BuildMapPanelPrefab(UiListRow rowPrefab)
        {
            RectTransform rt = MakeWindow($"PF_Panel_{MapPanelName}", MapPanelName, theme.iconMap, MapPanelSize, false,
                out Text title, out Button close, out PanelDragHandle handle, out RectTransform body);

            RectTransform mapView = MakeRect("MapView", body);
            Stretch(mapView, Vector2.zero, P(-(MapSideWidth + 7f), -1f));

            Image viewImg = MakeImage("Viewport", mapView, null, false, raycast: true);
            viewImg.color = new Color32(0x41, 0x3D, 0x53, 0xFF); // the screen's own colour, around the map when zoomed out
            Stretch(viewImg.rectTransform, P(3f, 3f), P(-3f, -3f));
            viewImg.gameObject.AddComponent<UnityEngine.UI.RectMask2D>();
            MapZoomPan zoomPan = viewImg.gameObject.AddComponent<MapZoomPan>();
            RectTransform content = MakeRect("Content", viewImg.rectTransform);
            Center(content, MapContent.MapSize());
            zoomPan.Content = content;

            Image rim = MakeImage("Rim", mapView, theme.consoleScreen, true);
            Stretch(rim.rectTransform, Vector2.zero, Vector2.zero);

            Button Corner(string name, Sprite sign, float y)
            {
                Button b = MakeSquareButton(name, mapView, sign, P(17f, 18f), P(9f, 9f));
                Place((RectTransform)b.transform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), P(-9f, y), P(17f, 18f));
                return b;
            }
            Button plus = Corner("ZoomInButton", theme.signPlus, -9f);
            Button minus = Corner("ZoomOutButton", theme.signMinus, -28f);
            Button fit = Corner("FitButton", theme.signFit, -47f);

            UiStepper lines = MakeStepper("LineArrows", mapView, 100f, plate: true);
            Place((RectTransform)lines.transform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), P(9f, -9f), P(100f, 17f));

            TownCardView card = MakeTownCard(mapView);

            MapPanel panel = rt.gameObject.AddComponent<MapPanel>();
            FinishPanel(rt, panel, title, close, null, null, handle);
            panel.ConfigureMap(viewImg.rectTransform, content, zoomPan, plus, minus, fit, lines, card);
            AddRegionArrows(rt, panel);
            MakeMapSide(body, panel);
            SavePrefab<RectTransform>(rt.gameObject, PanelPrefabPath(MapPanelName));
        }

        /// <summary>The region's name with its arrows at the bottom of the map.</summary>
        private static void AddRegionArrows(RectTransform window, MapPanel panel)
        {
            Transform mapView = window.Find("Body/MapView");
            Vector2 bottom = new Vector2(0.5f, 0f);
            UiStepper region = MakeStepper("RegionArrows", mapView, 150f, plate: true);
            SetSprite((RectTransform)region.transform.Find("Middle/Plate"), theme.namePlateQuiet, true);
            Place((RectTransform)region.transform, bottom, bottom, bottom, P(0f, 7f), P(150f, 17f));
            Transform card = mapView.Find("TownCard");
            if (card != null) region.transform.SetSiblingIndex(card.GetSiblingIndex()); // the card goes over it
            panel.ConfigureRegions(region);
        }

        /// <summary>Small UIBase window next to a station: its icon on the plate, name in the band, two sliders.</summary>
        private static TownCardView MakeTownCard(RectTransform parent)
        {
            Vector2 topLeft = new Vector2(0f, 1f), topRight = new Vector2(1f, 1f);
            Image frame = MakeImage("TownCard", parent, theme.panelFrame, true);
            RectTransform rt = frame.rectTransform;
            Place(rt, Vector2.zero, Vector2.zero, topLeft, P(100f, 140f), P(172f, 84f + 2f * Line));

            Image icon = MakeImage("Icon", rt, theme.iconMap, false);
            Place(icon.rectTransform, topLeft, topLeft, topLeft, P(3f, -7f), P(16f, 16f));
            icon.preserveAspect = true;
            Text title = MakeText("Title", rt, "Station  Lv.1", Big, theme.textTitle, TextAnchor.MiddleLeft, Ink.Contour, Face.Head);
            Place(title.rectTransform, topLeft, topRight, topLeft, P(27f, -3f), P(-33f, 12f));
            title.OneLine(cut: true);

            Text traits = MakeText("Traits", rt, "Commuter town · wants lots of seats, any cargo", Normal, theme.textMuted, TextAnchor.UpperLeft);
            Place(traits.rectTransform, topLeft, topRight, topLeft, P(27f, -20f), P(-35f, 4f * Line + 1f));
            traits.Wrapped(cut: true);

            TownSliderView people = MakeTownSlider("People", rt, "Comfort", "Crowds", -38f - 2f * Line);
            TownSliderView cargo = MakeTownSlider("Cargo", rt, "Careful", "Bulk", -50f - 2f * Line);

            Text fit = MakeText("Fit", rt, "fits this train · click to add", Normal, theme.textAccent, TextAnchor.MiddleLeft);
            Place(fit.rectTransform, topLeft, topRight, topLeft, P(19f, -62f - 2f * Line), P(-27f, 2f * Line));

            TownCardView view = frame.gameObject.AddComponent<TownCardView>();
            view.Configure(title, traits, fit, icon, people, cargo);
            frame.gameObject.SetActive(false);
            return view;
        }

        private static TownSliderView MakeTownSlider(string label, RectTransform parent, string left, string right, float y)
        {
            Vector2 middleLeft = new Vector2(0f, 0.5f);
            RectTransform rt = MakeRect($"Slider_{label}", parent);
            Place(rt, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), P(19f, y), P(-27f, 11f));
            void Word(string name, string text, float x, float width, TextAnchor anchor, Color color)
            {
                Text t = MakeText(name, rt, text, Normal, color, anchor);
                Place(t.rectTransform, middleLeft, middleLeft, middleLeft, P(x, 0f), P(width, 8f));
                t.OneLine(cut: false);
            }
            Word("Label", label, 0f, 27f, TextAnchor.MiddleLeft, theme.textMain);
            Word("Left", left, 26f, 35f, TextAnchor.MiddleRight, theme.textMuted);
            Word("Right", right, 115f, 30f, TextAnchor.MiddleLeft, theme.textMuted);

            Image track = MakeImage("Track", rt, theme.barEmpty, true);
            Place(track.rectTransform, middleLeft, middleLeft, middleLeft, P(66f, 0f), P(44f, 3f));
            Image middle = MakeImage("Middle", track.rectTransform, theme.barTick, false);
            Center(middle.rectTransform, P(1f, 7f));
            Image knob = MakeImage("Knob", track.rectTransform, theme.sliderKnob.normal, false);
            Center(knob.rectTransform, P(10f, 10f));
            knob.rectTransform.anchoredPosition = P(0f, 0.5f);

            TownSliderView view = rt.gameObject.AddComponent<TownSliderView>();
            view.Configure(track.rectTransform, knob.rectTransform, track, U);
            return view;
        }

        // ------------------------------------------------------------------ Parts

        /// <summary>
        /// A text button in every kit colour. <paramref name="big"/> also gives it the orange look (needs 19 × 49 art pixels or more).
        /// </summary>
        private static UiButton MakeButton(string name, Transform parent, string label, bool big)
        {
            Image bg = MakeImage(name, parent, big ? theme.buttonMain.normal : theme.buttonGo.normal, true, raycast: true);
            bg.rectTransform.sizeDelta = big ? P(70f, 19f) : P(41f, 14f);
            Button btn = bg.gameObject.AddComponent<Button>();
            SwapSprites(btn, bg, big ? theme.buttonMain : theme.buttonGo);

            Text lbl = MakeText("Label", bg.rectTransform, label, Normal, theme.textLight, TextAnchor.MiddleCenter, Ink.Edge, face: Face.Head);
            // The face sits above the button's lower edge; a big button keeps some room around a label of two lines.
            if (big) Stretch(lbl.rectTransform, P(4f, 3f), P(-4f, -2f));
            else Stretch(lbl.rectTransform, P(3f, 2f), P(-3f, -1f));
            if (!big) lbl.OneLine(cut: true);
            UiPressNudge nudge = AddNudge(bg.gameObject, btn, lbl.rectTransform);

            UiButton ub = bg.gameObject.AddComponent<UiButton>();
            ub.Configure(btn, bg, lbl, nudge, InkMaterial(Ink.Edge, Face.Head), InkMaterial(Ink.Plain, Face.Head), theme.buttonGo, theme.buttonNeutral, theme.buttonDanger, theme.buttonOpen,
                big ? theme.buttonMain : default, theme.buttonOff, theme.textLight, theme.textOff,
                theme.buttonBuy, theme.textOnBuy, InkMaterial(Ink.Plain, Face.Head));
            return ub;
        }

        /// <summary>The light look with an eye, for <see cref="UiButtonStyle.View"/>.</summary>
        private static void AddViewSign(UiButton button) => AddViewSign(button, theme.signView);

        private static void AddViewSign(UiButton button, Sprite sign)
        {
            Image eye = button.Label.transform.Find("ViewSign")?.GetComponent<Image>();
            if (eye == null) eye = MakeImage("ViewSign", button.Label.rectTransform, sign, false);
            Vector2 middle = new Vector2(0.5f, 0.5f);
            Place(eye.rectTransform, middle, middle, middle, Vector2.zero, P(sign.rect.width, sign.rect.height));
            eye.gameObject.SetActive(false);
            button.ConfigureView(theme.buttonView, eye);
        }

        /// <summary>Gives the first button of the list rows the look with the eye, without a rebuild. The other row prefabs inherit it.</summary>
        public static string AddViewButton()
        {
            theme = EnsureTheme();
            EditPrefab(RowPrefabPath, root =>
            {
                AddViewSign(root.transform.Find("ButtonA").GetComponent<UiButton>());
                return true;
            });
            AssetDatabase.SaveAssets();
            return theme.signView != null && theme.buttonView.IsSet ? "done" : "sprites missing";
        }

        /// <summary>The red exclamation mark over the row's top right corner, like on an app's icon.</summary>
        private static void AddMark(UiListRow row)
        {
            Image mark = (row.transform.Find("Mark") ?? row.transform.Find("Content/Mark"))?.GetComponent<Image>();
            if (mark == null) mark = MakeImage("Mark", row.transform, theme.badge, false);
            mark.transform.SetParent(row.transform, false); // over the buttons
            mark.rectTransform.SetAsLastSibling();
            Vector2 corner = new Vector2(1f, 1f);
            Place(mark.rectTransform, corner, corner, corner, P(2f, 3f), P(theme.badge.rect.width, theme.badge.rect.height));
            mark.gameObject.SetActive(false);
            row.ConfigureMark(mark.gameObject);
        }

        /// <summary>The Profile's list doesn't cut off the part of a mark that stands over the edge of its row.</summary>
        private static void RoomForMarks(Transform panel)
        {
            foreach (UnityEngine.UI.RectMask2D mask in panel.Find("Body/LeftColumn").GetComponentsInChildren<UnityEngine.UI.RectMask2D>(true))
                mask.padding = new Vector4(0f, 0f, -2f, -3f) * U;
        }

        /// <summary>Gives the list rows their exclamation mark, without a rebuild. The other row prefabs inherit it.</summary>
        public static string AddRowMark()
        {
            theme = EnsureTheme();
            EditPrefab(RowPrefabPath, root =>
            {
                AddMark(root.GetComponent<UiListRow>());
                return true;
            });
            EditPrefab(PanelPrefabPath("Profile"), root =>
            {
                RoomForMarks(root.transform);
                return true;
            });
            AssetDatabase.SaveAssets();
            return "done";
        }

        /// <summary>Square kit button with a small sign on it.</summary>
        private static Button MakeSquareButton(string name, Transform parent, Sprite sign, Vector2 size, Vector2 signSize)
        {
            Image bg = MakeImage(name, parent, theme.squareButton.normal, true, raycast: true);
            bg.rectTransform.sizeDelta = size;
            Button b = bg.gameObject.AddComponent<Button>();
            SwapSprites(b, bg, theme.squareButton);
            Image s = MakeImage("Sign", bg.rectTransform, sign, false);
            Place(s.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), P(0f, 0.5f), signSize);
            LookPressedWhenOff(b, theme.squareButton);
            AddNudge(bg.gameObject, b, s.rectTransform, whenOff: true);
            return b;
        }

        private static Button MakeArrow(string name, Transform parent, UiStates look)
        {
            Image img = MakeImage(name, parent, look.normal, false, raycast: true);
            img.rectTransform.sizeDelta = P(12f, 17f);
            Button b = img.gameObject.AddComponent<Button>();
            SwapSprites(b, img, look);
            LookPressedWhenOff(b, look);
            return b;
        }

        private static UiToggle MakeCheckbox(string name, Transform parent)
        {
            Image box = MakeImage(name, parent, theme.checkboxOn, false, raycast: true);
            box.rectTransform.sizeDelta = P(12f, 12f);
            box.raycastPadding = new Vector4(-7f, -7f, -5f, -7f) * U; // easier to hit than it looks
            Button b = box.gameObject.AddComponent<Button>();
            PlainButton(b, box);
            AddHoverRing(box.gameObject, 1f);
            UiToggle t = box.gameObject.AddComponent<UiToggle>();
            t.Configure(b, box, theme.checkboxOff, theme.checkboxOn);
            return t;
        }

        /// <summary>
        /// ◀ value ▶, or value ◀ slider ▶ when it isn't on a <paramref name="plate"/>. <paramref name="width"/> in art pixels.
        /// </summary>
        private static UiStepper MakeStepper(string name, Transform parent, float width, bool plate)
        {
            RectTransform rt = MakeRect(name, parent);
            rt.sizeDelta = P(width, 17f);
            float valueWidth = plate ? 0f : 21f;
            Vector2 left = new Vector2(0f, 0.5f), right = new Vector2(1f, 0.5f);

            Button previous = MakeArrow("Previous", rt, theme.arrowLeft);
            Place((RectTransform)previous.transform, left, left, left, P(valueWidth, 0f), P(12f, 17f));
            Button next = MakeArrow("Next", rt, theme.arrowRight);
            Place((RectTransform)next.transform, right, right, right, Vector2.zero, P(12f, 17f));

            RectTransform middle = MakeRect("Middle", rt);
            Stretch(middle, P(valueWidth + 14f, 0f), P(-14f, 0f));
            Text choice;
            if (plate)
            {
                Image bg = MakeImage("Plate", middle, theme.namePlate, true);
                Place(bg.rectTransform, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f), P(0f, 0.5f), P(0f, 14f));
                choice = MakeText("Value", bg.rectTransform, "Value", Normal, theme.textOnPlate, TextAnchor.MiddleCenter, face: Face.Head);
                Stretch(choice.rectTransform, P(4f, 2f), P(-4f, -1f));
            }
            else
            {
                choice = MakeText("Value", middle, "Value", Normal, theme.textMain, TextAnchor.MiddleCenter);
                Stretch(choice.rectTransform, Vector2.zero, Vector2.zero);
            }
            choice.OneLine(cut: true);

            Text sliderValue = null;
            UnityEngine.UI.Slider slider = null;
            if (!plate)
            {
                sliderValue = MakeText("SliderValue", rt, "80%", Normal, theme.textMain, TextAnchor.MiddleRight);
                Place(sliderValue.rectTransform, left, left, left, Vector2.zero, P(valueWidth - 3f, 12f));
                sliderValue.OneLine(cut: false);
                sliderValue.gameObject.SetActive(false);
                slider = MakeSlider("Slider", middle);
                slider.gameObject.SetActive(false);
            }

            UiStepper st = rt.gameObject.AddComponent<UiStepper>();
            st.Configure(previous, next, choice, sliderValue, slider, plate ? null : rt.gameObject.AddComponent<CanvasGroup>());
            return st;
        }

        /// <summary>Unity slider with the kit's empty bar, filled bar and knob.</summary>
        private static UnityEngine.UI.Slider MakeSlider(string name, RectTransform parent)
        {
            Image hit = MakeImage(name, parent, null, false, raycast: true);
            hit.color = new Color(1f, 1f, 1f, 0f);
            Stretch(hit.rectTransform, P(1f, 2f), P(-1f, -2f));

            Image track = MakeImage("Track", hit.rectTransform, theme.barEmpty, true);
            Place(track.rectTransform, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, P(0f, 3f));
            RectTransform slide = MakeRect("SlideArea", hit.rectTransform);
            // Unity's slider makes the knob as high as this area; the sides keep the knob on the track.
            Place(slide, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f), P(0f, 0.5f), P(-8f, 10f));
            Image fill = MakeImage("Fill", track.rectTransform, theme.barFill, true);
            Stretch(fill.rectTransform, Vector2.zero, Vector2.zero);
            Image knob = MakeImage("Knob", slide, theme.sliderKnob.normal, false, raycast: true);
            knob.rectTransform.anchorMin = Vector2.zero;
            knob.rectTransform.anchorMax = new Vector2(0f, 1f);
            knob.rectTransform.sizeDelta = P(10f, 0f);

            UnityEngine.UI.Slider s = hit.gameObject.AddComponent<UnityEngine.UI.Slider>();
            s.fillRect = fill.rectTransform;
            s.handleRect = knob.rectTransform;
            s.direction = UnityEngine.UI.Slider.Direction.LeftToRight;
            SwapSprites(s, knob, theme.sliderKnob);
            s.wholeNumbers = true;
            s.minValue = 0f;
            s.maxValue = 10f;
            s.value = 8f;
            hit.gameObject.AddComponent<UiDragCapture>();
            return s;
        }

        /// <summary>The kit's 3-pixel bar: empty track, one or more fills on it, ticks across it.</summary>
        private static UiBar MakeBar(string name, Transform parent, Sprite[] fillSprites, int markers)
        {
            Image bg = MakeImage(name, parent, theme.barEmpty, true);
            FillBar(bg.rectTransform, fillSprites, markers, out RectTransform[] fills, out RectTransform[] marks);
            UiBar bar = bg.gameObject.AddComponent<UiBar>();
            bar.Configure(fills, marks, null);
            return bar;
        }

        /// <summary>Same bar with its text on a line above it (a 3-pixel bar has no room for text inside).</summary>
        private static UiBar MakeLabeledBar(string name, Transform parent, Sprite[] fillSprites)
        {
            RectTransform rt = MakeRect(name, parent);
            LayoutHeight(rt.gameObject, P(Mathf.Ceil(Line) + 5f));
            Text text = MakeText("Label", rt, "", Normal, theme.textMain, TextAnchor.UpperLeft);
            Place(text.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), Vector2.zero, P(0f, Line));
            text.OneLine(cut: false);
            Image bg = MakeImage("Track", rt, theme.barEmpty, true);
            Place(bg.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), P(0f, 1f), P(0f, 3f));
            FillBar(bg.rectTransform, fillSprites, 1, out RectTransform[] fills, out RectTransform[] marks);
            UiBar bar = rt.gameObject.AddComponent<UiBar>();
            bar.Configure(fills, marks, text);
            return bar;
        }

        private static void FillBar(RectTransform track, Sprite[] sprites, int markers, out RectTransform[] fills, out RectTransform[] marks)
        {
            fills = new RectTransform[sprites.Length];
            for (int i = 0; i < sprites.Length; i++)
            {
                Image f = MakeImage($"Fill_{i}", track, sprites[i], true);
                f.rectTransform.anchorMin = new Vector2(0f, 0f);
                f.rectTransform.anchorMax = new Vector2(i == 0 ? 0.5f : 0f, 1f);
                f.rectTransform.offsetMin = Vector2.zero;
                f.rectTransform.offsetMax = Vector2.zero;
                fills[i] = f.rectTransform;
            }
            marks = new RectTransform[markers];
            for (int i = 0; i < markers; i++)
            {
                Image m = MakeImage($"Marker_{i}", track, theme.barTick, false);
                m.rectTransform.anchorMin = new Vector2(0.4f, 0f);
                m.rectTransform.anchorMax = new Vector2(0.4f, 1f);
                m.rectTransform.sizeDelta = P(1f, 2f); // sticks out a pixel above and below
                m.rectTransform.anchoredPosition = Vector2.zero;
                m.gameObject.SetActive(false);
                marks[i] = m.rectTransform;
            }
        }

        // ------------------------------------------------------------------ Helpers

        /// <summary>Hover / pressed by swapping sprites. No keyboard selection, so a clicked button goes back to hover.</summary>
        private static void SwapSprites(UnityEngine.UI.Selectable s, Image target, UiStates look)
        {
            if (s == null) return;
            s.targetGraphic = target;
            s.transition = UnityEngine.UI.Selectable.Transition.SpriteSwap;
            s.spriteState = new UnityEngine.UI.SpriteState { highlightedSprite = look.hover, pressedSprite = look.pressed };
            s.navigation = new UnityEngine.UI.Navigation { mode = UnityEngine.UI.Navigation.Mode.None };
        }

        /// <summary>The kit has no switched-off art for these buttons: the dark pressed face reads as "not now".</summary>
        private static void LookPressedWhenOff(UnityEngine.UI.Selectable s, UiStates look)
        {
            UnityEngine.UI.SpriteState state = s.spriteState;
            state.disabledSprite = look.pressed;
            s.spriteState = state;
        }

        /// <summary>A button without hover / pressed art of its own (it gets a ring or a nudge instead).</summary>
        private static void PlainButton(Button b, Image target)
        {
            if (b == null) return;
            b.targetGraphic = target;
            b.transition = UnityEngine.UI.Selectable.Transition.None;
            b.navigation = new UnityEngine.UI.Navigation { mode = UnityEngine.UI.Navigation.Mode.None };
        }

        private static UiPressNudge AddNudge(GameObject go, UnityEngine.UI.Selectable source, RectTransform moved, bool whenOff = false)
        {
            UiPressNudge n = go.GetComponent<UiPressNudge>();
            if (n == null) n = go.AddComponent<UiPressNudge>();
            n.Configure(source, moved, U, whenOff);
            return n;
        }

        /// <summary>White ring child that shows while the mouse is over the object, <paramref name="outside"/> art pixels around it.</summary>
        private static UiHoverOutline AddHoverRing(GameObject go, float outside = 0f)
        {
            Image ring = EnsureImage(go.transform, "HoverRing", theme.outline, true, false);
            Stretch(ring.rectTransform, P(-outside, -outside), P(outside, outside));
            ring.transform.SetAsLastSibling();
            ring.gameObject.SetActive(false);
            UiHoverOutline h = go.GetComponent<UiHoverOutline>();
            if (h == null) h = go.AddComponent<UiHoverOutline>();
            h.Configure(ring.gameObject);
            return h;
        }

        /// <summary>Column along the right edge, <paramref name="width"/> art pixels wide.</summary>
        private static void DockRight(RectTransform rt, float width)
        {
            rt.anchorMin = new Vector2(1f, 0f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(1f, 0.5f);
            rt.offsetMin = P(-width, 0f);
            rt.offsetMax = Vector2.zero;
        }

        private static T SavePrefab<T>(GameObject go, string path) where T : Component
        {
            ApplyFont(go);
            GameObject saved = PrefabUtility.SaveAsPrefabAsset(go, path);
            Object.DestroyImmediate(go);
            return saved != null ? saved.GetComponent<T>() : AssetDatabase.LoadAssetAtPath<T>(path);
        }

        /// <summary>
        /// Texts that are in neither of the theme's fonts yet get the one for reading. The look (edge, outline) goes with the
        /// font, so a text in another font starts plain.
        /// </summary>
        private static void ApplyFont(GameObject root)
        {
            if (theme == null || theme.font == null) return;
            foreach (Text t in root.GetComponentsInChildren<Text>(true))
                if (t.font != theme.font && t.font != FontOf(Face.Text)) SetFont(t, Ink.Plain, Face.Text);
        }

        private static TMP_FontAsset FontOf(Face face) => face == Face.Text && theme.textFont != null ? theme.textFont : theme.font;

        private static void SetFont(Text t, Ink ink, Face face)
        {
            TMP_FontAsset font = FontOf(face);
            if (font != null && t.font != font) t.font = font;
            Material m = InkMaterial(ink, face);
            if (m != null && t.fontSharedMaterial != m) t.fontSharedMaterial = m;
        }

        private static Material InkMaterial(Ink ink, Face face)
        {
            TMP_FontAsset font = FontOf(face);
            Material plain = font != null ? font.material : null;
            bool thin = font != theme.font;
            Material m = ink == Ink.Edge ? (thin ? theme.textFontEdge : theme.fontEdge)
                : ink == Ink.Outline ? (thin ? theme.textFontOutline : theme.fontOutline)
                : ink == Ink.Contour ? (thin ? theme.textFontContour : theme.fontContour) : plain;
            return m != null ? m : plain;
        }

        private static RectTransform MakeRect(string name, Transform parent)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            RectTransform rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            return rt;
        }

        private static Image MakeImage(string name, Transform parent, Sprite sprite, bool sliced, bool raycast = false)
        {
            RectTransform rt = MakeRect(name, parent);
            Image img = rt.gameObject.AddComponent<Image>();
            Dress(img, sprite, sliced);
            img.raycastTarget = raycast;
            return img;
        }

        private static Image EnsureImage(Transform parent, string name, Sprite sprite, bool sliced, bool raycast)
        {
            Transform t = parent.Find(name);
            if (t == null) return MakeImage(name, parent, sprite, sliced, raycast);
            Image img = t.GetComponent<Image>();
            Dress(img, sprite, sliced);
            img.raycastTarget = raycast;
            return img;
        }

        /// <summary>
        /// Sprite, drawing mode and the theme's Pixels Per Unit Multiplier. The multiplier only matters for sliced and tiled
        /// images (how big their borders are drawn); it is set on all of them so they show the same number.
        /// </summary>
        private static void Dress(Image img, Sprite sprite, bool sliced)
        {
            img.sprite = sprite;
            img.type = sliced ? Image.Type.Sliced : Image.Type.Simple;
            img.pixelsPerUnitMultiplier = theme.pixelsPerUnitMultiplier;
            img.color = Color.white;
        }

        private static Text MakeText(string name, Transform parent, string content, float size, Color color, TextAnchor align, Ink ink = Ink.Plain, Face face = Face.Text)
        {
            Text t = UiBuilder.CreateText(name, parent, content, 12f, color, align);
            Style(t, size, color, align, ink, face: face);
            return t;
        }

        /// <summary><paramref name="size"/> is Normal or Big; <paramref name="zoom"/> is for texts in the strip's world, which is drawn bigger.</summary>
        private static void Style(Text t, float size, Color color, TextAnchor align, Ink ink = Ink.Plain, float zoom = 1f, Face face = Face.Text)
        {
            if (t == null) return;
            SetFont(t, ink, face);
            t.color = color;
            t.fontStyle = FontStyles.Normal;
            t.alignment = UiText.Align(align);
            PixelText pixels = t.GetComponent<PixelText>();
            if (pixels == null) pixels = t.gameObject.AddComponent<PixelText>();
            pixels.Configure(size, U, zoom);
            EditorUtility.SetDirty(t);
        }

        /// <summary><paramref name="kit"/> off: a piece of the strip's own world, which has its own pixel size.</summary>
        private static void SetSprite(Transform t, Sprite sprite, bool sliced, bool kit = true)
        {
            if (t == null || sprite == null || !t.TryGetComponent(out Image img)) return;
            float multiplier = img.pixelsPerUnitMultiplier;
            Dress(img, sprite, sliced);
            if (!kit) img.pixelsPerUnitMultiplier = multiplier;
        }

        private static void SetColor(SerializedObject so, string field, Color c)
        {
            SerializedProperty p = so.FindProperty(field);
            if (p != null) p.colorValue = c;
        }

        private static void LayoutHeight(GameObject go, float h)
        {
            UnityEngine.UI.LayoutElement le = go.GetComponent<UnityEngine.UI.LayoutElement>();
            if (le == null) le = go.AddComponent<UnityEngine.UI.LayoutElement>();
            le.minHeight = h;
            le.preferredHeight = h;
            le.flexibleHeight = 0f; // layout groups report flexible 1 otherwise and steal the list's space
        }

        private static void Place(RectTransform rt, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
        }

        private static void Center(RectTransform rt, Vector2 size)
        {
            Vector2 middle = new Vector2(0.5f, 0.5f);
            Place(rt, middle, middle, middle, Vector2.zero, size);
        }

        private static void Stretch(RectTransform rt, Vector2 offsetMin, Vector2 offsetMax)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = offsetMin;
            rt.offsetMax = offsetMax;
        }
    }
}
