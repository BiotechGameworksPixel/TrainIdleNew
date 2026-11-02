using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace TrainIdle.EditorTools
{
    /// <summary>
    /// Generates crisp, low-resolution pixel-art placeholder PNGs under Assets/_Project/Art/
    /// so every UI panel, button, mini-map, parallax layer, city building, locomotive, and wagon
    /// uses real Sprite assets in the Scene and Prefabs.
    /// Existing PNGs are NEVER overwritten unless explicitly requested via menu, so replacing any
    /// PNG on disk with your own pixel art is completely safe.
    /// </summary>
    public static class PlaceholderPixelArtGenerator
    {
        public const string TrainsDir = "Assets/_Project/Art/Sprites/Trains";
        public const string WorldDir = "Assets/_Project/Art/Sprites/World";
        public const string ItemsDir = "Assets/_Project/Art/Sprites/Items";
        public const string UiDir = "Assets/_Project/Art/UI";

        public const string LocoRedTankPath = TrainsDir + "/Spr_Loco_RedTankEngine.png";
        public const string LocoEndurancePath = TrainsDir + "/Spr_Loco_EnduranceSwitcher.png";
        public const string WagonCoachPath = TrainsDir + "/Spr_Wagon_PassengerCoach.png";
        public const string WagonParlorPath = TrainsDir + "/Spr_Wagon_LuxuryParlor.png";
        public const string WagonBoxcarPath = TrainsDir + "/Spr_Wagon_TimberBoxcar.png";
        public const string SteamPuffPath = TrainsDir + "/Spr_Fx_SteamPuff.png";

        public const string StationDepotPath = WorldDir + "/Spr_Station_Depot.png";
        public const string BgMountainPath = WorldDir + "/Spr_Bg_Mountain.png";
        public const string BgCloudPath = WorldDir + "/Spr_Bg_Cloud.png";
        public const string BgPineTreePath = WorldDir + "/Spr_Bg_PineTree.png";
        public const string BgGrassPath = WorldDir + "/Spr_Bg_GrassStrip.png";
        public const string BgRailTiePath = WorldDir + "/Spr_Bg_RailTie.png";
        public const string BgSteelRailPath = WorldDir + "/Spr_Bg_SteelRail.png";
        public const string WorldGroundSalvagePath = WorldDir + "/Spr_World_GroundSalvage.png";

        public const string ResGeneralCratesPath = ItemsDir + "/Spr_Res_GeneralCrates.png";
        public const string ResResinLumberPath = ItemsDir + "/Spr_Res_ResinLumber.png";
        public const string ResScrapSteelPath = ItemsDir + "/Spr_Res_ScrapSteel.png";
        public const string ResBrassGearsPath = ItemsDir + "/Spr_Res_BrassGears.png";

        public const string UiPanel9SlicePath = UiDir + "/Spr_UI_Panel9Slice.png";
        public const string UiCard9SlicePath = UiDir + "/Spr_UI_Card9Slice.png";
        public const string UiButton9SlicePath = UiDir + "/Spr_UI_Button9Slice.png";
        public const string UiDeviceFrame9SlicePath = UiDir + "/Spr_UI_DeviceFrame9Slice.png";
        public const string UiWhitePixelPath = UiDir + "/Spr_UI_WhitePixel.png";
        public const string MapPineValleyBgPath = UiDir + "/Spr_Map_PineValleyBg.png";
        public const string MapStationPinPath = UiDir + "/Spr_Map_StationPin.png";
        public const string MapTrainMarkerPath = UiDir + "/Spr_Map_TrainMarker.png";

        public struct SpriteBundle
        {
            public Sprite LocoRedTank;
            public Sprite LocoEndurance;
            public Sprite WagonCoach;
            public Sprite WagonParlor;
            public Sprite WagonBoxcar;
            public Sprite SteamPuff;

            public Sprite StationDepot;
            public Sprite BgMountain;
            public Sprite BgCloud;
            public Sprite BgPineTree;
            public Sprite BgGrass;
            public Sprite BgRailTie;
            public Sprite BgSteelRail;
            public Sprite WorldGroundSalvage;

            public Sprite ResGeneralCrates;
            public Sprite ResResinLumber;
            public Sprite ResScrapSteel;
            public Sprite ResBrassGears;

            public Sprite UiPanel9Slice;
            public Sprite UiCard9Slice;
            public Sprite UiButton9Slice;
            public Sprite UiDeviceFrame9Slice;
            public Sprite UiWhitePixel;
            public Sprite MapPineValleyBg;
            public Sprite MapStationPin;
            public Sprite MapTrainMarker;
        }

        [MenuItem("TrainIdle/Art & Prefabs/Generate Missing Placeholder Pixel Art", priority = 40)]
        public static void GenerateMissingMenu() => EnsureAllSprites(overwriteExisting: false);

        [MenuItem("TrainIdle/Art & Prefabs/Force Reset Placeholder Pixel Art PNGs", priority = 41)]
        public static void ForceResetMenu()
        {
            if (!EditorUtility.DisplayDialog("Reset Placeholder Pixel Art?",
                "Overwrite placeholder PNGs in Assets/_Project/Art/ with default generated pixel art?",
                "Overwrite", "Cancel"))
                return;
            EnsureAllSprites(overwriteExisting: true);
        }

        public static SpriteBundle EnsureAllSprites(bool overwriteExisting = false)
        {
            Directory.CreateDirectory(TrainsDir);
            Directory.CreateDirectory(WorldDir);
            Directory.CreateDirectory(ItemsDir);
            Directory.CreateDirectory(UiDir);

            // Trains & Wagons
            WritePngIfNeeded(LocoRedTankPath, overwriteExisting, () => DrawLocomotive(
                new Color32(196, 48, 40, 255), new Color32(158, 36, 30, 255), new Color32(226, 74, 54, 255)));
            WritePngIfNeeded(LocoEndurancePath, overwriteExisting, () => DrawLocomotive(
                new Color32(46, 134, 130, 255), new Color32(34, 102, 100, 255), new Color32(84, 182, 168, 255)));

            WritePngIfNeeded(WagonCoachPath, overwriteExisting, () => DrawWagon(
                new Color32(72, 114, 152, 255), new Color32(142, 150, 164, 255), hasWindows: true, goldTrim: false));
            WritePngIfNeeded(WagonParlorPath, overwriteExisting, () => DrawWagon(
                new Color32(124, 54, 84, 255), new Color32(204, 170, 82, 255), hasWindows: true, goldTrim: true));
            WritePngIfNeeded(WagonBoxcarPath, overwriteExisting, () => DrawWagon(
                new Color32(138, 88, 52, 255), new Color32(94, 62, 38, 255), hasWindows: false, goldTrim: false));
            WritePngIfNeeded(SteamPuffPath, overwriteExisting, DrawSteamPuff);

            // World & Parallax
            WritePngIfNeeded(StationDepotPath, overwriteExisting, DrawStationDepot);
            WritePngIfNeeded(BgMountainPath, overwriteExisting, DrawMountain);
            WritePngIfNeeded(BgCloudPath, overwriteExisting, DrawCloud);
            WritePngIfNeeded(BgPineTreePath, overwriteExisting, DrawPineTree);
            WritePngIfNeeded(BgGrassPath, overwriteExisting, DrawGrassTile);
            WritePngIfNeeded(BgRailTiePath, overwriteExisting, () => DrawSolidBevel(8, 4, new Color32(98, 66, 42, 255), new Color32(68, 44, 28, 255)));
            WritePngIfNeeded(BgSteelRailPath, overwriteExisting, DrawSteelRail);
            WritePngIfNeeded(WorldGroundSalvagePath, overwriteExisting, DrawGroundSalvageBundle);

            // Resources & Cargo Icons
            WritePngIfNeeded(ResGeneralCratesPath, overwriteExisting, DrawCrateIcon);
            WritePngIfNeeded(ResResinLumberPath, overwriteExisting, DrawLumberIcon);
            WritePngIfNeeded(ResScrapSteelPath, overwriteExisting, DrawScrapSteelIcon);
            WritePngIfNeeded(ResBrassGearsPath, overwriteExisting, DrawBrassGearIcon);

            // UI 9-Slice & Map
            WritePngIfNeeded(UiPanel9SlicePath, overwriteExisting, () => DrawNineSliceBox(16, 16,
                new Color32(28, 33, 42, 255), new Color32(236, 240, 248, 255), new Color32(150, 158, 174, 255)));
            WritePngIfNeeded(UiCard9SlicePath, overwriteExisting, () => DrawNineSliceBox(16, 16,
                new Color32(34, 40, 50, 255), new Color32(232, 236, 244, 255), new Color32(168, 176, 190, 255)));
            WritePngIfNeeded(UiButton9SlicePath, overwriteExisting, () => DrawNineSliceButton(16, 16));
            WritePngIfNeeded(UiDeviceFrame9SlicePath, overwriteExisting, () => DrawDeviceFrame(24, 24));
            WritePngIfNeeded(UiWhitePixelPath, overwriteExisting, () => DrawSolid(8, 8, new Color32(255, 255, 255, 255)));
            WritePngIfNeeded(MapPineValleyBgPath, overwriteExisting, DrawPineValleyMapBg);
            WritePngIfNeeded(MapStationPinPath, overwriteExisting, DrawMapStationPin);
            WritePngIfNeeded(MapTrainMarkerPath, overwriteExisting, DrawMapTrainMarker);

            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            return new SpriteBundle
            {
                LocoRedTank = PixelArtSpritePostprocessor.ImportAndLoadSprite(LocoRedTankPath),
                LocoEndurance = PixelArtSpritePostprocessor.ImportAndLoadSprite(LocoEndurancePath),
                WagonCoach = PixelArtSpritePostprocessor.ImportAndLoadSprite(WagonCoachPath),
                WagonParlor = PixelArtSpritePostprocessor.ImportAndLoadSprite(WagonParlorPath),
                WagonBoxcar = PixelArtSpritePostprocessor.ImportAndLoadSprite(WagonBoxcarPath),
                SteamPuff = PixelArtSpritePostprocessor.ImportAndLoadSprite(SteamPuffPath),

                StationDepot = PixelArtSpritePostprocessor.ImportAndLoadSprite(StationDepotPath),
                BgMountain = PixelArtSpritePostprocessor.ImportAndLoadSprite(BgMountainPath),
                BgCloud = PixelArtSpritePostprocessor.ImportAndLoadSprite(BgCloudPath),
                BgPineTree = PixelArtSpritePostprocessor.ImportAndLoadSprite(BgPineTreePath),
                BgGrass = PixelArtSpritePostprocessor.ImportAndLoadSprite(BgGrassPath),
                BgRailTie = PixelArtSpritePostprocessor.ImportAndLoadSprite(BgRailTiePath),
                BgSteelRail = PixelArtSpritePostprocessor.ImportAndLoadSprite(BgSteelRailPath),
                WorldGroundSalvage = PixelArtSpritePostprocessor.ImportAndLoadSprite(WorldGroundSalvagePath),

                ResGeneralCrates = PixelArtSpritePostprocessor.ImportAndLoadSprite(ResGeneralCratesPath),
                ResResinLumber = PixelArtSpritePostprocessor.ImportAndLoadSprite(ResResinLumberPath),
                ResScrapSteel = PixelArtSpritePostprocessor.ImportAndLoadSprite(ResScrapSteelPath),
                ResBrassGears = PixelArtSpritePostprocessor.ImportAndLoadSprite(ResBrassGearsPath),

                UiPanel9Slice = PixelArtSpritePostprocessor.ImportAndLoadSprite(UiPanel9SlicePath, new Vector4(4, 4, 4, 4)),
                UiCard9Slice = PixelArtSpritePostprocessor.ImportAndLoadSprite(UiCard9SlicePath, new Vector4(3, 3, 3, 3)),
                UiButton9Slice = PixelArtSpritePostprocessor.ImportAndLoadSprite(UiButton9SlicePath, new Vector4(3, 3, 3, 3)),
                UiDeviceFrame9Slice = PixelArtSpritePostprocessor.ImportAndLoadSprite(UiDeviceFrame9SlicePath, new Vector4(6, 6, 6, 6)),
                UiWhitePixel = PixelArtSpritePostprocessor.ImportAndLoadSprite(UiWhitePixelPath),
                MapPineValleyBg = PixelArtSpritePostprocessor.ImportAndLoadSprite(MapPineValleyBgPath),
                MapStationPin = PixelArtSpritePostprocessor.ImportAndLoadSprite(MapStationPinPath),
                MapTrainMarker = PixelArtSpritePostprocessor.ImportAndLoadSprite(MapTrainMarkerPath)
            };
        }

        private static void WritePngIfNeeded(string assetPath, bool overwrite, Func<Texture2D> buildTex)
        {
            if (!overwrite && File.Exists(assetPath)) return;
            Texture2D tex = buildTex();
            byte[] png = tex.EncodeToPNG();
            UnityEngine.Object.DestroyImmediate(tex);
            File.WriteAllBytes(assetPath, png);
        }

        private static Texture2D NewTex(int w, int h)
        {
            Texture2D t = new Texture2D(w, h, TextureFormat.RGBA32, mipChain: false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };
            Color32 clear = new Color32(0, 0, 0, 0);
            Color32[] pixels = new Color32[w * h];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = clear;
            t.SetPixels32(pixels);
            return t;
        }

        private static void FillRect(Texture2D t, int x, int y, int w, int h, Color32 c)
        {
            int xMax = Mathf.Min(t.width, x + w);
            int yMax = Mathf.Min(t.height, y + h);
            int xMin = Mathf.Max(0, x);
            int yMin = Mathf.Max(0, y);
            for (int py = yMin; py < yMax; py++)
                for (int px = xMin; px < xMax; px++)
                    t.SetPixel(px, py, c);
        }

        private static void FillCircle(Texture2D t, int cx, int cy, int r, Color32 c)
        {
            int r2 = r * r;
            for (int dy = -r; dy <= r; dy++)
            {
                for (int dx = -r; dx <= r; dx++)
                {
                    if (dx * dx + dy * dy <= r2)
                    {
                        int px = cx + dx;
                        int py = cy + dy;
                        if (px >= 0 && px < t.width && py >= 0 && py < t.height)
                            t.SetPixel(px, py, c);
                    }
                }
            }
        }

        private static Texture2D DrawLocomotive(Color32 mainBody, Color32 boilerBody, Color32 cowcatcher)
        {
            // 66x38 pixel-art steam engine facing right
            Texture2D t = NewTex(66, 38);
            Color32 dark = new Color32(46, 50, 58, 255);
            Color32 outline = new Color32(24, 26, 32, 255);
            Color32 glass = new Color32(188, 228, 248, 255);
            Color32 brass = new Color32(236, 198, 92, 255);
            Color32 wheel = new Color32(138, 40, 36, 255);
            Color32 rim = new Color32(72, 76, 86, 255);

            // Chassis
            FillRect(t, 2, 5, 58, 6, dark);
            FillRect(t, 2, 5, 58, 1, outline);

            // Cab
            FillRect(t, 3, 11, 23, 22, mainBody);
            FillRect(t, 3, 11, 1, 22, outline);
            FillRect(t, 25, 11, 1, 22, outline);
            FillRect(t, 1, 33, 27, 4, dark);
            FillRect(t, 8, 19, 12, 9, glass);
            FillRect(t, 8, 27, 12, 1, outline);

            // Boiler & brass bands
            FillRect(t, 26, 11, 31, 16, boilerBody);
            FillRect(t, 26, 26, 31, 1, mainBody);
            FillRect(t, 35, 11, 2, 16, brass);
            FillRect(t, 45, 11, 2, 16, brass);
            FillRect(t, 56, 13, 2, 12, dark);
            FillRect(t, 58, 18, 3, 5, brass); // Headlamp

            // Smokestack & steam dome
            FillRect(t, 37, 27, 6, 4, mainBody);
            FillRect(t, 47, 27, 7, 9, dark);
            FillRect(t, 46, 35, 9, 2, dark);

            // Cowcatcher
            for (int row = 0; row < 8; row++)
                FillRect(t, 58, 5 + row, 7 - (row * 5 / 8), 1, cowcatcher);

            // 4 Wheels + connecting rod
            for (int w = 0; w < 4; w++)
            {
                int wx = 11 + w * 13;
                FillCircle(t, wx, 5, 5, rim);
                FillCircle(t, wx, 5, 3, wheel);
                t.SetPixel(wx, 5, brass);
            }
            FillRect(t, 10, 4, 41, 2, new Color32(198, 204, 214, 255));

            t.Apply();
            return t;
        }

        private static Texture2D DrawWagon(Color32 body, Color32 roof, bool hasWindows, bool goldTrim)
        {
            // 60x32 pixel-art railway car
            Texture2D t = NewTex(60, 32);
            Color32 dark = new Color32(44, 48, 56, 255);
            Color32 outline = new Color32(26, 28, 34, 255);
            Color32 glass = new Color32(196, 232, 248, 255);
            Color32 trim = goldTrim ? new Color32(236, 198, 92, 255) : new Color32(196, 204, 214, 255);

            // Couplers left & right + underframe
            FillRect(t, 0, 6, 60, 3, dark);
            FillRect(t, 2, 7, 56, 4, dark);

            // Main car body
            FillRect(t, 2, 9, 56, 18, body);
            FillRect(t, 2, 9, 56, 1, outline);
            FillRect(t, 2, 9, 1, 18, outline);
            FillRect(t, 57, 9, 1, 18, outline);
            if (goldTrim)
                FillRect(t, 3, 12, 54, 1, trim);

            // Roof
            FillRect(t, 1, 27, 58, 4, roof);
            FillRect(t, 4, 31, 52, 1, roof);

            if (hasWindows)
            {
                for (int w = 0; w < 4; w++)
                {
                    int wx = 7 + w * 12;
                    FillRect(t, wx - 1, 15, 9, 9, outline);
                    FillRect(t, wx, 16, 7, 7, glass);
                    if (goldTrim) FillRect(t, wx, 22, 7, 1, trim);
                }
            }
            else
            {
                // Sliding cargo door & timber planks
                Color32 door = new Color32((byte)(body.r * 3 / 4), (byte)(body.g * 3 / 4), (byte)(body.b * 3 / 4), 255);
                FillRect(t, 20, 10, 20, 16, outline);
                FillRect(t, 21, 11, 18, 14, door);
                FillRect(t, 9, 10, 1, 16, door);
                FillRect(t, 50, 10, 1, 16, door);
                FillRect(t, 35, 16, 2, 3, trim);
            }

            // Bogie wheels
            int[] wheelXs = { 10, 18, 42, 50 };
            for (int i = 0; i < wheelXs.Length; i++)
            {
                FillCircle(t, wheelXs[i], 4, 4, dark);
                FillCircle(t, wheelXs[i], 4, 2, new Color32(110, 116, 128, 255));
            }

            t.Apply();
            return t;
        }

        private static Texture2D DrawSteamPuff()
        {
            Texture2D t = NewTex(16, 16);
            Color32 soft = new Color32(236, 240, 246, 210);
            Color32 bright = new Color32(255, 255, 255, 255);
            FillCircle(t, 8, 8, 6, soft);
            FillCircle(t, 6, 9, 4, bright);
            FillCircle(t, 10, 7, 4, soft);
            t.Apply();
            return t;
        }

        private static Texture2D DrawStationDepot()
        {
            // 124x56 pixel-art timber depot with curved green roof matching the mockup
            Texture2D t = NewTex(124, 56);
            Color32 wall = new Color32(104, 78, 64, 255);
            Color32 pillar = new Color32(138, 134, 144, 255);
            Color32 roofDark = new Color32(46, 132, 74, 255);
            Color32 roofMid = new Color32(62, 164, 94, 255);
            Color32 roofLight = new Color32(84, 192, 114, 255);
            Color32 door = new Color32(118, 72, 38, 255);
            Color32 window = new Color32(244, 212, 116, 235);
            Color32 outline = new Color32(30, 32, 38, 255);

            // Stone foundation + timber walls
            FillRect(t, 4, 0, 116, 3, pillar);
            FillRect(t, 6, 3, 112, 31, wall);
            FillRect(t, 6, 33, 112, 1, outline);

            // Stone columns
            int[] cols = { 8, 38, 82, 112 };
            for (int i = 0; i < cols.Length; i++)
                FillRect(t, cols[i], 3, 4, 30, pillar);

            // Warm lit windows + double wooden doors
            FillRect(t, 16, 10, 18, 14, outline);
            FillRect(t, 17, 11, 16, 12, window);
            FillRect(t, 90, 10, 18, 14, outline);
            FillRect(t, 91, 11, 16, 12, window);

            FillRect(t, 52, 3, 20, 22, outline);
            FillRect(t, 53, 3, 8, 21, door);
            FillRect(t, 63, 3, 8, 21, door);

            // Curved mansard green roof
            FillRect(t, 1, 34, 122, 12, roofDark);
            FillRect(t, 3, 36, 118, 10, roofMid);
            FillRect(t, 24, 46, 76, 8, roofMid);
            FillRect(t, 32, 48, 60, 6, roofLight);
            for (int x = 6; x < 118; x += 8)
                FillRect(t, x, 35, 1, 11, roofDark);

            t.Apply();
            return t;
        }

        private static Texture2D DrawMountain()
        {
            Texture2D t = NewTex(76, 52);
            Color32 leftSlope = new Color32(154, 104, 68, 255);
            Color32 rightSlope = new Color32(114, 76, 52, 255);
            Color32 snow = new Color32(236, 244, 252, 255);
            Color32 snowShade = new Color32(196, 212, 232, 255);

            int peakX = 38;
            int peakY = 49;
            for (int y = 0; y <= peakY; y++)
            {
                int half = ((peakY - y) * 37) / peakY;
                for (int x = peakX - half; x <= peakX + half; x++)
                {
                    if (x < 0 || x >= t.width) continue;
                    bool isSnow = y > 35 - ((Mathf.Abs(x - peakX) * 3) % 5);
                    Color32 c = x <= peakX
                        ? (isSnow ? snow : leftSlope)
                        : (isSnow ? snowShade : rightSlope);
                    t.SetPixel(x, y, c);
                }
            }
            t.Apply();
            return t;
        }

        private static Texture2D DrawCloud()
        {
            Texture2D t = NewTex(64, 20);
            Color32 baseCol = new Color32(238, 230, 222, 240);
            Color32 topCol = new Color32(252, 248, 244, 250);
            FillRect(t, 8, 2, 48, 7, baseCol);
            FillCircle(t, 16, 8, 6, topCol);
            FillCircle(t, 28, 11, 8, topCol);
            FillCircle(t, 42, 9, 7, topCol);
            FillCircle(t, 51, 6, 4, baseCol);
            t.Apply();
            return t;
        }

        private static Texture2D DrawPineTree()
        {
            Texture2D t = NewTex(22, 38);
            Color32 trunk = new Color32(82, 54, 36, 255);
            Color32 darkLeaf = new Color32(44, 88, 40, 255);
            Color32 lightLeaf = new Color32(64, 118, 48, 255);

            FillRect(t, 9, 0, 4, 8, trunk);
            DrawTriangleTier(t, 11, 7, 10, 13, darkLeaf, lightLeaf);
            DrawTriangleTier(t, 11, 16, 8, 12, darkLeaf, lightLeaf);
            DrawTriangleTier(t, 11, 25, 6, 11, darkLeaf, lightLeaf);
            t.Apply();
            return t;
        }

        private static void DrawTriangleTier(Texture2D t, int cx, int yBase, int halfW, int height, Color32 shade, Color32 lit)
        {
            for (int dy = 0; dy < height; dy++)
            {
                int hw = Mathf.Max(1, halfW - (dy * halfW) / height);
                for (int x = cx - hw; x <= cx + hw; x++)
                {
                    if (x >= 0 && x < t.width && yBase + dy < t.height)
                        t.SetPixel(x, yBase + dy, x <= cx ? lit : shade);
                }
            }
        }

        private static Texture2D DrawGrassTile()
        {
            Texture2D t = NewTex(64, 18);
            Color32 soil = new Color32(94, 128, 56, 255);
            Color32 mid = new Color32(108, 146, 64, 255);
            Color32 top = new Color32(126, 166, 76, 255);
            FillRect(t, 0, 0, 64, 18, mid);
            FillRect(t, 0, 0, 64, 4, soil);
            FillRect(t, 0, 15, 64, 3, top);

            // Subtle pixel wildflowers & blades
            Color32 yellow = new Color32(240, 212, 92, 255);
            Color32 red = new Color32(220, 96, 84, 255);
            t.SetPixel(9, 8, yellow);
            t.SetPixel(27, 11, red);
            t.SetPixel(44, 7, yellow);
            t.SetPixel(57, 12, top);
            t.Apply();
            return t;
        }

        private static Texture2D DrawSteelRail()
        {
            Texture2D t = NewTex(32, 3);
            FillRect(t, 0, 0, 32, 1, new Color32(112, 118, 128, 255));
            FillRect(t, 0, 1, 32, 1, new Color32(182, 190, 204, 255));
            FillRect(t, 0, 2, 32, 1, new Color32(224, 232, 242, 255));
            t.Apply();
            return t;
        }

        private static Texture2D DrawSolid(int w, int h, Color32 c)
        {
            Texture2D t = NewTex(w, h);
            FillRect(t, 0, 0, w, h, c);
            t.Apply();
            return t;
        }

        private static Texture2D DrawSolidBevel(int w, int h, Color32 fill, Color32 edge)
        {
            Texture2D t = NewTex(w, h);
            FillRect(t, 0, 0, w, h, edge);
            FillRect(t, 1, 1, w - 2, h - 2, fill);
            t.Apply();
            return t;
        }

        private static Texture2D DrawNineSliceBox(int w, int h, Color32 outerOutline, Color32 fillWhiteBase, Color32 innerBevel)
        {
            // White/greyscale interior so UnityEngine.UI.Image.color tints panels cleanly while keeping crisp 1px pixel borders!
            Texture2D t = NewTex(w, h);
            FillRect(t, 0, 0, w, h, outerOutline);
            FillRect(t, 1, 1, w - 2, h - 2, innerBevel);
            FillRect(t, 2, 2, w - 4, h - 4, fillWhiteBase);
            // Cut 1px corners for authentic pixel-art rounded corner look
            Color32 clear = new Color32(0, 0, 0, 0);
            t.SetPixel(0, 0, clear);
            t.SetPixel(w - 1, 0, clear);
            t.SetPixel(0, h - 1, clear);
            t.SetPixel(w - 1, h - 1, clear);
            t.Apply();
            return t;
        }

        private static Texture2D DrawNineSliceButton(int w, int h)
        {
            Texture2D t = NewTex(w, h);
            Color32 outline = new Color32(24, 28, 34, 255);
            Color32 topHighlight = new Color32(255, 255, 255, 255);
            Color32 body = new Color32(230, 234, 240, 255);
            Color32 bottomShade = new Color32(170, 176, 188, 255);

            FillRect(t, 0, 0, w, h, outline);
            FillRect(t, 1, 1, w - 2, h - 2, body);
            FillRect(t, 1, h - 2, w - 2, 1, topHighlight);
            FillRect(t, 1, 1, w - 2, 1, bottomShade);

            Color32 clear = new Color32(0, 0, 0, 0);
            t.SetPixel(0, 0, clear);
            t.SetPixel(w - 1, 0, clear);
            t.SetPixel(0, h - 1, clear);
            t.SetPixel(w - 1, h - 1, clear);
            t.Apply();
            return t;
        }

        private static Texture2D DrawDeviceFrame(int w, int h)
        {
            Texture2D t = NewTex(w, h);
            Color32 outer = new Color32(36, 34, 42, 255);
            Color32 metal = new Color32(224, 220, 232, 255);
            Color32 highlight = new Color32(252, 250, 255, 255);
            Color32 innerShadow = new Color32(150, 146, 160, 255);

            FillRect(t, 0, 0, w, h, outer);
            FillRect(t, 1, 1, w - 2, h - 2, metal);
            FillRect(t, 1, h - 2, w - 2, 1, highlight);
            FillRect(t, 4, 4, w - 8, h - 8, innerShadow);
            FillRect(t, 5, 5, w - 10, h - 10, metal);

            Color32 clear = new Color32(0, 0, 0, 0);
            t.SetPixel(0, 0, clear);
            t.SetPixel(w - 1, 0, clear);
            t.SetPixel(0, h - 1, clear);
            t.SetPixel(w - 1, h - 1, clear);
            t.Apply();
            return t;
        }

        private static Texture2D DrawPineValleyMapBg()
        {
            // 176x112 pixel-art Pine Valley map terrain with Pine Lake in the center
            Texture2D t = NewTex(176, 112);
            Color32 meadow = new Color32(142, 170, 92, 255);
            Color32 forest = new Color32(114, 144, 72, 255);
            Color32 hill = new Color32(148, 120, 86, 255);
            Color32 lakeShore = new Color32(178, 192, 126, 255);
            Color32 lakeWater = new Color32(104, 168, 206, 255);

            FillRect(t, 0, 0, 176, 112, meadow);
            FillRect(t, 12, 74, 152, 28, forest);
            FillRect(t, 18, 86, 36, 18, hill);
            FillRect(t, 110, 84, 44, 20, hill);

            // Central Pine Lake
            FillCircle(t, 76, 48, 22, lakeShore);
            FillCircle(t, 92, 44, 16, lakeShore);
            FillCircle(t, 76, 48, 19, lakeWater);
            FillCircle(t, 92, 44, 13, lakeWater);
            t.Apply();
            return t;
        }

        private static Texture2D DrawMapStationPin()
        {
            Texture2D t = NewTex(12, 12);
            FillRect(t, 1, 1, 10, 10, new Color32(28, 34, 24, 255));
            FillRect(t, 2, 2, 8, 8, new Color32(248, 248, 252, 255));
            FillRect(t, 4, 4, 4, 4, new Color32(224, 186, 76, 255));
            t.Apply();
            return t;
        }

        private static Texture2D DrawMapTrainMarker()
        {
            Texture2D t = NewTex(16, 11);
            Color32 dark = new Color32(26, 28, 34, 255);
            Color32 red = new Color32(218, 52, 42, 255);
            Color32 cab = new Color32(250, 234, 184, 255);
            FillRect(t, 1, 1, 14, 7, dark);
            FillRect(t, 2, 2, 12, 5, red);
            FillRect(t, 2, 5, 5, 4, cab);
            FillRect(t, 11, 7, 2, 3, dark);
            t.Apply();
            return t;
        }

        private static Texture2D DrawCrateIcon()
        {
            Texture2D t = NewTex(16, 16);
            Color32 outline = new Color32(34, 24, 16, 255);
            Color32 wood = new Color32(182, 128, 72, 255);
            Color32 plank = new Color32(154, 102, 54, 255);
            Color32 highlight = new Color32(214, 162, 98, 255);

            FillRect(t, 2, 2, 12, 12, outline);
            FillRect(t, 3, 3, 10, 10, wood);
            FillRect(t, 3, 7, 10, 2, plank);
            FillRect(t, 3, 11, 10, 2, highlight);
            for (int d = 0; d < 8; d++)
                t.SetPixel(4 + d, 4 + d, plank);
            t.Apply();
            return t;
        }

        private static Texture2D DrawLumberIcon()
        {
            Texture2D t = NewTex(16, 16);
            Color32 bark = new Color32(96, 62, 36, 255);
            Color32 pine = new Color32(168, 116, 64, 255);
            Color32 cut = new Color32(232, 192, 124, 255);
            Color32 strap = new Color32(78, 86, 98, 255);

            // 3 stacked pine logs
            FillRect(t, 2, 3, 12, 4, bark);
            FillRect(t, 3, 4, 9, 2, pine);
            FillRect(t, 12, 4, 2, 2, cut);

            FillRect(t, 2, 7, 12, 4, bark);
            FillRect(t, 3, 8, 9, 2, pine);
            FillRect(t, 12, 8, 2, 2, cut);

            FillRect(t, 4, 11, 10, 3, bark);
            FillRect(t, 5, 11, 7, 2, pine);
            FillRect(t, 12, 11, 2, 2, cut);

            FillRect(t, 6, 3, 2, 11, strap);
            t.Apply();
            return t;
        }

        private static Texture2D DrawScrapSteelIcon()
        {
            Texture2D t = NewTex(16, 16);
            Color32 dark = new Color32(42, 48, 58, 255);
            Color32 steel = new Color32(138, 152, 172, 255);
            Color32 shine = new Color32(206, 218, 232, 255);
            Color32 rust = new Color32(164, 88, 52, 255);

            // Crossed riveted steel I-beam / girder plates
            FillRect(t, 2, 3, 12, 4, dark);
            FillRect(t, 3, 4, 10, 2, steel);
            FillRect(t, 3, 5, 10, 1, shine);

            FillRect(t, 3, 8, 11, 5, dark);
            FillRect(t, 4, 9, 9, 3, steel);
            FillRect(t, 4, 11, 9, 1, shine);
            t.SetPixel(5, 10, rust);
            t.SetPixel(8, 10, dark);
            t.SetPixel(11, 10, rust);
            t.Apply();
            return t;
        }

        private static Texture2D DrawBrassGearIcon()
        {
            Texture2D t = NewTex(16, 16);
            Color32 outline = new Color32(64, 46, 18, 255);
            Color32 brass = new Color32(226, 182, 68, 255);
            Color32 bright = new Color32(252, 224, 122, 255);
            Color32 clear = new Color32(0, 0, 0, 0);

            // Cog teeth
            FillRect(t, 7, 1, 2, 14, outline);
            FillRect(t, 1, 7, 14, 2, outline);
            FillRect(t, 3, 3, 10, 10, outline);
            FillCircle(t, 8, 8, 5, brass);
            FillCircle(t, 7, 9, 3, bright);
            FillCircle(t, 8, 8, 2, outline);
            t.SetPixel(8, 8, clear);
            t.SetPixel(7, 8, clear);
            t.SetPixel(8, 7, clear);
            t.SetPixel(7, 7, clear);
            t.Apply();
            return t;
        }

        private static Texture2D DrawGroundSalvageBundle()
        {
            // 28x20 trackside crate + steel beam with warm golden glint outline so it stands out on the rails
            Texture2D t = NewTex(28, 20);
            Color32 glint = new Color32(250, 214, 96, 235);
            Color32 outline = new Color32(28, 24, 20, 255);
            Color32 wood = new Color32(178, 122, 66, 255);
            Color32 woodDark = new Color32(132, 86, 44, 255);
            Color32 steel = new Color32(146, 162, 184, 255);
            Color32 shine = new Color32(216, 228, 242, 255);

            // Crate with golden highlight rim
            FillRect(t, 2, 1, 16, 14, glint);
            FillRect(t, 3, 1, 14, 13, outline);
            FillRect(t, 4, 2, 12, 11, wood);
            FillRect(t, 4, 7, 12, 2, woodDark);

            // Leaning steel girder & brass sparkle on right
            FillRect(t, 13, 3, 13, 6, outline);
            FillRect(t, 14, 4, 11, 4, steel);
            FillRect(t, 14, 7, 11, 1, shine);

            // Sparkle star above crate
            FillRect(t, 21, 13, 1, 5, glint);
            FillRect(t, 19, 15, 5, 1, glint);
            t.SetPixel(21, 15, new Color32(255, 255, 255, 255));
            t.Apply();
            return t;
        }
    }
}
