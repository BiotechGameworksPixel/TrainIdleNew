using System;
using System.Collections.Generic;
using UnityEngine;

namespace TrainIdle.Data
{
    /// <summary>
    /// What a town is like (StationDef ▸ Town traits). A label plus a preset for the town's two sliders.
    /// Append only: saved by number.
    /// </summary>
    public enum TownTrait
    {
        None = 0,
        TradeHub = 1,       // bulk goods, rough handling is fine
        IndustrialTown = 2, // heavy cargo + workers riding cheap
        ArtisanTown = 3,    // delicate goods: careful handling pays
        CommuterTown = 4,   // lots of people, comfort hardly matters
        UpscaleCity = 5,    // few people, wants comfort (and careful cargo)
        Resort = 6,         // tourists: comfort, little freight
        FarmingVillage = 7, // harvest in bulk, few passengers
        MiningCamp = 8,     // ore in huge loads, rough crews
        Boomtown = 9,       // grows posh fast
    }

    /// <summary>A trait's name, description and slider preset.</summary>
    public readonly struct TownTraitInfo
    {
        public readonly string Name;
        public readonly string Description;
        /// <summary>Passenger knob: −1 = Comfort … +1 = Crowds.</summary>
        public readonly float PassengerLean;
        /// <summary>Cargo knob: −1 = Careful … +1 = Bulk.</summary>
        public readonly float CargoLean;
        public readonly float PassengerDemand;
        public readonly float CargoDemand;
        /// <summary>Knob movement towards Comfort per town level.</summary>
        public readonly float PoshPerLevel;

        public TownTraitInfo(string name, string description, float passengerLean, float cargoLean,
            float passengerDemand = 1f, float cargoDemand = 1f, float poshPerLevel = TownTraits.DefaultPoshPerLevel)
        {
            Name = name; Description = description;
            PassengerLean = passengerLean; CargoLean = cargoLean;
            PassengerDemand = passengerDemand; CargoDemand = cargoDemand; PoshPerLevel = poshPerLevel;
        }
    }

    /// <summary>
    /// Town characteristics as two sliders with the knob in the middle:
    /// Passengers  Comfort ◄──●──► Crowds   (parlors / sleepers pay ↔ coaches pay)
    /// Cargo       Careful ◄──●──► Bulk     (careful vans pay ↔ flatbeds / hoppers pay)
    /// plus how many travellers / how much freight the town has, and how fast it gets posher as it grows.
    /// </summary>
    public static class TownTraits
    {
        /// <summary>Per town level the passenger knob moves this far towards Comfort unless the town says otherwise.</summary>
        public const float DefaultPoshPerLevel = 0.03f;
        /// <summary>Care need in the middle of the cargo slider.</summary>
        public const float DefaultCareNeed = 0.5f;
        /// <summary>How strongly cargo Care counts: factor = 1 + careNeed × (care − 1) × CareSlope.</summary>
        public const float CareSlope = 0.5f;

        public static TownTraitInfo Get(TownTrait t)
        {
            switch (t)
            {
                case TownTrait.TradeHub:
                    return new TownTraitInfo("Trade hub", "Goods change hands here by the wagonload: pays well per tonne and doesn't mind rough handling.",
                        0f, 1f, 0.85f, 1f);
                case TownTrait.IndustrialTown:
                    return new TownTraitInfo("Industrial town", "Mills and works: heavy cargo pays well, and crowds of workers ride without caring about comfort.",
                        0.6f, 0.65f, 0.9f, 1f);
                case TownTrait.ArtisanTown:
                    return new TownTraitInfo("Artisan town", "Glass, clocks and fine goods: careful handling pays a lot, rough wagons break things.",
                        -0.1f, -1f);
                case TownTrait.CommuterTown:
                    return new TownTraitInfo("Commuter town", "Lots of people going to work: seats pay well, comfort hardly matters.",
                        1f, 0f, 1f, 0.8f);
                case TownTrait.UpscaleCity:
                    return new TownTraitInfo("Upscale city", "Wealthy travellers: fewer of them, but comfort pays a lot. Wants careful freight. Gets posher as it grows.",
                        -1f, -0.45f, 1f, 1.1f, 0.06f);
                case TownTrait.Resort:
                    return new TownTraitInfo("Resort", "Holidaymakers: comfort pays well, little freight (but handle the luggage with care).",
                        -0.7f, -0.65f, 1f, 0.7f);
                case TownTrait.FarmingVillage:
                    return new TownTraitInfo("Farming village", "Harvest goes out in bulk; few passengers and they don't expect much.",
                        0f, 0.4f, 0.7f, 1.05f);
                case TownTrait.MiningCamp:
                    return new TownTraitInfo("Mining camp", "Ore and stone in huge loads, nothing fragile; the few crews ride rough.",
                        0.5f, 1f, 0.45f, 1.06f);
                case TownTrait.Boomtown:
                    return new TownTraitInfo("Boomtown", "Growing fast: busy now, and every town level it wants more comfort.",
                        0f, 0f, 1.1f, 1.1f, 0.1f);
                default:
                    return new TownTraitInfo("—", "", 0f, 0f);
            }
        }

