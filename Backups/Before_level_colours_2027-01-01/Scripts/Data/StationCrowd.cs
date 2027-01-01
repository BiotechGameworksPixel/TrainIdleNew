using System;
using System.Collections.Generic;
using UnityEngine;

namespace TrainIdle.Data
{
    /// <summary>A wagon the crowd gets on and off. <see cref="Rect"/> in train space (x = 0 is the nose, y = 0 the rail).</summary>
    public struct CrowdCar
    {
        public Rect Rect;
        public bool Cargo;
    }

    /// <summary>
    /// Who gets on and off during one stop, and when. Every position follows from how far the stop is, so the crowd is right
    /// after switching lines in the middle of a stop, and everybody runs when the horn makes the stop go faster.
    /// </summary>
    public sealed class StationCrowd
    {
        public struct Walker
        {
            public CrowdPerson Look;
            /// <summary>Where the door is and where they come into view or leave it (train space).</summary>
            public float Door, Away;
            public float Feet;
            /// <summary>Seconds of the stop.</summary>
            public double From, To;
            public bool GetsOff;
        }

        public struct Pose
        {
            public float X;
            /// <summary>0 = at the door .. 1 = far end of the walk.</summary>
            public float FromDoor;
            /// <summary>Strip pixels walked so far.</summary>
            public float Walked;
            public bool FacesLeft;
        }

        private readonly List<Walker> walkers = new List<Walker>();
        public IReadOnlyList<Walker> Walkers => walkers;

        public void Clear() => walkers.Clear();

        /// <param name="total">Seconds of the whole stop.</param>
        /// <param name="unload">Until then they get off, afterwards on.</param>
        /// <param name="quiet">Seconds at both ends in which the doors are shut.</param>
        /// <param name="getsOn">False = only getting off (the train goes on empty).</param>
        /// <param name="passengers">Share of the usual passengers who come (bored ones stay away).</param>
        public void Plan(StationCrowdDef def, IReadOnlyList<CrowdCar> cars, double total, double unload, double quiet, bool getsOn, float passengers, int seed)
        {
            walkers.Clear();
            if (def == null || cars == null || total <= 0d) return;
            System.Random rng = new System.Random(seed);
            double end = total - quiet;
            foreach (CrowdCar car in cars)
            {
                List<CrowdPerson> who = car.Cargo ? def.porters : def.passengers;
                int count = car.Cargo ? def.perCargoWagon : Mathf.RoundToInt(def.perPassengerWagon * Mathf.Clamp01(passengers));
                if (unload > 0d) Add(def, who, car, count, quiet, Math.Min(unload, end), true, rng);
                if (getsOn) Add(def, who, car, count, Math.Max(unload, quiet), end, false, rng);
            }
            walkers.Sort((a, b) => a.Feet.CompareTo(b.Feet)); // the ones in front are drawn last
        }

        private void Add(StationCrowdDef def, List<CrowdPerson> who, CrowdCar car, int count, double from, double to, bool off, System.Random rng)
        {
            double window = to - from;
            if (window <= 0.05d) return;
            for (int i = 0; i < count; i++)
            {
                CrowdPerson look = Pick(who, rng);
                if (look == null) return;
                float at = car.Cargo || def.passengerDoors == null || def.passengerDoors.Count == 0 ? 0.5f : def.passengerDoors[rng.Next(def.passengerDoors.Count)];
                float distance = Mathf.Max(1f, Mathf.Lerp(def.walkDistance.x, def.walkDistance.y, (float)rng.NextDouble()));
                float door = car.Rect.xMin + car.Rect.width * at;
                double walk = Math.Min(distance / def.walkSpeed, window * 0.75d); // short stops: they are quicker
                double start = from + (window - walk) * (count > 1 ? (i + rng.NextDouble() * 0.6d) / (count - 0.4d) : rng.NextDouble());
                walkers.Add(new Walker
                {
                    Look = look, Door = door, Away = door + (rng.Next(2) == 0 ? -distance : distance),
                    Feet = Mathf.Round(Mathf.Lerp(def.feetBelowRail.x, def.feetBelowRail.y, (float)rng.NextDouble())),
                    From = start, To = start + walk, GetsOff = off
                });
            }
        }

        private static CrowdPerson Pick(List<CrowdPerson> who, System.Random rng)
        {
            float sum = 0f;
            if (who != null) foreach (CrowdPerson p in who) if (p != null && p.IsSet) sum += p.weight;
            if (sum <= 0f) return null;
            float at = (float)rng.NextDouble() * sum;
            CrowdPerson last = null;
            foreach (CrowdPerson p in who)
            {
                if (p == null || !p.IsSet || p.weight <= 0f) continue;
                last = p;
                if ((at -= p.weight) <= 0f) break;
            }
            return last;
        }

        /// <summary>Where somebody is after this many seconds of the stop; false when they aren't to be seen.</summary>
        public static bool TryPlace(in Walker w, double done, out Pose pose)
        {
            pose = default;
            if (done < w.From || done >= w.To) return false;
            float t = (float)((done - w.From) / (w.To - w.From));
            pose.FromDoor = w.GetsOff ? t : 1f - t;
            pose.X = Mathf.Lerp(w.Door, w.Away, pose.FromDoor);
            pose.Walked = Mathf.Abs(w.Away - w.Door) * t;
            pose.FacesLeft = w.Away < w.Door == w.GetsOff;
            return true;
        }
    }
}
