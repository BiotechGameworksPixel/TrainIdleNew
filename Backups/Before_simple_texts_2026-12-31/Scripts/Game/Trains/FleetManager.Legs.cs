using System;
using TrainIdle.Data;

namespace TrainIdle.Game
{
    /// <summary>Where a train is on the map: at a station, or between two that a track connects.</summary>
    public readonly struct TrainPlace
    {
        /// <summary>The station behind it (the one it stands at), and the one ahead. It may only pass through them.</summary>
        public readonly string From, To;
        /// <summary>It really stopped at / will stop at them.</summary>
        public readonly bool FromStop, ToStop;
        /// <summary>Length of the track it is on, and how far along it is.</summary>
        public readonly double Length, Position;

        public TrainPlace(string from, string to, bool fromStop, bool toStop, double length, double position)
        {
            From = from;
            To = to;
            FromStop = fromStop;
            ToStop = toStop;
            Length = length;
            Position = position;
        }

        public bool AtStation => From == To;
        /// <summary>0 at the station behind it, 1 at the one ahead.</summary>
        public float Progress => Length > 0d ? (float)Math.Clamp(Position / Length, 0d, 1d) : 0f;
    }

    /// <summary>
    /// A trip leads from one stop to the next. Stations a line only passes through (<see cref="RouteData.pass"/>) are part
    /// of the way: the train doesn't slow down there, nobody gets on or off, and it is paid for the whole distance at the
    /// next stop. Live, time away and the estimates all use these legs.
    /// </summary>
    public sealed partial class FleetManager
    {
        /// <summary>The whole trip under way, from the last stop to the next.</summary>
        public RailLeg GetCurrentLeg(TrainState train) =>
            train == null ? default : network.GetLeg(train.route, train.stopIndex, train.nextStopIndex);

        /// <summary>The track under the train (null at a station).</summary>
        public TrackDef GetCurrentTrack(TrainState train)
        {
            TrainPlace place = GetPlace(train);
            return place.AtStation ? null : network.FindTrack(place.From, place.To);
        }

        /// <summary>Between which stations the train is right now, counting the ones it passes through.</summary>
        public TrainPlace GetPlace(TrainState train)
        {
            StationDef here = GetCurrentStation(train);
            string id = here != null ? here.Id : null;
            if (train == null || train.docked || !GetCurrentLeg(train).Exists) return new TrainPlace(id, id, true, true, 0d, 0d);

            RouteData route = train.route;
            double left = CaptureCurrentSegmentPosition(train);
            for (int at = train.stopIndex; ;)
            {
                int next = route.Towards(at, train.nextStopIndex);
                double length = network.FindTrack(route.stops[at], route.stops[next]).Length;
                if (left < length || next == train.nextStopIndex)
                    return new TrainPlace(route.stops[at], route.stops[next], at == train.stopIndex, next == train.nextStopIndex, length, Math.Min(left, length));
                left -= length;
                at = next;
            }
        }
    }
}
