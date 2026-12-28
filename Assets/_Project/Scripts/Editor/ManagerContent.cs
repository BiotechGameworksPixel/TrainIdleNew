using System.Collections.Generic;
using TrainIdle.Data;
using UnityEditor;
using UnityEngine;

namespace TrainIdle.EditorTools
{
    /// <summary>
    /// Phase 6 factory defaults: Data/ManagerLevels.asset (XP sources + 15-level table) assigned to GameBalance.
    /// Existing tables are left alone unless <c>overwrite</c> is true.
    /// Menu: TrainIdle ▸ Setup ▸ Ensure Manager Levels.
    /// </summary>
    public static class ManagerContent
    {
        public const string AssetPath = "Assets/_Project/Data/ManagerLevels.asset";
        private const string BalancePath = "Assets/_Project/Data/GameBalance.asset";

        [MenuItem("TrainIdle/Setup/Ensure Manager Levels", priority = 26)]
        public static void EnsureFromMenu()
        {
            ManagerLevelsDef t = Ensure(overwrite: false);
            Selection.activeObject = t;
            EditorGUIUtility.PingObject(t);
            Debug.Log("[TrainIdle] Manager levels ready (Data/ManagerLevels.asset, assigned to GameBalance).");
        }

        [MenuItem("TrainIdle/Setup/Reset Manager Levels (overwrite)", priority = 27)]
        public static void ResetFromMenu()
        {
            if (!EditorUtility.DisplayDialog("Reset Manager Levels", "Overwrite Data/ManagerLevels.asset with the factory XP values and level table?", "Overwrite", "Cancel"))
                return;
            Ensure(overwrite: true);
        }

        public static ManagerLevelsDef Ensure(bool overwrite)
        {
            ManagerLevelsDef t = AssetDatabase.LoadAssetAtPath<ManagerLevelsDef>(AssetPath);
            bool isNew = t == null;
            if (isNew)
            {
                t = ScriptableObject.CreateInstance<ManagerLevelsDef>();
                AssetDatabase.CreateAsset(t, AssetPath);
            }
            if (isNew || overwrite || t.levels == null || t.levels.Count == 0) Fill(t);
            EditorUtility.SetDirty(t);

            GameBalance balance = AssetDatabase.LoadAssetAtPath<GameBalance>(BalancePath);
            if (balance != null && (balance.managerLevels == null || overwrite))
            {
                balance.managerLevels = t;
                // Auto-Repair now comes from Manager Lv.4 (answers Open Question 9), so it is no longer free from the start.
                balance.autoRepairUnlockedAtStart = false;
                EditorUtility.SetDirty(balance);
            }
            AssetDatabase.SaveAssets();
            return t;
        }

        /// <summary>
        /// Pacing (legs ~6 min, ~10 trips per line per hour): Lv.2 (2nd line) after the first contracts (~20–30 min),
        /// a 3rd line around the Tier 1 research, 4–5 lines in the Tier 2–3 range, ~9 lines at the end of the table.
        /// </summary>
        /// <summary>Total XP per level (2026-12 playtest: early lines stay quick, Lv.15 takes about a week of widget play).</summary>
        public static readonly long[] FactoryXp = { 0, 40, 110, 220, 450, 900, 1600, 2600, 4000, 6000, 9000, 18000, 30000, 48000, 72000 };

        private static void Fill(ManagerLevelsDef t)
        {
            t.xpPerTrip = 3;
            t.xpPerDelivery = 1;
            t.contractXpMultiplier = 1f;
            t.xpPerResearchedModel = 10;
            t.xpPerResearchedUpgrade = 3;
            t.xpPerNewLine = 25;
            t.xpPerTownLevel = 5;
            t.xpPerRegionWelfareLevel = 40;
            t.baseTrainLines = 1;
            t.levels = new List<ManagerLevel>
            {
                L(0, "Trainee Conductor"),
                L(40, "Conductor", lines: 1),
                L(110, null, slots: 1),
                L(220, "Senior Conductor", lines: 1, autoRepair: true),
                L(450, null, speed: 0.10f, money: 3000d),
                L(900, "Dispatcher", lines: 1),
                L(1600, null, slots: 1),
                L(2600, "Senior Dispatcher", lines: 1),
                L(4000, null, speed: 0.10f, money: 150000d),
                L(6000, "Line Manager", lines: 1),
                L(9000, null, slots: 1),
                L(18000, "Network Manager", lines: 1),
                L(30000, null, speed: 0.15f, money: 3000000d),
                L(48000, "Rail Baron", lines: 1),
                L(72000, "Railway Tycoon", lines: 1, slots: 1),
            };
        }

        private static ManagerLevel L(long xp, string title, int lines = 0, int slots = 0, float speed = 0f,
            bool autoRepair = false, double money = 0d, string note = null) => new ManagerLevel
        {
            totalXp = xp, title = title, trainLines = lines, researchSlots = slots, researchSpeedBonus = speed,
            unlocksAutoRepair = autoRepair, moneyReward = money, note = note,
        };
    }
}
