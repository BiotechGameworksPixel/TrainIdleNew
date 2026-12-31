using UnityEngine;

namespace TrainIdle.Data
{
    /// <summary>
    /// The camera of the train strip. The strip's borders never change; zooming makes the world inside bigger around a fixed
    /// point: the rails' height, and the middle of the part you can see while the console's map is there. Moving the view
    /// sideways moves every layer of the landscape by its own depth, and the sky not at all.
    /// </summary>
    public readonly struct StripCamera
    {
        public const float Closest = 3f, Furthest = 1f;

        public readonly float Zoom;
        /// <summary>Lower left corner of the world in the strip (strip units).</summary>
        public readonly Vector2 Origin;

        /// <param name="middle">The point across the strip that stays where it is (strip units).</param>
        /// <param name="rails">Height of the rails in the world (world px).</param>
        /// <param name="drop">How far the background lowers the world (Lower ground).</param>
        public StripCamera(float zoom, float middle, float rails, float drop)
        {
            Zoom = Mathf.Max(0.01f, zoom);
            Origin = new Vector2(middle * (1f - Zoom), rails * (1f - Zoom) - drop);
        }

        /// <summary>World px → strip units.</summary>
        public float X(float world) => Origin.x + world * Zoom;
        public float Y(float world) => Origin.y + world * Zoom;

        /// <summary>The part of the world a strip this high shows: its lowest and highest pixel.</summary>
        public Vector2 HeightsSeen(float stripHeight) => new Vector2(-Origin.y / Zoom, (stripHeight - Origin.y) / Zoom);

        /// <summary>
        /// How far the view has to stand to the side (world px, + = further ahead) to have the train in the middle of what
        /// you can see. <paramref name="seenMoved"/>: how far that middle is from its usual place (strip units);
        /// <paramref name="grown"/>: how much longer the train is than when it was placed (world px).
        /// </summary>
        public float CentreOnTrain(float seenMoved, float grown) => -grown * 0.5f - seenMoved / Zoom;

        /// <summary>Zoom after some notches of the mouse wheel (+ = closer), about a tenth each.</summary>
        public static float Wheel(float zoom, float notches)
        {
            float z = Mathf.Clamp(zoom * Mathf.Pow(1.1f, notches), Furthest, Closest);
            return notches < 0f && z < 1.04f ? 1f : z;
        }

        /// <summary>Notches from the mouse's raw scroll value (some systems count 120 a notch, others 1).</summary>
        public static float Notches(float raw) => Mathf.Clamp(Mathf.Abs(raw) >= 20f ? raw / 120f : raw, -4f, 4f);
    }
}