        public static string Name(TownTrait t) => Get(t).Name;

        /// <summary>Slider preset for a set of traits (averaged; the fastest posh rate wins). False when there are none.</summary>
        public static bool Preset(IReadOnlyList<TownTrait> traits, out float passengerLean, out float cargoLean,
            out float passengerDemand, out float cargoDemand, out float poshPerLevel)
        {
            passengerLean = cargoLean = 0f;
            passengerDemand = cargoDemand = 0f;
            poshPerLevel = 0f;
            int n = 0;
            if (traits != null)
                foreach (TownTrait t in traits)
                {
                    if (t == TownTrait.None) continue;
                    TownTraitInfo i = Get(t);
                    passengerLean += i.PassengerLean; cargoLean += i.CargoLean;
                    passengerDemand += i.PassengerDemand; cargoDemand += i.CargoDemand;
                    poshPerLevel = Mathf.Max(poshPerLevel, i.PoshPerLevel);
                    n++;
                }
            if (n == 0) { passengerDemand = cargoDemand = 1f; poshPerLevel = DefaultPoshPerLevel; return false; }
            passengerLean /= n; cargoLean /= n; passengerDemand /= n; cargoDemand /= n;
            return true;
        }

        /// <summary>
        /// Passenger slider → pay. Knob right (Crowds, +1): seats ×1.6, comfort ×0.4. Knob left (Comfort, −1): seats ×0.7,
        /// comfort ×1.9. Middle: both ×1. Then × demand.
        /// </summary>
        public static void PassengerPay(float lean, float demand, out float seatPay, out float comfortPay)
        {
            float l = Mathf.Clamp(lean, -1f, 1f);
            float d = Mathf.Max(0.05f, demand);
            seatPay = d * (l >= 0f ? 1f + 0.6f * l : 1f + 0.3f * l);
            comfortPay = d * (l >= 0f ? 1f - 0.6f * l : 1f - 0.9f * l);
        }

        /// <summary>
        /// Cargo slider → pay. Knob right (Bulk, +1): per tonne ×1.6, care doesn't matter. Knob left (Careful, −1): per
        /// tonne ×0.8, care matters a lot (need 2). Middle: ×1, need 0.5. Then × demand.
        /// </summary>
        public static void CargoPay(float lean, float demand, out float tonnePay, out float careNeed)
        {
            float l = Mathf.Clamp(lean, -1f, 1f);
            float d = Mathf.Max(0.05f, demand);
            tonnePay = d * (l >= 0f ? 1f + 0.6f * l : 1f + 0.2f * l);
            careNeed = l >= 0f ? DefaultCareNeed * (1f - l) : DefaultCareNeed - 1.5f * l;
        }

        /// <summary>Cargo pay factor for a train whose cargo wagons have average <paramref name="care"/> (1 = a plain boxcar).</summary>
        public static float CargoSuitability(float care, float tonnePay, float careNeed) =>
            Mathf.Max(0.05f, tonnePay) * Mathf.Max(0.2f, 1f + Mathf.Max(0f, careNeed) * (care - 1f) * CareSlope);

        /// <summary>Short "what this town wants" text from the knob positions.</summary>
        public static string Wants(float passengerLean, float cargoLean, float passengerDemand, float cargoDemand)
        {
            string p = passengerDemand < 0.6f ? "few passengers"
                : passengerLean >= 0.35f ? "lots of seats"
                : passengerLean <= -0.35f ? "comfort"
                : "any passengers";
            string c = cargoDemand < 0.75f && cargoLean > -0.35f ? "little cargo"
                : cargoLean >= 0.35f ? "bulk loads"
                : cargoLean <= -0.35f ? "careful cargo"
                : "any cargo";
            return $"{p}, {c}";
        }

        /// <summary>Text slider for logs and tooltips: "Comfort ─────●─── Crowds".</summary>
        public static string Bar(float lean, string left, string right, int width = 9)
        {
            int pos = Mathf.RoundToInt((Mathf.Clamp(lean, -1f, 1f) + 1f) * 0.5f * (width - 1));
            char[] c = new char[width];
            for (int i = 0; i < width; i++) c[i] = i == pos ? 'o' : '-';
            return $"{left} [{new string(c)}] {right}";
        }
    }

    /// <summary>Draws a -1..1 float as a slider with a word at each end (StationDef town sliders).</summary>
    [AttributeUsage(AttributeTargets.Field)]
    public sealed class LeanSliderAttribute : PropertyAttribute
    {
        public readonly string Left, Right;
        public LeanSliderAttribute(string left, string right) { Left = left; Right = right; }
    }
}
