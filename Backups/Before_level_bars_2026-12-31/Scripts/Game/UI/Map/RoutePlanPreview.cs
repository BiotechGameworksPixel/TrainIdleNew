using System;
using System.Collections.Generic;
using TrainIdle.Data;

namespace TrainIdle.Game.UI
{
    /// <summary>
    /// The route the player is planning right now (the Route panel's draft). The map outlines it with marching ants
    /// while it is being planned; once applied (or cleared) the map outlines the train's active route in solid white.
    /// </summary>
    public static class RoutePlanPreview
    {
        private static readonly List<string> stops = new List<string>();

        public static event Action Changed;

        public static bool IsPlanning => stops.Count >= 2;
        public static IReadOnlyList<string> Stops => stops;
        public static RouteMode Mode { get; private set; } = RouteMode.PingPong;

        public static void Set(IReadOnlyList<string> draft, RouteMode mode)
        {
            bool same = mode == Mode && draft != null && draft.Count == stops.Count;
            if (same)
                for (int i = 0; i < stops.Count; i++)
                    if (stops[i] != draft[i]) { same = false; break; }
            if (same) return;
            stops.Clear();
            if (draft != null) stops.AddRange(draft);
            Mode = mode;
            Changed?.Invoke();
        }

        public static void Clear()
        {
            if (stops.Count == 0) return;
            stops.Clear();
            Changed?.Invoke();
        }
    }
}
