using System;
using System.Collections.Generic;
using UnityEngine;

namespace TrainIdle.Data
{
    /// <summary>One stop of a window's tour: what the frame goes around and what the plate beside it says.</summary>
    [Serializable]
    public sealed class UiTourStep
    {
        public string title;
        [TextArea(2, 5)] public string text;
        [Tooltip("What the frame goes around, as a path inside the window's prefab (\"Body/LeftColumn/Header\"), or a thing the game makes, " +
                 "by its name (\"@rest\"), with a part of it (\"@rest/ButtonA\"). A + B frames both. A | B takes the first one that is there.")]
        public string target;
        [Tooltip("Tab or page the window goes to first, by its label. Empty = stay.")]
        public string tab;
        [Tooltip("Framed instead while the target isn't there: a new player has no such thing yet. Empty = the whole window.")]
        public string elsewhere;
        [Tooltip("Said instead of the text while the target isn't there. Empty = the same text.")]
        [TextArea(2, 5)] public string textElsewhere;
    }

    /// <summary>
    /// The tour a window's i button starts, one asset per window in Data/Tours. Steps can be edited, moved, added and taken out
    /// here; the plate they show on is PF_UiTour.
    /// </summary>
    [CreateAssetMenu(menuName = "TrainIdle/UI Tour", fileName = "Tour_")]
    public sealed class UiTourDef : ScriptableObject
    {
        public List<UiTourStep> steps = new List<UiTourStep>();
    }
}
