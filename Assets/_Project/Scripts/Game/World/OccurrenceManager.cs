using System;
using System.Collections.Generic;
using TrainIdle.Core;
using TrainIdle.Data;
using UnityEngine;

namespace TrainIdle.Game
{
    /// <summary>A decision came up and waits for the player.</summary>
    public readonly struct OccurrenceAppeared
    {
        public readonly OccurrenceDef Definition;
        public OccurrenceAppeared(OccurrenceDef definition) { Definition = definition; }
    }

    /// <summary>The player decided.</summary>
    public readonly struct OccurrenceAnswered
    {
        public readonly OccurrenceDef Definition;
        public OccurrenceAnswered(OccurrenceDef definition) { Definition = definition; }
    }

    /// <summary>The effects of an answer ran out.</summary>
    public readonly struct OccurrenceEnded
    {
        public readonly OccurrenceDef Definition;
        public OccurrenceEnded(OccurrenceDef definition) { Definition = definition; }
    }

    /// <summary>An answer whose effects are still going on.</summary>
    public sealed class ActiveOccurrence
    {
        public OccurrenceDef Definition { get; internal set; }
        public int ChoiceIndex { get; internal set; }
        public double SecondsLeft { get; internal set; }
        public double TotalSeconds { get; internal set; }
        public OccurrenceChoice Choice => Definition.Choices[ChoiceIndex];
    }

    /// <summary>
    /// Random occurrences: now and then a decision with two answers comes up (<see cref="OccurrenceDef"/>). It waits as long
    /// as the player likes, the trains go on meanwhile and no second one comes; only an answer has any effect, so nobody is
    /// punished for not looking. The effects run on the trains' clock, live and while away (<see cref="ITemporaryEffects"/>);
    /// new decisions only come up while the game is open. Numbers: Data/OccurrenceSettings.asset.
    /// </summary>
    public sealed class OccurrenceManager : ISimulated, ISaveable, ITemporaryEffects
    {
        [Serializable]
        private struct ActiveSave
        {
            public string id;
            public int choice;
            public double left;
        }

        [Serializable]
        private class Snapshot
        {
            public string waiting = "";
            public double toNext;
            public List<ActiveSave> active = new List<ActiveSave>();
            public List<string> recent = new List<string>();
        }

        /// <summary>Longer steps than this are time away.</summary>
        private const double LongestLiveStep = 2d;

        private readonly DefinitionDatabase definitions;
        private readonly GameBalance balance;
        private readonly OccurrenceSettingsDef settings;
        private readonly Wallet wallet;
        private readonly InventoryManager inventory;
        private readonly FleetManager fleet;
        private readonly System.Random rng;
        private readonly List<ActiveOccurrence> active = new List<ActiveOccurrence>();
        private readonly List<string> recent = new List<string>();
        private Func<int> managerLevel;

        private IReadOnlyList<BuildEffect> combinedFrom;
        private List<BuildEffect> combined;

        public OccurrenceManager(DefinitionDatabase definitions, GameBalance balance, Wallet wallet, InventoryManager inventory,
            FleetManager fleet, int? seed = null)
        {
            this.definitions = definitions;
            this.balance = balance;
            this.wallet = wallet ?? throw new ArgumentNullException(nameof(wallet));
            this.inventory = inventory;
            this.fleet = fleet ?? throw new ArgumentNullException(nameof(fleet));
            settings = balance != null ? balance.occurrences : null;
            rng = seed.HasValue ? new System.Random(seed.Value) : new System.Random();
            SecondsToNext = settings != null ? settings.firstAfterMinutes * 60d : 0d;
        }

        public void SetManagerLevelLookup(Func<int> level) => managerLevel = level;

        /// <summary>The decision that waits for an answer (null = none).</summary>
        public OccurrenceDef Waiting { get; private set; }
        /// <summary>Seconds of open game until the next decision comes up.</summary>
        public double SecondsToNext { get; private set; }
        public IReadOnlyList<ActiveOccurrence> Active => active;
        public OccurrenceSettingsDef Settings => settings;

        // ------------------------------------------------------------------ Coming up

        public void Simulate(double deltaSeconds)
        {
            if (settings == null || Waiting != null || deltaSeconds <= 0d || deltaSeconds >= LongestLiveStep || !AnyLine()) return;
            SecondsToNext -= deltaSeconds;
            if (SecondsToNext > 0d) return;
            SecondsToNext = NextPause();
            OccurrenceDef next = Pick();
            if (next != null) Show(next);
        }

