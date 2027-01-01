using System.Collections.Generic;
using System.Linq;
using TrainIdle.Data;
using UnityEditor;
using UnityEngine;

namespace TrainIdle.EditorTools
{
    /// <summary>
    /// The four sectors of Pine Valley: which town lies where, what it is like and what it asks for, and the sector names
    /// and borders on the map. Every sector leans to one build path, with one or two towns of another kind in it.
    /// TrainIdle ▸ Setup ▸ Reset Pine Valley Sectors writes this table over the towns' own settings.
    /// </summary>
    public static class SectorContent
    {
        private const string DataRoot = "Assets/_Project/Data";

        private static readonly (string id, string name, string path, string text, Vector2 label)[] Sectors =
        {
            ("quarryside", "Quarryside", "freight", "Pits, timber yards and the river harbour. Heavy freight pays here.", new Vector2(-275f, -165f)),
            ("lakeshore", "Lakeshore", "city", "The towns around the lake. Everyone here takes the train to work.", new Vector2(-150f, 185f)),
            ("high_moors", "High Moors", "tour", "Ridges, hot springs and mountain views. Guests come a long way and pay for comfort.", new Vector2(250f, 160f)),
            ("southfields", "Southfields", "valley", "Mills, bakers and markets on the plains. Fine goods in careful hands.", new Vector2(230f, -300f)),
        };

        private static TownTrait[] Is(params TownTrait[] t) => t;
        private static TownService[] Asks(params TownService[] s) => s;

        private static readonly (string station, string sector, TownTrait[] traits, TownService[] asks, string text)[] Towns =
        {
            ("westport", "quarryside", Is(TownTrait.TradeHub, TownTrait.IndustrialTown), Asks(TownService.MixedGoods, TownService.BulkFreight), null),
            ("ironvale_quarry", "quarryside", Is(TownTrait.MiningCamp), Asks(TownService.BulkFreight, TownService.MixedGoods), null),
            ("maple_junction", "quarryside", Is(TownTrait.TradeHub), Asks(TownService.BulkFreight, TownService.MixedGoods), null),
            ("goldenfield", "quarryside", Is(TownTrait.FarmingVillage), Asks(TownService.Liquids, TownService.BulkFreight), null),
            ("foxhollow", "quarryside", Is(TownTrait.Resort), Asks(TownService.Sightseeing, TownService.FirstClass), "Cabins in the woods. Guests come from all over the valley to see the foxes."),

            ("lakeside", "lakeshore", Is(TownTrait.CommuterTown), Asks(TownService.CommuterRuns, TownService.MixedGoods), null),
            ("northgate", "lakeshore", Is(TownTrait.CommuterTown), Asks(TownService.CommuterRuns, TownService.MixedGoods), null),
            ("thornbury", "lakeshore", Is(TownTrait.IndustrialTown), Asks(TownService.CommuterRuns, TownService.BulkFreight), null),
            ("fernhill", "lakeshore", Is(TownTrait.Boomtown), Asks(TownService.CommuterRuns, TownService.MixedGoods), "Orchards until last spring, new streets today. Everyone is moving to the hill with the lake view."),
            ("stillwater", "lakeshore", Is(TownTrait.Resort), Asks(TownService.NightTrains, TownService.Sightseeing), null),
            ("oakridge", "lakeshore", Is(TownTrait.TradeHub), Asks(TownService.MixedGoods, TownService.BulkFreight), null),

            ("watchtower", "high_moors", Is(TownTrait.Resort, TownTrait.ArtisanTown), Asks(TownService.Sightseeing, TownService.FragileGoods), null),
            ("summit_lodge", "high_moors", Is(TownTrait.Resort), Asks(TownService.Sightseeing, TownService.FirstClass), null),
            ("rosewater", "high_moors", Is(TownTrait.Resort, TownTrait.UpscaleCity), Asks(TownService.NightTrains, TownService.FirstClass), null),
            ("highmoor", "high_moors", Is(TownTrait.ArtisanTown), Asks(TownService.FragileGoods, TownService.Valuables), null),
            ("cedar_falls", "high_moors", Is(TownTrait.IndustrialTown), Asks(TownService.CommuterRuns, TownService.BulkFreight), null),

            ("millbrook", "southfields", Is(TownTrait.FarmingVillage), Asks(TownService.Liquids, TownService.BulkFreight), null),
            ("willow_bend", "southfields", Is(TownTrait.ArtisanTown), Asks(TownService.FragileGoods, TownService.Liquids), null),
            ("eastbrook", "southfields", Is(TownTrait.ArtisanTown), Asks(TownService.Valuables, TownService.FragileGoods), "Market town at the edge of the red rock country. Its jewellers buy and sell what fits in a vault."),
            ("amberley", "southfields", Is(TownTrait.UpscaleCity), Asks(TownService.FirstClass, TownService.NightTrains), null),
            ("copperton", "southfields", Is(TownTrait.MiningCamp), Asks(TownService.BulkFreight, TownService.MixedGoods), null),
            ("sunnyside", "southfields", Is(TownTrait.CommuterTown), Asks(TownService.CommuterRuns, TownService.MixedGoods), null),
        };

