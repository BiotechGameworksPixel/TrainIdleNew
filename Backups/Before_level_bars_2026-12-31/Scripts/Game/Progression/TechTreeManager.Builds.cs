using System;
using System.Collections.Generic;
using TrainIdle.Core;
using TrainIdle.Data;
using UnityEngine;

namespace TrainIdle.Game
{
    /// <summary>
    /// Build paths (docs/BUILDS.md): the main line of the tree gives build points, every rank of a path costs one. Ranks
    /// open that path's models and change the whole railway. Points and ranks follow from the researched slots, so older
    /// saves get their points for what they already have.
    /// </summary>
    public sealed partial class TechTreeManager
    {
        private List<BuildEffect> fleetEffects;

        /// <summary>All build points earned so far, spent or not.</summary>
        public int BuildPoints
        {
            get
            {
                int n = 0;
                foreach (TechTreeDef t in Trees)
                    foreach (TechSlot s in t.Slots)
                        if (s != null && s.grantsBuildPoints > 0 && IsSlotResearched(s.id)) n += s.grantsBuildPoints;
                return n;
            }
        }

        public int SpentBuildPoints
        {
            get
            {
                int n = 0;
                TechTreeDef tree = GetTree(TechTab.Builds);
                if (tree != null)
                    foreach (TechSlot s in tree.Slots)
                        if (s != null && s.kind == TechSlotKind.BuildRank && IsSlotResearched(s.id)) n++;
                return n;
            }
        }

        public int FreeBuildPoints => Math.Max(0, BuildPoints - SpentBuildPoints);

        /// <summary>How many ranks of this path (lane id on the Builds tab) are taken.</summary>
        public int GetPathRank(string pathId)
        {
            int n = 0;
            TechTreeDef tree = GetTree(TechTab.Builds);
            if (tree != null)
                foreach (TechSlot s in tree.Slots)
                    if (s != null && s.kind == TechSlotKind.BuildRank && s.laneId == pathId && IsSlotResearched(s.id)) n++;
            return n;
        }

        public string PathName(string pathId)
        {
            TechLane lane = GetTree(TechTab.Builds)?.FindLane(pathId);
            return lane != null ? lane.title : pathId;
        }

        /// <summary>The build path whose rank keeps this slot closed while everything else is met, or null.</summary>
        public string PathMissingFor(TechTreeDef tree, TechSlot slot)
        {
            if (slot == null || IsSlotResearched(slot.id)) return null;
            foreach (TechRequirement r in slot.requirements)
                if (r != null && r.type == TechRequirementType.PathRank && !IsRequirementMet(r)) return r.text;
            return null;
        }

        /// <summary>
        /// All points are spent, the last tier is open and no path is far enough for its locomotives: the player needs to
        /// take points back.
        /// </summary>
        public bool BuildIsSpreadTooThin
        {
            get
            {
                if (FreeBuildPoints > 0) return false;
                bool closed = false;
                foreach (TechTreeDef t in Trees)
                    foreach (TechSlot s in t.Slots)
                    {
                        if (s == null || !(s.item is LocomotiveDef) || s.tier <= HighestLocomotiveTier) continue;
                        TechEra era = t.EraOf(s.tier);
                        if (era != null && !string.IsNullOrEmpty(era.gateSlotId) && !IsSlotResearched(era.gateSlotId)) continue;
                        if (PathMissingFor(t, s) == null) return false; // there is a way on
                        closed = true;
                    }
                return closed;
            }
        }

        private int HighestLocomotiveTier
        {
            get
            {
                int best = 0;
                foreach (TechTreeDef t in Trees)
                    foreach (TechSlot s in t.Slots)
                        if (s != null && s.item is LocomotiveDef && IsSlotResearched(s.id)) best = Math.Max(best, s.tier);
                return best;
            }
        }

        /// <summary>"Grand Tour 3 · City Lines 1", or "" without a build.</summary>
        public string DescribeBuild()
        {
            TechTreeDef tree = GetTree(TechTab.Builds);
            if (tree == null) return "";
            List<(string name, int rank)> paths = new List<(string, int)>();
            foreach (TechLane l in tree.Lanes)
            {
                int rank = l != null ? GetPathRank(l.id) : 0;
                if (rank > 0) paths.Add((l.title, rank));
            }
            paths.Sort((a, b) => b.rank.CompareTo(a.rank));
            return string.Join(" · ", paths.ConvertAll(p => $"{p.name} {p.rank}"));
        }

        /// <summary>What the taken ranks do to every train.</summary>
        public IReadOnlyList<BuildEffect> FleetEffects
        {
            get
            {
                if (fleetEffects != null) return fleetEffects;
                fleetEffects = new List<BuildEffect>();
                TechTreeDef tree = GetTree(TechTab.Builds);
                if (tree != null)
                    foreach (TechSlot s in tree.Slots)
                        if (s != null && s.kind == TechSlotKind.BuildRank && s.fleetEffects != null && IsSlotResearched(s.id))
                            foreach (BuildEffect e in s.fleetEffects)
                                if (e != null) fleetEffects.Add(e);
                return fleetEffects;
            }
        }

        /// <summary>Taking all points back costs this many minutes of the whole railway's income.</summary>
        public BigNumber BuildResetPrice
        {
            get
            {
                BigNumber perMinute = BigNumber.Zero;
                if (fleet != null)
                    foreach (TrainState t in fleet.Trains) perMinute += fleet.EstimateIncomePerMinute(t);
                return perMinute * new BigNumber(balance != null ? Math.Max(0f, balance.buildResetMinutes) : 30d);
            }
        }

        /// <summary>
        /// Gives every spent point back. Researched models stay researched and trains keep running; models of a path that
        /// aren't researched yet need its ranks again.
        /// </summary>
        public bool TryResetBuild(out string message)
        {
            if (SpentBuildPoints <= 0) { message = "No build points spent yet."; return false; }
            BigNumber price = BuildResetPrice;
            if (wallet != null && !price.IsZero && !wallet.TrySpend(price)) { message = $"Need ${price}."; return false; }
            foreach (TechSlot s in GetTree(TechTab.Builds).Slots)
                if (s != null && s.kind == TechSlotKind.BuildRank) researchedSlots.Remove(s.id);
            fleetEffects = null;
            message = $"{FreeBuildPoints} build points to spend again.";
            EventBus.Publish(new ResearchChanged(BuildResetId, false, "Build"));
            EventBus.Publish(new FleetChanged(0));
            return true;
        }

        public const string BuildResetId = "build_reset";

        /// <summary>"+10% Fares (Sleeper, Luxury)", one line per effect.</summary>
        public static string DescribeBuildEffects(IReadOnlyList<BuildEffect> effects)
        {
            if (effects == null) return "";
            List<string> lines = new List<string>();
            foreach (BuildEffect e in effects)
            {
                if (e == null) continue;
                string text = DescribeEffects(new[] { e.Modifier });
                List<string> who = new List<string>();
                if (e.roles != null) foreach (LocomotiveRole r in e.roles) who.Add(Spaced(r.ToString()));
                if (e.kinds != null) foreach (WagonKind k in e.kinds) who.Add(Spaced(k.ToString()));
                lines.Add(who.Count > 0 ? $"{text}: {string.Join(", ", who)}" : $"{text}: all trains");
            }
            return string.Join("\n", lines);
        }

        private static string Spaced(string camel) => System.Text.RegularExpressions.Regex.Replace(camel, "(?<=[a-z])(?=[A-Z])", " ");
    }
}
