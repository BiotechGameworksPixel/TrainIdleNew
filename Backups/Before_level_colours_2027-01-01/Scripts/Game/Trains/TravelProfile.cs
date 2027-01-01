using System;

namespace TrainIdle.Game
{
    /// <summary>
    /// Analytic accelerate → cruise → brake motion over one track segment. Because position and its
    /// inverse are pure functions of time/distance, any simulation step size (60 fps or a multi-hour
    /// offline step) gives identical results. Braking can be gentler than accelerating (trains ease into stations);
    /// with the 3-argument constructor both use the same rate.
    /// </summary>
    public readonly struct TravelProfile
    {
        public readonly double Distance;
        public readonly double PeakSpeed;
        public readonly double Acceleration;
        public readonly double Deceleration;
        public readonly double AccelTime;
        public readonly double AccelDistance;
        public readonly double CruiseTime;
        public readonly double BrakeTime;
        public readonly double BrakeDistance;
        public readonly double TotalTime;

        public TravelProfile(double distance, double maxSpeed, double acceleration)
            : this(distance, maxSpeed, acceleration, acceleration) { }

        public TravelProfile(double distance, double maxSpeed, double acceleration, double deceleration)
        {
            Distance = Math.Max(0d, distance);
            maxSpeed = Math.Max(1e-6, maxSpeed);
            Acceleration = acceleration > 0d ? acceleration : double.PositiveInfinity;
            Deceleration = deceleration > 0d ? deceleration : Acceleration;

            if (Distance <= 0d)
            {
                PeakSpeed = AccelTime = AccelDistance = CruiseTime = BrakeTime = BrakeDistance = TotalTime = 0d;
                return;
            }

            // Short segments never reach max speed: the peak where speeding up and braking meet.
            double inv = (double.IsInfinity(Acceleration) ? 0d : 1d / Acceleration) + (double.IsInfinity(Deceleration) ? 0d : 1d / Deceleration);
            double reachable = inv > 0d ? Math.Sqrt(2d * Distance / inv) : double.PositiveInfinity;
            PeakSpeed = Math.Min(maxSpeed, reachable);
            AccelTime = double.IsInfinity(Acceleration) ? 0d : PeakSpeed / Acceleration;
            AccelDistance = double.IsInfinity(Acceleration) ? 0d : PeakSpeed * PeakSpeed / (2d * Acceleration);
            BrakeTime = double.IsInfinity(Deceleration) ? 0d : PeakSpeed / Deceleration;
            BrakeDistance = double.IsInfinity(Deceleration) ? 0d : PeakSpeed * PeakSpeed / (2d * Deceleration);
            CruiseTime = Math.Max(0d, Distance - AccelDistance - BrakeDistance) / PeakSpeed;
            TotalTime = AccelTime + CruiseTime + BrakeTime;
        }

        public double PositionAt(double t)
        {
            if (TotalTime <= 0d) return Distance;
            if (t <= 0d) return 0d;
            if (t >= TotalTime) return Distance;

            if (t < AccelTime) return 0.5d * Acceleration * t * t;
            if (t < AccelTime + CruiseTime) return AccelDistance + PeakSpeed * (t - AccelTime);

            double remaining = TotalTime - t;
            return Distance - 0.5d * Deceleration * remaining * remaining;
        }

        /// <summary>Exact inverse of <see cref="PositionAt"/>: elapsed segment time when position reaches <paramref name="pos"/>.</summary>
        public double TimeAtPosition(double pos)
        {
            if (TotalTime <= 0d || pos <= 0d) return 0d;
            if (pos >= Distance) return TotalTime;

            if (pos < AccelDistance && !double.IsInfinity(Acceleration))
                return Math.Sqrt(2d * pos / Acceleration);

            double cruiseEndPos = Distance - BrakeDistance;
            if (pos <= cruiseEndPos || double.IsInfinity(Deceleration))
                return AccelTime + (pos - AccelDistance) / PeakSpeed;

            double distLeft = Math.Max(0d, Distance - pos);
            return TotalTime - Math.Sqrt(2d * distLeft / Deceleration);
        }

        public double SpeedAt(double t)
        {
            if (TotalTime <= 0d || t <= 0d || t >= TotalTime) return 0d;
            if (t < AccelTime) return Acceleration * t;
            if (t < AccelTime + CruiseTime) return PeakSpeed;
            return Deceleration * (TotalTime - t);
        }
    }
}
