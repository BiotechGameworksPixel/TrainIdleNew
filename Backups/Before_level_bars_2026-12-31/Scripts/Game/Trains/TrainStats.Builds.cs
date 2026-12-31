using System;
using System.Collections.Generic;
using TrainIdle.Data;
using UnityEngine;

namespace TrainIdle.Game
{
    /// <summary>What build paths and standing orders need to know about a train: which kinds of wagon carry its load.</summary>
    public partial struct TrainStats
    {
        private static readonly int KindCount = Enum.GetValues(typeof(WagonKind)).Length;

        /// <summary>Multiplier on every fare from build ranks and upgrades (1 = none).</summary>
        public float PassengerPay;
        /// <summary>Multiplier on all freight money from build ranks and upgrades (1 = none).</summary>
        public float CargoPay;
        /// <summary>Multiplier on what towns add for their standing orders (1 = the usual).</summary>
        public float ServicePay;

        private float[] seatShares, cargoShares;
        private int[] wagonCounts;
        /// <summary>What each further Dining Salon counts, compared with the one before (GameBalance ▸ Further Salon Factor).</summary>
        private float repeatFactor;

        /// <summary>Share of the seats / the freight room in wagons that provide this service, 0..1.</summary>
        public float ServiceShare(TownServiceInfo info)
        {
            float[] shares = info == null ? null : info.passengers ? seatShares : cargoShares;
            if (shares == null) return 0f;
            float share = Share(shares, info.kinds);
            foreach (WagonKind k in info.perWagonKinds)
            {
                float part = info.sharePerWagon;
                for (int i = 0; i < wagonCounts[(int)k]; i++) { share += part; part *= repeatFactor; }
            }
            return Mathf.Clamp01(share);
        }

        private static float Share(float[] shares, List<WagonKind> kinds)
        {
            float sum = 0f;
            foreach (WagonKind k in kinds) sum += shares[(int)k];
            return sum;
        }

        /// <summary>Ranks that change the train itself. Pay is worked out later, when the load is known.</summary>
        private static void AddBuild(ModifierTotals mods, IReadOnlyList<BuildEffect> build, LocomotiveRole role)
        {
            if (build == null) return;
            foreach (BuildEffect e in build)
                if (e.AppliesTo(role) && !ForSomeWagons(e)) mods.Add(e.Modifier);
        }

        private static bool ForSomeWagons(BuildEffect e) => e.stat == StatType.PassengerPay || e.stat == StatType.CargoPay ||
            (e.stat == StatType.ServicePay && e.kinds != null && e.kinds.Count > 0);

        private void SetBuildPay(ModifierTotals mods, IReadOnlyList<BuildEffect> build, LocomotiveRole role,
            float[] seats, float[] cargo, int[] wagons, float allSeats, float allCargo)
        {
            for (int i = 0; i < seats.Length; i++)
            {
                seats[i] = allSeats > 0f ? seats[i] / allSeats : 0f;
                cargo[i] = allCargo > 0f ? cargo[i] / allCargo : 0f;
            }
            seatShares = seats; cargoShares = cargo; wagonCounts = wagons;

            PassengerPay = Mathf.Max(0f, mods.Apply(StatType.PassengerPay, 1f));
            CargoPay = Mathf.Max(0f, mods.Apply(StatType.CargoPay, 1f));
            ServicePay = Mathf.Max(0f, mods.Apply(StatType.ServicePay, 1f));
            if (build == null) return;
            foreach (BuildEffect e in build)
            {
                if (e.stat == StatType.ServicePay && ForSomeWagons(e) && e.AppliesTo(role))
                {
                    ServicePay *= 1f + (e.value - 1f) * Mathf.Clamp01(Share(seats, e.kinds) + Share(cargo, e.kinds));
                    continue;
                }
                bool fares = e.stat == StatType.PassengerPay;
                if ((!fares && e.stat != StatType.CargoPay) || !e.AppliesTo(role)) continue;
                float share = e.kinds == null || e.kinds.Count == 0 ? 1f : Mathf.Clamp01(Share(fares ? seats : cargo, e.kinds));
                float factor = 1f + (e.op == ModifierOp.Multiply ? e.value - 1f : e.value) * share;
                if (fares) PassengerPay *= factor;
                else CargoPay *= factor;
            }
        }
    }
}
