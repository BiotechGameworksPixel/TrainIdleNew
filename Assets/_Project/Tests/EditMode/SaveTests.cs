using System;
using System.IO;
using NUnit.Framework;
using TrainIdle.Core;
using TrainIdle.Game;
using UnityEngine;
using UnityEngine.TestTools;

namespace TrainIdle.Tests
{
    public class SaveTests
    {
        private string dir;
        private string path;

        [SetUp]
        public void SetUp()
        {
            EventBus.Clear();
            dir = Path.Combine(Path.GetTempPath(), "TrainIdleTests_" + Guid.NewGuid().ToString("N"));
            path = Path.Combine(dir, "save.json");
        }

        [TearDown]
        public void TearDown()
        {
            EventBus.Clear();
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }

        [Test]
        public void Read_WithNoFile_ReturnsNull()
        {
            Assert.IsNull(new SaveSystem(path).Read());
        }

        [Test]
        public void WriteThenRead_RoundTrips()
        {
            SaveSystem system = new SaveSystem(path);
            SaveData data = new SaveData { lastSaveUtcTicks = 12345 };
            data.modules.Add(new ModuleSave { key = "a", json = "{\"x\":1}" });

            system.Write(data);
            SaveData loaded = system.Read();

            Assert.AreEqual(12345, loaded.lastSaveUtcTicks);
            Assert.AreEqual("a", loaded.modules[0].key);
            Assert.AreEqual("{\"x\":1}", loaded.modules[0].json);
        }

        [Test]
        public void CorruptMainFile_FallsBackToBackup()
        {
            SaveSystem system = new SaveSystem(path);
            system.Write(new SaveData { lastSaveUtcTicks = 1 });
            system.Write(new SaveData { lastSaveUtcTicks = 2 }); // first save becomes the .bak

            File.WriteAllText(path, "{ this is not json");
            LogAssert.ignoreFailingMessages = true;
            SaveData loaded = system.Read();
            LogAssert.ignoreFailingMessages = false;

            Assert.IsNotNull(loaded);
            Assert.AreEqual(1, loaded.lastSaveUtcTicks);
        }

        [Test]
        public void SaveFromNewerVersion_IsRejected()
        {
            SaveSystem system = new SaveSystem(path);
            system.Write(new SaveData { version = SaveSystem.CurrentVersion + 5 });

            LogAssert.ignoreFailingMessages = true;
            SaveData loaded = system.Read();
            LogAssert.ignoreFailingMessages = false;

            Assert.IsNull(loaded);
        }

        [Test]
        public void SaveManager_RestoresWalletAndTimestamp()
        {
            FakeTime time = new FakeTime();
            SaveSystem system = new SaveSystem(path);

            SaveManager first = new SaveManager(system, time);
            Wallet walletA = new Wallet();
            first.Register(walletA);
            walletA.Add(new BigNumber(1234));
            first.Save();

            SaveManager second = new SaveManager(system, time);
            Wallet walletB = new Wallet();
            second.Register(walletB);
            bool loaded = second.Load();

            Assert.IsTrue(loaded);
            Assert.AreEqual(new BigNumber(1234), walletB.Money);
            Assert.AreEqual(time.UtcNow, second.LastSaveUtc);
        }

        [Test]
        public void SaveManager_RejectsDuplicateKeys()
        {
            SaveManager manager = new SaveManager(new SaveSystem(path), new FakeTime());
            manager.Register(new Wallet());
            Assert.Throws<InvalidOperationException>(() => manager.Register(new Wallet()));
        }

        [Test]
        public void FullFlow_OfflineIncomeIsEarnedAfterReload()
        {
            FakeTime time = new FakeTime();
            SaveSystem system = new SaveSystem(path);

            // Session 1: earn money, save, "close the game".
            GameContext first = new GameContext(null, time, system);
            first.Ticks.Register(new FixedIncome(first.Wallet, 2d));
            first.Ticks.FastForward(10);
            first.Saves.Save();

            // Player is away for 1 hour.
            time.Advance(TimeSpan.FromHours(1));

            // Session 2: load + catch up.
            GameContext second = new GameContext(null, time, system);
            second.Ticks.Register(new FixedIncome(second.Wallet, 2d));
            Assert.IsTrue(second.Saves.Load());
            second.Offline.Apply(second.Saves.LastSaveUtc.Value, time, second.Ticks);

            double expected = 2d * 10 + 2d * 3600;
            Assert.AreEqual(expected, second.Wallet.Money.ToDouble(), expected * 1e-9);
        }

        private sealed class FixedIncome : ISimulated
        {
            private readonly Wallet wallet;
            private readonly double rate;
            public FixedIncome(Wallet wallet, double rate) { this.wallet = wallet; this.rate = rate; }
            public void Simulate(double dt) => wallet.Add(new BigNumber(rate * dt));
        }
    }

    public class WalletTests
    {
        [SetUp] public void SetUp() => EventBus.Clear();
        [TearDown] public void TearDown() => EventBus.Clear();

        [Test]
        public void TrySpend_FailsWhenBroke_SucceedsWhenRich()
        {
            Wallet wallet = new Wallet();
            wallet.Add(new BigNumber(100));

            Assert.IsFalse(wallet.TrySpend(new BigNumber(150)));
            Assert.AreEqual(new BigNumber(100), wallet.Money);

            Assert.IsTrue(wallet.TrySpend(new BigNumber(40)));
            Assert.AreEqual(new BigNumber(60), wallet.Money);
            Assert.AreEqual(new BigNumber(100), wallet.LifetimeEarned);
        }

        [Test]
        public void Changes_PublishMoneyChanged()
        {
            Wallet wallet = new Wallet();
            BigNumber lastDelta = BigNumber.Zero;
            EventBus.Subscribe<MoneyChanged>(e => lastDelta = e.Delta);

            wallet.Add(new BigNumber(25));
            Assert.AreEqual(new BigNumber(25), lastDelta);

            wallet.TrySpend(new BigNumber(5));
            Assert.AreEqual(new BigNumber(-5), lastDelta);
        }
    }
}
