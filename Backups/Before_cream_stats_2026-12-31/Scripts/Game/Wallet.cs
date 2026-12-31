using System;
using TrainIdle.Core;
using UnityEngine;

namespace TrainIdle.Game
{
    public readonly struct MoneyChanged
    {
        public readonly BigNumber Balance;
        public readonly BigNumber Delta;

        public MoneyChanged(BigNumber balance, BigNumber delta)
        {
            Balance = balance;
            Delta = delta;
        }
    }

    /// <summary>The player's money. First persisted module; also the template for future saveable systems.</summary>
    public sealed class Wallet : ISaveable
    {
        [Serializable]
        private class Snapshot
        {
            public BigNumber money;
            public BigNumber lifetimeEarned;
        }

        public BigNumber Money { get; private set; }

        /// <summary>Everything ever earned (useful for stats and a future prestige layer).</summary>
        public BigNumber LifetimeEarned { get; private set; }

        public string SaveKey => "wallet";

        public void Add(BigNumber amount)
        {
            if (amount.IsZero) return;
            if (amount.IsNegative) throw new ArgumentException("Use TrySpend for negative amounts.", nameof(amount));

            Money += amount;
            LifetimeEarned += amount;
            EventBus.Publish(new MoneyChanged(Money, amount));
        }

        public bool CanAfford(BigNumber cost) => Money >= cost;

        public bool TrySpend(BigNumber cost)
        {
            if (cost.IsNegative) throw new ArgumentException("Cost cannot be negative.", nameof(cost));
            if (Money < cost) return false;

            Money -= cost;
            EventBus.Publish(new MoneyChanged(Money, -cost));
            return true;
        }

        public string Capture() => JsonUtility.ToJson(new Snapshot { money = Money, lifetimeEarned = LifetimeEarned });

        public void Restore(string json)
        {
            Snapshot snapshot = JsonUtility.FromJson<Snapshot>(json);
            Money = snapshot.money;
            LifetimeEarned = snapshot.lifetimeEarned;
            EventBus.Publish(new MoneyChanged(Money, BigNumber.Zero));
        }
    }
}
