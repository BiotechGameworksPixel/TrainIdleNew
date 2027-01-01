using System;
using System.Collections.Generic;
using UnityEngine;

namespace TrainIdle.Data
{
    /// <summary>
    /// Shared train look settings (TrainIdle ▸ Trains ▸ Train Look, or the Tech Tree Designer's Look section):
    /// pixel scale, snug coupling and the default vibration. Referenced by GameBalance.trainLook.
    /// </summary>
    [CreateAssetMenu(menuName = "TrainIdle/Train Look", fileName = "TrainLook")]
    public class TrainLookDef : ScriptableObject
    {
        [Tooltip("UI pixels per sprite pixel for every locomotive and wagon (2 = each sprite pixel is 2×2 UI pixels).")]
        [Min(0.25f)] public float pixelScale = 2f;
        [Tooltip("Size every car from its sprite's own pixels × Pixel Scale (on) or from each model's Visual Size (off, old way).")]
        public bool sizeFromSprites = true;
        [Tooltip("Cars touch exactly (only each model's Join offset adds space). Off = old Coupler Gap values.")]
        public bool snugCars = true;
        [Tooltip("Used by every locomotive that doesn't have its own vibration.")]
        public TrainVibration defaultVibration = new TrainVibration();

        [Header("Track (rails + sleepers) — the same in every background")]
        [Tooltip("Draw this track under the train in every background (a background can opt out with 'Hide global track').")]
        public bool trackEnabled = true;
        [Tooltip("The track tile: one wide sprite that repeats (Tile), drawn over the ground and under the train. y = its bottom edge in the strip.")]
        public ParallaxLayerDef track = new ParallaxLayerDef
        {
            name = "Track (global)", isGround = true, groundRole = ParallaxGroundRole.Rails, mode = ParallaxLayerMode.Tile,
            parallax = 1f, y = 50f, scale = 1f,
        };

        /// <summary>Where the wheels stood before the height could be set.</summary>
        public const float DefaultTrainHeight = 59f;

        [Tooltip("Where every train stands: y of its lowest pixels in the strip (Parallax Simulator ▸ Background ▸ Train height). Moving TrainVisual up or down in the scene changes it too.")]
        public float trainHeight = DefaultTrainHeight;

        /// <summary>y of the upper edge of the global track; <paramref name="emptyRows"/> = transparent pixel rows at the top of its sprite.</summary>
        public float TrackTop(int emptyRows = 0) => track.y + (track.sprite != null ? Mathf.Max(0f, track.sprite.rect.height - emptyRows) : 0f) * Mathf.Max(0.05f, track.scale);

        [NonSerialized] private ParallaxBackgroundDef trackHost;

        /// <summary>There's a global track to draw.</summary>
        public bool HasTrack => trackEnabled && track != null && track.enabled && track.sprite != null;

        /// <summary>Copies of the global track between xMin and xMax (canvas px) for a rail scroll distance. Pixel scale 1, whatever the background's.</summary>
        public void GetTrackPlacements(float railScroll, float time, float xMin, float xMax, float viewHeight, List<ParallaxPlacement> results)
        {
            results.Clear();
            if (!HasTrack) return;
            if (trackHost == null)
            {
                trackHost = CreateInstance<ParallaxBackgroundDef>();
                trackHost.hideFlags = HideFlags.HideAndDontSave;
                trackHost.pixelScale = 1f;
            }
            trackHost.GetPlacements(track, railScroll, time, xMin, xMax, viewHeight, results);
        }

        [NonSerialized] private int version;
        public int Version => version;
        public float PixelScale => Mathf.Max(0.25f, pixelScale);
        public void MarkChanged() => version++;

        private void OnValidate() => version++;

        private static TrainLookDef fallback;

        /// <summary>Built-in defaults when no asset is assigned.</summary>
        public static TrainLookDef Default
        {
            get
            {
                if (fallback == null)
                {
                    fallback = CreateInstance<TrainLookDef>();
                    fallback.name = "TrainLook (built-in)";
                    fallback.hideFlags = HideFlags.DontSave;
                }
                return fallback;
            }
        }
    }
}
