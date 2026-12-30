using TrainIdle.Data;
using UnityEngine;

namespace TrainIdle.Game.UI
{
    /// <summary>
    /// A sky chosen by hand: the preview of the Sky And Weather window in the editor, and the F1 menu in the game.
    /// Values below 0 (or no weather) follow the clock.
    /// </summary>
    public static class SkyTest
    {
        public static float Hour = -1f;
        /// <summary>Hours that pass per second while an hour is chosen (0 = it stands still).</summary>
        public static float Speed;
        public static float Moon = -1f;
        public static WeatherKind? Weather;
        /// <summary>Seconds a weather chosen by hand takes to come (0 = at once): clouds first, then the rain.</summary>
        public static float ChangeSeconds;
        /// <summary>Rain, snow, wind, fog, clouds and leaves mixed by hand (wins over the weather above).</summary>
        public static WeatherMix? Mix;
        /// <summary>Another climate than the one where the train is: other chances, northern lights in the cold.</summary>
        public static Biome? Climate;
        /// <summary>Minutes the clock is ahead: skips to a later time and weather, as they would really come.</summary>
        public static double Ahead;
        /// <summary>The background as painted, to compare.</summary>
        public static bool Off;
        public static bool NoCloudShadows, NoGroundShadows;
        /// <summary>0-1: a wet land, snow on the land, a rainbow, northern lights.</summary>
        public static float Wet = -1f, White = -1f, Rainbow = -1f, Aurora = -1f;
        /// <summary>Asks for one lightning.</summary>
        public static bool Lightning;
        /// <summary>Goes up with every change, so the edited scene redraws.</summary>
        public static int Version;

        public static bool Any => Hour >= 0f || Moon >= 0f || Weather.HasValue || Wet >= 0f || White >= 0f || Rainbow >= 0f || Aurora >= 0f || Mix.HasValue || Climate.HasValue || Ahead != 0d || Off || NoCloudShadows || NoGroundShadows;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void FollowTheClock()
        {
            Hour = Moon = Wet = White = Rainbow = Aurora = -1f;
            Speed = 0f;
            Weather = null;
            Mix = null;
            Climate = null;
            ChangeSeconds = 0f;
            Ahead = 0d;
            Lightning = Off = NoCloudShadows = NoGroundShadows = false;
            Version++;
        }

        /// <summary>Hour, moon and weather by the clock again; how far it is ahead and the climate stay.</summary>
        public static void FollowSky()
        {
            double ahead = Ahead;
            Biome? climate = Climate;
            FollowTheClock();
            Ahead = ahead;
            Climate = climate;
        }

        /// <summary>The evening the scenery is painted in: what the editor shows until something else is chosen.</summary>
        public static void AsPainted()
        {
            FollowTheClock();
            Hour = 18f;
            Moon = 0.5f;
            Weather = WeatherKind.Clear;
            Wet = White = Rainbow = Aurora = 0f;
        }
    }
}
