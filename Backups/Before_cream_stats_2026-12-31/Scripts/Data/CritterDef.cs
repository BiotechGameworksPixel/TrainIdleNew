using System;
using System.Collections.Generic;
using UnityEngine;

namespace TrainIdle.Data
{
    /// <summary>A flip-book: frames played at a speed.</summary>
    [Serializable]
    public class CritterAnim
    {
        public List<Sprite> frames = new List<Sprite>();
        [Min(0f)] public float fps = 8f;
        [Tooltip("Off = plays once and holds the last frame (used for fidgets: they go back to idle when done).")]
        public bool loop = true;

        public bool HasFrames => frames != null && frames.Count > 0 && frames[0] != null;
        public float Duration => fps > 0f && frames != null && frames.Count > 0 ? frames.Count / fps : 0f;

        public Sprite FrameAt(float time)
        {
            if (frames == null || frames.Count == 0) return null;
            if (fps <= 0f || frames.Count == 1) return frames[0];
            int f = Mathf.FloorToInt(time * fps);
            f = loop ? ((f % frames.Count) + frames.Count) % frames.Count : Mathf.Clamp(f, 0, frames.Count - 1);
            return frames[f] != null ? frames[f] : frames[0];
        }
    }

    /// <summary>
    /// One kind of animal for the station wildlife (pigeons, sparrows, crows…): how it looks while sitting, fidgeting
    /// and flying, and how it flies off when the train comes. Edit in TrainIdle ▸ Art ▸ Wildlife Editor.
    /// Assets: Assets/_Project/Data/Wildlife/.
    /// </summary>
    [CreateAssetMenu(menuName = "TrainIdle/Wildlife/Critter", fileName = "Critter_")]
    public sealed class CritterDef : ScriptableObject
    {
        public string displayName = "Bird";

        [Header("Look")]
        [Tooltip("Sitting still (a single frame is fine).")]
        public CritterAnim idle = new CritterAnim { fps = 2f };
        [Tooltip("Little things it does while sitting: peck, look around, preen, hop. One is picked at random now and then.")]
        public List<CritterAnim> fidgets = new List<CritterAnim>();
        [Tooltip("Seconds between fidgets (random between the two).")]
        [Min(0.1f)] public float fidgetEveryMin = 1.5f;
        [Min(0.1f)] public float fidgetEveryMax = 5f;
        [Tooltip("Flying (wing flaps).")]
        public CritterAnim fly = new CritterAnim { fps = 12f };
        [Tooltip("The sprites face right (the bird is mirrored to face where it goes).")]
        public bool spritesFaceRight = true;
        [Tooltip("Size multiplier (1 = one sprite pixel per strip pixel).")]
        [Min(0.1f)] public float scale = 1f;
        [Tooltip("Random brightness change per bird, ± fraction (so a group isn't identical).")]
        [Range(0f, 0.5f)] public float shadeJitter = 0.08f;

        [Header("Flying off")]
        [Tooltip("Seconds between noticing the train and taking off (random, per bird): bigger range = a looser scatter.")]
        [Min(0f)] public float reactMin = 0f;
        [Min(0f)] public float reactMax = 0.5f;
        [Tooltip("Flight speed in strip pixels per second (random per bird).")]
        [Min(1f)] public float speedMin = 110f;
        [Min(1f)] public float speedMax = 170f;
        [Tooltip("How steeply it climbs when it flees: 0 = flat, 1 = 45°, 2 = steep.")]
        [Range(0f, 3f)] public float climb = 0.9f;
        [Tooltip("Speeds up for this long after taking off (seconds).")]
        [Min(0.01f)] public float takeoffTime = 0.35f;
        [Tooltip("Up-down wobble while flying, ± pixels.")]
        [Min(0f)] public float wobble = 3f;
        [Tooltip("Wobbles per second.")]
        [Min(0f)] public float wobbleRate = 2.5f;

        [Header("Coming back")]
        [Tooltip("Speed when it flies back to land (pixels per second).")]
        [Min(1f)] public float landingSpeed = 90f;

        public Sprite AnySprite => idle.HasFrames ? idle.frames[0] : fly.HasFrames ? fly.frames[0] : null;
    }
}
