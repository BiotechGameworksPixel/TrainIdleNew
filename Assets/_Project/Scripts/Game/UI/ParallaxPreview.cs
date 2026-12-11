namespace TrainIdle.Game.UI
{
    /// <summary>
    /// Hooks for the Parallax Simulator: while set, the bottom strip in Play mode scrolls at this ground speed
    /// (canvas pixels per second) instead of the selected train's speed. Never set in builds.
    /// </summary>
    public static class ParallaxPreview
    {
        public static float? GroundSpeedOverride;
    }
}