        /// <summary>Brings a decision up now (also the F1 menu).</summary>
        public void Show(OccurrenceDef occurrence)
        {
            if (occurrence == null || occurrence.Choices.Count == 0) return;
            Waiting = occurrence;
            EventBus.Publish(new OccurrenceAppeared(occurrence));
        }

        private double NextPause()
        {
            double min = Math.Max(0.1f, settings.minMinutes), max = Math.Max(min, settings.maxMinutes);
            return 60d * (min + (max - min) * rng.NextDouble());
        }

        private bool AnyLine()
        {
            foreach (TrainState t in fleet.Trains) if (FleetManager.HasLine(t)) return true;
            return false;
        }

        /// <summary>Can it come up in this game now?</summary>
        public bool Fits(OccurrenceDef o)
        {
            if (o == null || o.Weight <= 0f || o.Choices.Count == 0) return false;
            if (managerLevel != null && managerLevel() < o.FromManagerLevel) return false;
            if (fleet.Trains.Count < o.FromLines) return false;
            foreach (ActiveOccurrence a in active) if (a.Definition == o) return false;
            if (o.NeedsWagons.Count == 0) return true;
            foreach (TrainState t in fleet.Trains)
                foreach (WagonDef w in fleet.GetWagonDefs(t))
                    if (w != null && Contains(o.NeedsWagons, w.Kind)) return true;
            return false;
        }

        private static bool Contains(IReadOnlyList<WagonKind> kinds, WagonKind kind)
        {
            for (int i = 0; i < kinds.Count; i++) if (kinds[i] == kind) return true;
            return false;
        }

        /// <summary>First the kind (the mix), then one of that kind that wasn't there lately.</summary>
        public OccurrenceDef Pick()
        {
            if (definitions == null || settings == null) return null;
            List<OccurrenceDef> pool = new List<OccurrenceDef>();
            foreach (OccurrenceDef o in definitions.All<OccurrenceDef>())
                if (Fits(o) && !recent.Contains(o.Id)) pool.Add(o);
            if (pool.Count == 0)
                foreach (OccurrenceDef o in definitions.All<OccurrenceDef>())
                    if (Fits(o)) pool.Add(o); // few of them: better one again than none
            if (pool.Count == 0) return null;

            List<OccurrenceKind> kinds = new List<OccurrenceKind>();
            foreach (OccurrenceDef o in pool) if (!kinds.Contains(o.Kind)) kinds.Add(o.Kind);
            OccurrenceKind kind = Roll(kinds, k => settings.ShareOf(k));
            return Roll(pool.FindAll(o => o.Kind == kind), o => o.Weight);
        }

        private T Roll<T>(List<T> list, Func<T, float> weight)
        {
            double sum = 0d;
            foreach (T t in list) sum += weight(t);
            double roll = rng.NextDouble() * sum;
            foreach (T t in list)
            {
                roll -= weight(t);
                if (roll < 0d) return t;
            }
            return list[list.Count - 1];
        }

        // ------------------------------------------------------------------ Answering

        /// <summary>Money an answer pays right away (below zero = its price).</summary>
        public BigNumber GetMoney(OccurrenceChoice c) =>
            c.moneyMinutes == 0f ? BigNumber.Zero : fleet.EstimateFleetIncomePerMinute() * new BigNumber(c.moneyMinutes);

        /// <summary>Upgrade materials an answer brings right away.</summary>
        public long GetMaterials(OccurrenceChoice c)
        {
            if (c.materialMinutes <= 0f) return 0L;
            int running = 0;
            foreach (TrainState t in fleet.Trains) if (FleetManager.HasLine(t)) running++;
            double perRoll = balance != null ? Math.Max(10d, balance.salvageTravelSecondsPerRoll) : 60d;
            return Math.Max(1L, (long)Math.Round(c.materialMinutes * 60d * Math.Max(1, running) / perRoll));
        }

        public bool CanChoose(int index)
        {
            if (Waiting == null || index < 0 || index >= Waiting.Choices.Count) return false;
            BigNumber money = GetMoney(Waiting.Choices[index]);
            return !money.IsNegative || wallet.CanAfford(-money);
        }

