using System;
using TrainIdle.Core;
using TrainIdle.Data;

namespace TrainIdle.Game
{
    /// <summary>What a train does while it stands at a station.</summary>
    public enum StopPhase
    {
        /// <summary>On its way, or standing without anything to do.</summary>
        None,
        /// <summary>Passengers get off, freight is unloaded.</summary>
        Unloading,
        /// <summary>Passengers get on, freight is loaded.</summary>
        Loading,
        /// <summary>Everybody is aboard, but the locomotive still rests (end of the line).</summary>
        Resting,
    }

    /// <summary>What the horn did.</summary>
    public enum HornEffect
    {
        /// <summary>A noise on the open track.</summary>
        Sound,
        /// <summary>The stop under way goes faster now.</summary>
        Hurry,
        /// <summary>The town ahead is ready: the coming stop will go faster.</summary>
        Ahead,
        /// <summary>The train rests longer than it loads: a part of the rest that is left is gone.</summary>
        Resting,
    }

    public readonly struct HornBlown
    {
        public readonly int TrainId;
        public readonly HornEffect Effect;
        public HornBlown(int trainId, HornEffect effect) { TrainId = trainId; Effect = effect; }
    }

    /// <summary>
    /// Stops at stations: passengers get off and freight is unloaded, then the next ones get on. That takes time, longer for
    /// more wagons and shorter for faster trains, and a train that nobody watches just takes it. The horn makes the rest of
    /// a stop go several times faster. A locomotive's rest at the end of the line runs at the same time; the horn takes away
    /// a share of what is left of it, once per rest. All numbers: GameBalance ▸ Stops at stations and the horn.
    /// </summary>
    public sealed partial class FleetManager
    {
        // ------------------------------------------------------------------ How long

        /// <summary>Seconds a stop takes without the horn (and without a rest).</summary>
        /// <param name="unloads">Somebody or something gets off.</param>
        /// <param name="loads">Somebody or something gets on.</param>
        public double GetStopSeconds(TrainStats stats, bool unloads = true, bool loads = true)
        {
            double share = UnloadShare;
            return DockDuration * Math.Max(0f, stats.StopTime) + stats.LoadSeconds * ((unloads ? share : 0d) + (loads ? 1d - share : 0d));
        }

        private double UnloadShare => balance != null ? Math.Clamp(balance.unloadShare, 0f, 1f) : 0.45d;

        /// <summary>How many times faster a stop goes after the horn.</summary>
        public double HornHurry => balance != null ? Math.Max(1f, balance.hornHurry) : 5d;

        /// <summary>Share of the rest that is left which the horn takes away, 0..1.</summary>
        public double HornRestCut => balance != null ? Math.Clamp(balance.hornRestCut, 0f, 1f) : 0.5d;

        private bool CanShortenRest(TrainState train) => train.IsResting && !train.restHurried && HornRestCut > 0d;

        private double StopPace(TrainState train) => train.hurried ? HornHurry : 1d;

        private void BeginStop(TrainState train, TrainStats stats, bool unloads, bool loads)
        {
            train.dockTotal = train.dockRemaining = GetStopSeconds(stats, unloads, loads);
            // Half of the seconds in which nobody moves pass before the doors open, half after they close.
            train.dockUnload = unloads ? (loads ? DockDuration * 0.5d * Math.Max(0f, stats.StopTime) + stats.LoadSeconds * UnloadShare : train.dockTotal) : 0d;
        }

        /// <summary>F1 menu: the stop under way from the beginning, without the horn.</summary>
        public void RestartStop(TrainState train)
        {
            if (train == null || !train.docked) return;
            train.hurried = false;
            BeginStop(train, GetStats(train), !train.toStart, !train.toStart);
        }

        private static void EndStop(TrainState train)
        {
            train.dockRemaining = train.dockTotal = train.dockUnload = 0d;
            train.hurried = false;
        }

        // ------------------------------------------------------------------ Now

        /// <summary>Real seconds until everybody and everything is aboard, at the pace it goes now.</summary>
        public double GetLoadingSecondsLeft(TrainState train) => train == null || !train.docked ? 0d : train.dockRemaining / StopPace(train);

        /// <summary>Real seconds until a train at a station leaves: loading, or its rest if that takes longer.</summary>
        public double GetSecondsToDeparture(TrainState train) => train == null || !train.docked ? 0d : Math.Max(GetLoadingSecondsLeft(train), train.restRemaining);

        /// <summary>How far the stop is, 0..1.</summary>
        public static double GetStopProgress(TrainState train) =>
            train == null || !train.docked || train.dockTotal <= 0d ? 0d : Math.Clamp(1d - train.dockRemaining / train.dockTotal, 0d, 1d);

        public static StopPhase GetStopPhase(TrainState train)
        {
            if (train == null || !train.docked) return StopPhase.None;
            if (train.dockRemaining > 1e-9) return train.dockTotal - train.dockRemaining < train.dockUnload ? StopPhase.Unloading : StopPhase.Loading;
            return train.restRemaining > 0d ? StopPhase.Resting : StopPhase.None;
        }

        // ------------------------------------------------------------------ The horn

        /// <summary>What the horn would do now.</summary>
        public HornEffect GetHornEffect(TrainState train)
        {
            if (train == null || train.route == null || train.route.stops.Count < 2) return HornEffect.Sound;
            if (train.docked && train.restRemaining > 0d && train.restRemaining >= GetLoadingSecondsLeft(train))
                return CanShortenRest(train) ? HornEffect.Resting : HornEffect.Sound;
            if (train.hurried || HornHurry <= 1d) return HornEffect.Sound;
            if (train.docked) return train.dockRemaining > 1e-9 ? HornEffect.Hurry : HornEffect.Sound;
            double ahead = balance != null ? balance.hornAheadSeconds : 0d;
            return train.breakdownRemaining <= 0d && GetSecondsToNextStop(train) <= ahead ? HornEffect.Ahead : HornEffect.Sound;
        }

        /// <summary>
        /// Blows a train's horn. At a station the rest of the stop goes <see cref="HornHurry"/> times faster; shortly before
        /// one it counts for that stop. A rest under way loses <see cref="HornRestCut"/> of what is left. Once per stop and
        /// once per rest, more is only noise.
        /// </summary>
        public HornEffect BlowHorn(int trainId)
        {
            TrainState train = GetTrain(trainId);
            if (train == null) return HornEffect.Sound;
            HornEffect effect = GetHornEffect(train);
            if (effect != HornEffect.Sound && HornHurry > 1d) train.hurried = true; // at the end of the line they load meanwhile
            if ((effect == HornEffect.Hurry || effect == HornEffect.Resting) && CanShortenRest(train)) ShortenRest(train, HornRestCut);
            EventBus.Publish(new HornBlown(train.id, effect));
            return effect;
        }
    }
}
