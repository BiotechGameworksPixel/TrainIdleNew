using System;
using System.Collections.Generic;
using TrainIdle.Data;

namespace TrainIdle.Game
{
    /// <summary>Changes to every train that run out (<see cref="OccurrenceManager"/>). Its clock is the trains' own.</summary>
    public interface ITemporaryEffects
    {
        /// <summary>Seconds until one of them runs out; infinite without any.</summary>
        double SecondsToNextEnd { get; }
        /// <summary>The lasting effects (build ranks) with the temporary ones added.</summary>
        IReadOnlyList<BuildEffect> With(IReadOnlyList<BuildEffect> lasting);
        void Advance(double seconds);
    }

    /// <summary>
    /// Temporary effects. <see cref="Simulate"/> cuts its step where one runs out, so a big step (time away) gives the same
    /// result as many small ones.
    /// </summary>
    public sealed partial class FleetManager
    {
        private ITemporaryEffects temporary;

        public void SetTemporaryEffects(ITemporaryEffects effects) => temporary = effects;

        /// <summary>Build ranks and whatever is going on right now.</summary>
        private IReadOnlyList<BuildEffect> CurrentEffects
        {
            get
            {
                IReadOnlyList<BuildEffect> lasting = techTree?.FleetEffects;
                return temporary != null ? temporary.With(lasting) : lasting;
            }
        }

        public void Simulate(double deltaSeconds)
        {
            double left = deltaSeconds;
            while (left > 1e-9)
            {
                double end = temporary != null ? temporary.SecondsToNextEnd : double.PositiveInfinity;
                double step = Math.Min(left, end);
                for (int i = 0; i < trains.Count; i++) SimulateTrain(trains[i], step, deltaSeconds > 1d);
                if (temporary != null)
                {
                    if (end <= step) ChangeAllTrains(() => temporary.Advance(step));
                    else temporary.Advance(step);
                }
                left -= step;
            }
        }

        /// <summary>Does something that may change the speed of every train; trains under way stay where they are.</summary>
        public void ChangeAllTrains(Action change)
        {
            double[] positions = new double[trains.Count];
            for (int i = 0; i < positions.Length; i++) positions[i] = CaptureCurrentSegmentPosition(trains[i]);
            change();
            for (int i = 0; i < positions.Length && i < trains.Count; i++)
                if (!trains[i].docked) ResyncSegmentForNewSpeed(trains[i], positions[i]);
            TrainIdle.Core.EventBus.Publish(new FleetChanged(0));
        }

        /// <summary>Repairs or wears every train by a share of its condition range (never below the locomotive's floor).</summary>
        public void ChangeCondition(float by)
        {
            foreach (TrainState t in trains)
                t.condition = by >= 0f ? Math.Min(1d, t.condition + by)
                    : Math.Max(Math.Min(t.condition, GetConditionFloor(t)), t.condition + by);
        }

        /// <summary>Money per minute of all lines together.</summary>
        public TrainIdle.Core.BigNumber EstimateFleetIncomePerMinute()
        {
            TrainIdle.Core.BigNumber sum = TrainIdle.Core.BigNumber.Zero;
            foreach (TrainState t in trains) sum += EstimateIncomePerMinute(t);
            return sum;
        }
    }
}
