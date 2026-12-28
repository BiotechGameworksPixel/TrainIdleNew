using System;
using System.Collections.Generic;
using UnityEngine;

namespace TrainIdle.Data
{
    /// <summary>
    /// What time and what weather it is. Worked out from the real time alone, so nothing has to be saved: the day goes
    /// on while the game is closed, and starting the game twice shows the same sky.
    /// </summary>
    public static class SkyClock
    {
        private static readonly DateTime Start = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        /// <summary>Days of the game since its first one (with a part of the running day).</summary>
        public static double Days(DateTime utc, float dayMinutes) => (utc - Start).TotalMinutes / Math.Max(0.1, dayMinutes);

        /// <summary>The hour (0-24) after a part (0-1) of the day has passed. The night begins in the evening and ends after midnight.</summary>
        public static float HourAt(SkyDef def, double days)
        {
            float before = def.nightShare * SkyDef.DawnAt / (SkyDef.DawnAt + 24f - SkyDef.NightAt); // the part of the night after midnight
            float t = (float)(days - Math.Floor(days)) * (def.dawnShare + def.dayShare + def.eveningShare + def.nightShare);
            if (t < before) return SkyDef.DawnAt * t / before;
            t -= before;
            if (t < def.dawnShare) return Mathf.Lerp(SkyDef.DawnAt, SkyDef.DayAt, t / def.dawnShare);
            t -= def.dawnShare;
            if (t < def.dayShare) return Mathf.Lerp(SkyDef.DayAt, SkyDef.EveningAt, t / def.dayShare);
            t -= def.dayShare;
            if (t < def.eveningShare) return Mathf.Lerp(SkyDef.EveningAt, SkyDef.NightAt, t / def.eveningShare);
            t -= def.eveningShare;
            return Mathf.Min(23.999f, Mathf.Lerp(SkyDef.NightAt, 24f, t / Mathf.Max(1e-4f, def.nightShare - before)));
        }

        /// <summary>Phase of the moon: 0 new, 0.25 half and growing, 0.5 full. The same from dusk to dawn.</summary>
        public static float MoonAt(SkyDef def, double days)
        {
            int n = Math.Max(1, def.nightsPerMoon);
            long night = (long)Math.Floor(days) + (HourAt(def, days) >= 12f ? 1 : 0);
            return (((night % n) + n) % n) / (float)n;
        }

        /// <summary>The hour on the PC's clock.</summary>
        public static float RealHour(DateTime local) => (float)local.TimeOfDay.TotalHours;

        /// <summary>The real moon: days since a known new moon, in turns of 29.53 days.</summary>
        public static float RealMoon(DateTime utc)
        {
            double days = (utc - new DateTime(2000, 1, 6, 18, 14, 0, DateTimeKind.Utc)).TotalDays / 29.530588853;
            return (float)(days - Math.Floor(days));
        }

        public static string MoonName(float phase)
        {
            switch (Mathf.RoundToInt(Mathf.Repeat(phase, 1f) * 8f) % 8)
            {
                case 0: return "New moon";
                case 1: return "Waxing crescent";
                case 2: return "First quarter";
                case 3: return "Waxing gibbous";
                case 4: return "Full moon";
                case 5: return "Waning gibbous";
                case 6: return "Last quarter";
                default: return "Waning crescent";
            }
        }

        // ------------------------------------------------------------------ Weather

        private static float Random01(long n)
        {
            unchecked
            {
                ulong h = (ulong)n * 0x9E3779B97F4A7C15UL + 0xD1B54A32D192ED03UL;
                h = (h ^ (h >> 30)) * 0xBF58476D1CE4E5B9UL;
                h = (h ^ (h >> 27)) * 0x94D049BB133111EBUL;
                return ((h ^ (h >> 31)) >> 40) / 16777216f;
            }
        }

        /// <summary>The weather of one spell. Fog likes the morning, snow the real winter.</summary>
        public static WeatherKind KindOf(SkyDef def, Biome biome, long spell, float hour, int month)
        {
            float Chance(WeatherDef w)
            {
                if (w == null) return 0f;
                float c = w.ChanceIn(biome);
                if (w.kind == WeatherKind.Snow && def.snowByMonth != null && def.snowByMonth.Length == 12) c *= biome == Biome.Cold ? 1f : def.snowByMonth[Mathf.Clamp(month, 1, 12) - 1];
                if (w.kind == WeatherKind.Fog) c *= hour > 3.5f && hour < 8.5f ? 3f : 0.35f;
                return c;
            }
            float sum = 0f;
            foreach (WeatherDef w in def.weathers) sum += Chance(w);
            if (sum <= 0f) return WeatherKind.Clear;
            float pick = Random01(spell) * sum;
            foreach (WeatherDef w in def.weathers)
            {
                pick -= Chance(w);
                if (pick < 0f) return w.kind;
            }
            return WeatherKind.Clear;
        }

        /// <summary>Minutes until the next weather comes.</summary>
        public static double UntilNext(SkyDef def, DateTime utc)
        {
            double minutes = (utc - Start).TotalMinutes, length = Math.Max(1.0, def.weatherMinutes);
            return (Math.Floor(minutes / length) + 1.0) * length - minutes;
        }

        /// <summary>What is in the air now, and what kind of weather it is (the one that is coming in while it changes).</summary>
        public static WeatherMix WeatherAt(SkyDef def, Biome biome, DateTime utc, Func<DateTime, float> hourAt, out WeatherKind kind)
        {
            double minutes = (utc - Start).TotalMinutes, length = Math.Max(1.0, def.weatherMinutes);
            long spell = (long)Math.Floor(minutes / length);
            WeatherKind Kind(long n)
            {
                DateTime at = Start.AddMinutes(n * length);
                return KindOf(def, biome, n, hourAt(at), at.Month);
            }
            kind = Kind(spell);
            float since = (float)((minutes - spell * length) * 60.0);
            if (since >= def.changeSeconds) return def.MixOf(kind);
            return WeatherMix.Change(def.MixOf(Kind(spell - 1)), def.MixOf(kind), since / Mathf.Max(1f, def.changeSeconds));
        }
    }

    /// <summary>What the weather leaves behind: a wet or white land, and the rainbow after the rain.</summary>
    public sealed class SkyGround
    {
        public float Wet, White, Rainbow;
        private float sinceRain = 1e6f;

        public void Step(SkyDef def, WeatherMix mix, float sunUp, float dt)
        {
            float wetTo = Mathf.Clamp01(mix.rain * 2.4f);
            Wet = Mathf.MoveTowards(Wet, Mathf.Max(wetTo, mix.rain > 0.02f ? Wet : 0f), dt / (wetTo > Wet ? def.wetSeconds : def.drySeconds));
            float whiteTo = mix.snow > 0.05f ? Mathf.Clamp01(0.45f + mix.snow * 0.8f) : 0f;
            // Rain washes the snow away.
            White = Mathf.MoveTowards(White, whiteTo, dt / (whiteTo > White ? def.whiteSeconds : def.meltSeconds / (1f + 3f * mix.rain)));
            sinceRain = mix.rain > 0.15f ? 0f : sinceRain + dt;
            bool show = sinceRain < def.rainbowSeconds && sunUp > 0.05f && mix.cover < 0.6f;
            Rainbow = Mathf.MoveTowards(Rainbow, show ? 1f : 0f, dt / (show ? 18f : 30f));
        }

        public void Clear() { Wet = White = Rainbow = 0f; sinceRain = 1e6f; }
    }
}
