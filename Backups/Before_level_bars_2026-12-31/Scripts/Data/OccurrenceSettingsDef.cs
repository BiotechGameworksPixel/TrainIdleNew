using System;
using System.Collections.Generic;
using UnityEngine;

namespace TrainIdle.Data
{
    /// <summary>How often decisions come up and how the kinds are mixed (Data/OccurrenceSettings.asset, linked in GameBalance).</summary>
    [CreateAssetMenu(menuName = "TrainIdle/Occurrence Settings", fileName = "OccurrenceSettings")]
    public class OccurrenceSettingsDef : ScriptableObject
    {
        [Serializable]
        public struct KindShare
        {
            public OccurrenceKind kind;
            [Tooltip("How often this kind comes up compared with the others.")]
            [Min(0f)] public float share;
        }

        [Header("How often (minutes the game is open; none come while one waits for an answer)")]
        [Tooltip("The first one in a new game.")]
        [Min(0.1f)] public float firstAfterMinutes = 10f;
        [Tooltip("Shortest time from an answer to the next decision.")]
        [Min(0.1f)] public float minMinutes = 20f;
        [Tooltip("Longest time from an answer to the next decision.")]
        [Min(0.1f)] public float maxMinutes = 35f;
        [Tooltip("The last so many decisions don't come up again.")]
        [Min(0)] public int noRepeat = 10;

        [Header("The mix")]
        public List<KindShare> mix = new List<KindShare>
        {
            new KindShare { kind = OccurrenceKind.TradeOff, share = 68f },
            new KindShare { kind = OccurrenceKind.ClearAnswer, share = 15f },
            new KindShare { kind = OccurrenceKind.BothGood, share = 13f },
            new KindShare { kind = OccurrenceKind.BothBad, share = 4f },
        };

        [Header("The window")]
        [Tooltip("Seconds the window stays open by itself. After that only its button stays, until the player decides. 0 = stays open.")]
        [Min(0f)] public float windowSeconds = 60f;

        public float ShareOf(OccurrenceKind kind)
        {
            float sum = 0f;
            foreach (KindShare k in mix) if (k.kind == kind) sum += Mathf.Max(0f, k.share);
            return sum;
        }
    }
}
