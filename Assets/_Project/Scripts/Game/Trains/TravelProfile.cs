using System;

namespace TrainIdle.Game
{
    /// <summary>
    /// Analytic accelerate → cruise → brake motion over one track segment. Because position and its
    /// inverse are pure functions of time/distance, any simulation step size (60 fps or a multi-hour
    /// offline step) gives identical results. Acceleration and braking use the same rate.
    /// </summary>
    public readonly struct TravelProfile
    {
        public readonly double Distance;
        public readonly double PeakSpeed;
        public readonly double Acceleration;
        public readonly double AccelTime;
        public readonly double AccelDistance;
        public readonly double CruiseTime;
        public readonly double TotalTime;

        public TravelProfile(double distance, double maxSpeed, double acceleration)
        {
            Distance = Math.Max(0d, distance);
            maxSpeed = Math.Max(1e-6, maxSpeed);
            Acceleration = acceleration > 0d ? acceleration : double.PositiveInfinity;

            if (Distance <= 0d)
            {
                PeakSpeed = AccelTime = AccelDistance = CruiseTime = TotalTime = 0d;
                return;
            }

            // Short segments never reach max speed (triangular profile).
            PeakSpeed = Math.Min(maxSpeed, Math.Sqrt(Acceleration * Distance));
            AccelTime = double.IsInfinity(Acceleration) ? 0d : PeakSpeed / Acceleration;
            AccelDistance = double.IsInfinity(Acceleration) ? 0d : PeakSpeed * PeakSpeed / (2d * Acceleration);
            CruiseTime = Math.Max(0d, Distance - 2d * AccelDistance) / PeakSpeed;
            TotalTime = 2d * AccelTime + CruiseTime;
        }

        public double PositionAt(double t)
        {
            if (TotalTime <= 0d) return Distance;
            if (t <= 0d) return 0d;
            if (t >= TotalTime) return Distance;

            if (t < AccelTime) return 0.5d * Acceleration * t * t;
            if (t < AccelTime + CruiseTime) return AccelDistance + PeakSpeed * (t - AccelTime);

            double remaining = TotalTime - t;
            return Distance - 0.5d * Acceleration * remaining * remaining;
        }

        /// <summary>Exact inverse of <see cref="PositionAt"/>: elapsed segment time when position reaches <paramref name="pos"/>.</summary>
        public double TimeAtPosition(double pos)
        {
            if (TotalTime <= 0d || pos <= 0d) return 0d;
            if (pos >= Distance) return TotalTime;

            if (pos < AccelDistance && !double.IsInfinity(Acceleration))
                return Math.Sqrt(2d * pos / Acceleration);

            double cruiseEndPos = Distance - AccelDistance;
            if (pos <= cruiseEndPos || double.IsInfinity(Acceleration))
                return AccelTime + (pos - AccelDistance) / PeakSpeed;

            double distLeft = Math.Max(0d, Distance - pos);
            return TotalTime - Math.Sqrt(2d * distLeft / Acceleration);
        }

        public double SpeedAt(double t)
        {
            if (TotalTime <= 0d || t <= 0d || t >= TotalTime) return 0d;
            if (t < AccelTime) return Acceleration * t;
            if (t < AccelTime + CruiseTime) return PeakSpeed;
            return Acceleration * (TotalTime - t);
        }
    }
}