        public bool TryChoose(int index, out string message)
        {
            if (Waiting == null || index < 0 || index >= Waiting.Choices.Count) { message = "Nothing to decide right now."; return false; }
            OccurrenceDef def = Waiting;
            OccurrenceChoice c = def.Choices[index];
            BigNumber money = GetMoney(c);
            if (money.IsNegative && !wallet.TrySpend(-money)) { message = $"Need ${-money}."; return false; }
            if (!money.IsNegative) wallet.Add(money);
            GiveMaterials(GetMaterials(c));

            Waiting = null;
            if (settings != null)
            {
                SecondsToNext = NextPause();
                recent.Add(def.Id);
                while (recent.Count > settings.noRepeat) recent.RemoveAt(0);
            }
            fleet.ChangeAllTrains(() =>
            {
                if (c.HasLasting)
                {
                    double seconds = c.minutes * 60d;
                    active.RemoveAll(a => a.Definition == def); // again from the start, never twice at once
                    active.Add(new ActiveOccurrence { Definition = def, ChoiceIndex = index, SecondsLeft = seconds, TotalSeconds = seconds });
                    combined = null;
                }
                if (c.condition != 0f) fleet.ChangeCondition(c.condition);
            });
            message = c.result;
            EventBus.Publish(new OccurrenceAnswered(def));
            return true;
        }

        private void GiveMaterials(long amount)
        {
            if (amount <= 0L || inventory == null || definitions == null) return;
            List<ResourceDef> kinds = new List<ResourceDef>();
            foreach (ResourceDef r in definitions.All<ResourceDef>())
                if (r != null && r.Category == ResourceCategory.UpgradeMaterial) kinds.Add(r);
            for (int i = 0; i < kinds.Count; i++)
            {
                long part = amount / kinds.Count + (i < amount % kinds.Count ? 1L : 0L);
                if (part > 0L) inventory.Add(kinds[i], part, countAsGathered: true);
            }
        }

        // ------------------------------------------------------------------ Effects

        public double SecondsToNextEnd
        {
            get
            {
                double first = double.PositiveInfinity;
                foreach (ActiveOccurrence a in active) first = Math.Min(first, a.SecondsLeft);
                return first;
            }
        }

        public void Advance(double seconds)
        {
            if (seconds <= 0d || active.Count == 0) return;
            for (int i = active.Count - 1; i >= 0; i--)
            {
                ActiveOccurrence a = active[i];
                a.SecondsLeft -= seconds;
                if (a.SecondsLeft > 1e-6) continue;
                active.RemoveAt(i);
                combined = null;
                EventBus.Publish(new OccurrenceEnded(a.Definition));
            }
        }

        public IReadOnlyList<BuildEffect> With(IReadOnlyList<BuildEffect> lasting)
        {
            if (active.Count == 0) return lasting;
            if (combined != null && ReferenceEquals(combinedFrom, lasting)) return combined;
            combinedFrom = lasting;
            combined = lasting != null ? new List<BuildEffect>(lasting) : new List<BuildEffect>();
            foreach (ActiveOccurrence a in active)
                foreach (BuildEffect e in a.Choice.effects)
                    if (e != null && OccurrenceDef.Allowed(e.stat)) combined.Add(e);
            return combined;
        }

        // ------------------------------------------------------------------ Saving

        public string SaveKey => "occurrences";

        public string Capture()
        {
            Snapshot s = new Snapshot { waiting = Waiting != null ? Waiting.Id : "", toNext = SecondsToNext };
            foreach (ActiveOccurrence a in active) s.active.Add(new ActiveSave { id = a.Definition.Id, choice = a.ChoiceIndex, left = a.SecondsLeft });
            s.recent.AddRange(recent);
            return JsonUtility.ToJson(s);
        }

        /// <summary>What an answer does is read from the asset, not the save; occurrences that no longer exist are dropped.</summary>
        public void Restore(string json)
        {
            active.Clear();
            recent.Clear();
            combined = null;
            Waiting = null;
            Snapshot s = string.IsNullOrEmpty(json) ? null : JsonUtility.FromJson<Snapshot>(json);
            if (s == null) return;
            if (settings != null) SecondsToNext = Math.Clamp(s.toNext, 0d, 60d * Math.Max(settings.firstAfterMinutes, settings.maxMinutes));
            if (definitions == null) return;
            if (!string.IsNullOrEmpty(s.waiting) && definitions.TryGet(s.waiting, out OccurrenceDef waits) && waits.Choices.Count > 0) Waiting = waits;
            if (s.recent != null) recent.AddRange(s.recent);
            if (s.active == null) return;
            foreach (ActiveSave a in s.active)
            {
                if (!definitions.TryGet(a.id, out OccurrenceDef def) || a.choice < 0 || a.choice >= def.Choices.Count || !(a.left > 0d)) continue;
                double total = def.Choices[a.choice].minutes * 60d;
                if (total <= 0d || !def.Choices[a.choice].HasLasting) continue;
                active.Add(new ActiveOccurrence { Definition = def, ChoiceIndex = a.choice, TotalSeconds = total, SecondsLeft = Math.Min(a.left, total) });
            }
        }
    }
}
