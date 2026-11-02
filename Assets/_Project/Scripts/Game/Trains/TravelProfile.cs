using System;

namespace TrainIdle.Game
{
    /// <summary>
    /// Analytic accelerate → cruise → brake motion over one track segment. Because position is a pure
    /// function of time, any simulation step size (60 fps or a 72 s offline step) gives identical results.
    /// Acceleration and braking use the same rate.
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
            AccelTime = PeakSpeed / Acceleration;
            AccelDistance = PeakSpeed * PeakSpeed / (2d * Acceleration);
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

        public double SpeedAt(double t)
        {
            if (TotalTime <= 0d || t <= 0d || t >= TotalTime) return 0d;
            if (t < AccelTime) return Acceleration * t;
            if (t < AccelTime + CruiseTime) return PeakSpeed;
            return Acceleration * (TotalTime - t);
        }
    }
}