        /// <summary>Goods these towns buy on top of their own list, so that freight can be sold inside Southfields too.</summary>
        private static readonly string[] AlsoBuyCrates = { "willow_bend", "eastbrook", "sunnyside" };

        private const string BorderName = "Sector border";
        private static readonly Vector2[][] Borders =
        {
            new[] { new Vector2(-560f, 130f), new Vector2(-400f, 125f), new Vector2(-300f, 55f), new Vector2(-265f, -65f), new Vector2(-170f, -100f), new Vector2(-75f, -80f) },
            new[] { new Vector2(-75f, -80f), new Vector2(-115f, -230f), new Vector2(-125f, -375f) },
            new[] { new Vector2(-75f, -80f), new Vector2(-15f, 5f), new Vector2(20f, 50f) },
            new[] { new Vector2(20f, 50f), new Vector2(-5f, 150f), new Vector2(45f, 250f), new Vector2(40f, 365f) },
            new[] { new Vector2(20f, 50f), new Vector2(130f, -45f), new Vector2(300f, -45f), new Vector2(410f, 0f), new Vector2(545f, -5f) },
        };

        [MenuItem("TrainIdle/Setup/Reset Pine Valley Sectors", priority = 41)]
        public static void RunFromMenu()
        {
            if (EditorUtility.DisplayDialog("Pine Valley sectors", "Writes the sector table over the traits, sliders, services and texts of the towns.", "Reset", "Cancel")) Debug.Log(Apply());
        }

        public static string Apply()
        {
            Dictionary<string, SectorDef> sectors = new Dictionary<string, SectorDef>();
            RegionDef region = AssetDatabase.LoadAssetAtPath<RegionDef>(DataRoot + "/Regions/Region_PineValley.asset");
            if (!AssetDatabase.IsValidFolder(DataRoot + "/Sectors")) AssetDatabase.CreateFolder(DataRoot, "Sectors");
            foreach (var s in Sectors)
            {
                string path = $"{DataRoot}/Sectors/Sector_{s.name.Replace(" ", "")}.asset";
                SectorDef def = AssetDatabase.LoadAssetAtPath<SectorDef>(path);
                if (def == null) { def = ScriptableObject.CreateInstance<SectorDef>(); AssetDatabase.CreateAsset(def, path); }
                SerializedObject so = new SerializedObject(def);
                so.FindProperty("id").stringValue = s.id;
                so.FindProperty("displayName").stringValue = s.name;
                so.FindProperty("description").stringValue = s.text;
                so.FindProperty("region").objectReferenceValue = region;
                so.FindProperty("leansTo").stringValue = s.path;
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(def);
                sectors[s.id] = def;
            }

            ResourceDef crates = AssetDatabase.LoadAssetAtPath<ResourceDef>(DataRoot + "/Resources/Resource_GeneralCrates.asset");
            int n = 0;
            foreach (string guid in AssetDatabase.FindAssets("t:StationDef", new[] { DataRoot }))
            {
                StationDef st = AssetDatabase.LoadAssetAtPath<StationDef>(AssetDatabase.GUIDToAssetPath(guid));
                var row = Towns.FirstOrDefault(t => t.station == st.Id);
                if (row.station == null) { Debug.LogWarning($"[TrainIdle] {st.Id} has no sector"); continue; }
                st.SetTownTraits(row.traits);
                st.ApplyTraitPresets();
                st.SetServices(row.asks);
                SerializedObject so = new SerializedObject(st);
                so.FindProperty("sector").objectReferenceValue = sectors[row.sector];
                if (row.text != null) so.FindProperty("description").stringValue = row.text;
                SerializedProperty buys = so.FindProperty("demands");
                if (AlsoBuyCrates.Contains(st.Id) && !st.Demands.Contains(crates))
                {
                    buys.InsertArrayElementAtIndex(buys.arraySize);
                    buys.GetArrayElementAtIndex(buys.arraySize - 1).objectReferenceValue = crates;
                }
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(st);
                n++;
            }
            DrawOnMap();
            AssetDatabase.SaveAssets();
            return $"{n} towns in {sectors.Count} sectors";
        }

        /// <summary>Names and dashed borders, as ordinary Map Maker names and lines.</summary>
        private static void DrawOnMap()
        {
            MapDef map = AssetDatabase.LoadAssetAtPath<MapDef>(DataRoot + "/Map/Map_PineValley.asset");
            if (map == null) return;
            map.lines.RemoveAll(l => l != null && l.name == BorderName);
            map.labels.RemoveAll(l => l != null && Sectors.Any(s => s.name == l.text));
            foreach (Vector2[] points in Borders)
                map.lines.Add(new MapLine
                {
                    name = BorderName, kind = MapLineKind.Border, points = points.ToList(), widthStart = 2f, widthEnd = 2f, dashed = true,
                    color = new Color(0.36f, 0.22f, 0.2f, 0.8f),
                });
            foreach (var s in Sectors)
                map.labels.Add(new MapLabel
                {
                    text = s.name, position = s.label, style = MapLabelStyle.Region, size = 1,
                    color = new Color(1f, 0.9647059f, 0.8862745f), shadow = new Color(0.29f, 0.196f, 0.243f, 0.82f),
                });
            map.MarkChanged();
            EditorUtility.SetDirty(map);
        }
    }
}
