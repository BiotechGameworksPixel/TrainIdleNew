using System;

namespace TrainIdle.Game
{
    /// <summary>
    /// Converts between a track's length and how long a train takes on it, using the same accelerate → cruise → brake
    /// motion as <see cref="TravelProfile"/> (exact inverse). Used by the Map Maker so road times can be typed in seconds.
    /// </summary>
    public static class TravelTime
    {
        /// <summary>Braking rate for a top speed and acceleration, given GameBalance.arrivalBrakeSeconds (0 = same as accelerating).</summary>
        public static double Deceleration(double maxSpeed, double acceleration, double brakeSeconds)
        {
            if (brakeSeconds <= 0d || maxSpeed <= 0d) return acceleration;
            return Math.Min(acceleration > 0d ? acceleration : double.PositiveInfinity, maxSpeed / brakeSeconds);
        }

        /// <summary>Seconds to cover <paramref name="distance"/> at <paramref name="maxSpeed"/> / <paramref name="acceleration"/>.</summary>
        public static double SecondsFor(double distance, double maxSpeed, double acceleration) =>
            new TravelProfile(distance, maxSpeed, acceleration).TotalTime;

        public static double SecondsFor(double distance, double maxSpeed, double acceleration, double deceleration) =>
            new TravelProfile(distance, maxSpeed, acceleration, deceleration).TotalTime;

        /// <summary>Length that takes exactly <paramref name="seconds"/>.</summary>
        public static double DistanceFor(double seconds, double maxSpeed, double acceleration) =>
            DistanceFor(seconds, maxSpeed, acceleration, acceleration);

        public static double DistanceFor(double seconds, double maxSpeed, double acceleration, double deceleration)
        {
            if (seconds <= 0d) return 0d;
            maxSpeed = Math.Max(1e-6, maxSpeed);
            double ia = acceleration > 0d && !double.IsInfinity(acceleration) ? 1d / acceleration : 0d;
            double id = deceleration > 0d && !double.IsInfinity(deceleration) ? 1d / deceleration : ia;
            double ramps = ia + id;
            if (ramps <= 0d) return maxSpeed * seconds;
            double fullRamp = maxSpeed * ramps; // time to reach top speed and brake again
            if (seconds >= fullRamp) return maxSpeed * seconds - maxSpeed * maxSpeed * ramps * 0.5d;
            return seconds * seconds / (2d * ramps); // never reaches top speed
        }
    }
}
