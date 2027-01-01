using System.Collections.Generic;
using System.Linq;
using TrainIdle.Data;
using UnityEditor;
using UnityEngine;

namespace TrainIdle.EditorTools
{
    /// <summary>
    /// Makes the occurrences of <see cref="OccurrenceEvents"/> into assets (Data/Occurrences) and links them. Assets that are
    /// there already are left alone: after that they are edited in the Inspector. TrainIdle ▸ Setup.
    /// </summary>
    public static class OccurrenceContent
    {
        public const string Folder = "Assets/_Project/Data/Occurrences";
        public const string SettingsPath = "Assets/_Project/Data/OccurrenceSettings.asset";
        private const string BalancePath = "Assets/_Project/Data/GameBalance.asset";
        private const string DatabasePath = "Assets/_Project/Data/DefinitionDatabase.asset";

        [MenuItem("TrainIdle/Setup/Add Missing Occurrences", priority = 42)]
        public static void AddFromMenu() => Debug.Log(Apply(false));

        [MenuItem("TrainIdle/Setup/Reset All Occurrences (overwrites hand edits)", priority = 43)]
        public static void ResetFromMenu()
        {
            if (EditorUtility.DisplayDialog("Occurrences", "Writes the table in OccurrenceEvents.cs over every occurrence with the same id.", "Reset", "Cancel")) Debug.Log(Apply(true));
        }

        public static string Apply(bool overwrite)
        {
            GameBalance balance = AssetDatabase.LoadAssetAtPath<GameBalance>(BalancePath);
            if (balance.occurrences == null)
            {
                OccurrenceSettingsDef settings = AssetDatabase.LoadAssetAtPath<OccurrenceSettingsDef>(SettingsPath);
                if (settings == null)
                {
                    settings = ScriptableObject.CreateInstance<OccurrenceSettingsDef>();
                    AssetDatabase.CreateAsset(settings, SettingsPath);
                }
                balance.occurrences = settings;
                EditorUtility.SetDirty(balance);
                AssetDatabase.SaveAssetIfDirty(balance);
            }
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/_Project/Data", "Occurrences");

            DefinitionDatabase db = AssetDatabase.LoadAssetAtPath<DefinitionDatabase>(DatabasePath);
            UiTheme theme = AssetDatabase.LoadAssetAtPath<UiTheme>(WidgetHudBuilder.ThemeAssetPath);
            Dictionary<string, OccurrenceDef> there = AssetDatabase.FindAssets("t:OccurrenceDef")
                .Select(g => AssetDatabase.LoadAssetAtPath<OccurrenceDef>(AssetDatabase.GUIDToAssetPath(g)))
                .Where(o => o != null).GroupBy(o => o.Id).ToDictionary(g => g.Key, g => g.First());
            int made = 0, reset = 0;
            foreach (OccurrenceEvents.Entry e in OccurrenceEvents.All)
            {
                bool fresh = !there.TryGetValue(e.Id, out OccurrenceDef def);
                if (!fresh && !overwrite) continue;
                if (fresh)
                {
                    def = ScriptableObject.CreateInstance<OccurrenceDef>();
                    string file = string.Concat(e.Id.Split('_').Select(w => char.ToUpperInvariant(w[0]) + w.Substring(1)));
                    AssetDatabase.CreateAsset(def, $"{Folder}/Occurrence_{file}.asset");
                    there[e.Id] = def;
                    made++;
                }
                else reset++;
                def.EditorFill(e.Kind, e.Weight, e.ManagerLevel, e.Lines, e.Needs, e.A, e.B);
                SerializedObject so = new SerializedObject(def);
                so.FindProperty("id").stringValue = e.Id;
                so.FindProperty("displayName").stringValue = e.Name;
                so.FindProperty("description").stringValue = e.Story;
                so.FindProperty("icon").objectReferenceValue = Icon(theme, e.Icon);
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(def);
                AssetDatabase.SaveAssetIfDirty(def);
            }
            List<GameDefinition> all = db.Definitions.ToList();
            int before = all.Count;
            foreach (OccurrenceDef o in there.Values) if (!all.Contains(o)) all.Add(o);
            if (all.Count != before)
            {
                db.SetDefinitions(all);
                EditorUtility.SetDirty(db);
                AssetDatabase.SaveAssetIfDirty(db);
            }
            return $"[TrainIdle] Occurrences: {made} made, {reset} reset, {there.Count} in all";
        }

        private static Sprite Icon(UiTheme theme, OccurrenceIcon icon)
        {
            switch (icon)
            {
                case OccurrenceIcon.Money: return theme.iconShop;
                case OccurrenceIcon.People: return theme.iconProfile;
                case OccurrenceIcon.Freight: return theme.iconInventory;
                case OccurrenceIcon.Train: return theme.iconLines;
                case OccurrenceIcon.Works: return theme.iconSettings;
                case OccurrenceIcon.Repair: return theme.iconResearch;
                case OccurrenceIcon.Travel: return theme.iconMap;
                default: return theme.iconQuests;
            }
        }
    }
}
