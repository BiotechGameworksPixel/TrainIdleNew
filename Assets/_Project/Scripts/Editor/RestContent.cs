using System.Collections.Generic;
using TrainIdle.Data;
using UnityEditor;
using UnityEngine;

namespace TrainIdle.EditorTools
{
    /// <summary>
    /// Factory defaults for how long each locomotive rests at the end of its line (LocomotiveDef ▸ Rest Minutes).
    /// A faster locomotive covers its line sooner, so its rest is shorter in step and stays about the same share of the
    /// day; its role then makes it thirstier or tougher. Locomotives that already have a rest time keep it.
    /// </summary>
    public static class RestContent
    {
        private const float StandardMinutes = 15.5f, StandardSpeed = 14f; // the Red Tank Engine

        private static readonly Dictionary<LocomotiveRole, float> Need = new Dictionary<LocomotiveRole, float>
        {
            [LocomotiveRole.Standard] = 1f,
            [LocomotiveRole.HeavyHauler] = 1.1f,
            [LocomotiveRole.Express] = 1.3f,        // fast and thirsty: short lines
            [LocomotiveRole.LongRunner] = 0.6f,     // built for long lines
            [LocomotiveRole.RapidTransit] = 0.9f,
            [LocomotiveRole.SelfSustaining] = 0.7f,
            [LocomotiveRole.Shortstack] = 1f,
            [LocomotiveRole.Fullride] = 0.9f,
        };

        [MenuItem("TrainIdle/Setup/Ensure Locomotive Rest Times", priority = 30)]
        public static void EnsureFromMenu()
        {
            int n = Apply();
            AssetDatabase.SaveAssets();
            Debug.Log($"[TrainIdle] Rest times ready ({n} locomotives updated).");
        }

        /// <summary>Returns how many locomotives got a rest time.</summary>
        public static int Apply()
        {
            int n = 0;
            foreach (string guid in AssetDatabase.FindAssets("t:LocomotiveDef", new[] { "Assets/_Project/Data" }))
            {
                LocomotiveDef loco = AssetDatabase.LoadAssetAtPath<LocomotiveDef>(AssetDatabase.GUIDToAssetPath(guid));
                if (loco == null || loco.RestMinutes > 0f || loco.BaseSpeed <= 0f) continue;
                SerializedObject so = new SerializedObject(loco);
                so.FindProperty("restMinutes").floatValue = RestMinutes(loco.Role, loco.BaseSpeed);
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(loco);
                n++;
            }
            return n;
        }

        /// <summary>In half minutes.</summary>
        public static float RestMinutes(LocomotiveRole role, float baseSpeed) =>
            Mathf.Max(0.5f, Mathf.Round(StandardMinutes * StandardSpeed / baseSpeed * (Need.TryGetValue(role, out float n) ? n : 1f) * 2f) / 2f);
    }
}
