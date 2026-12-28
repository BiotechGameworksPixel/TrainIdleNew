using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using TrainIdle.Core;
using TrainIdle.Game;
using UnityEngine;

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
            SaveSystem.AllowEdited = false;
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
            SaveData loaded = system.Read();

            Assert.IsNotNull(loaded);
            Assert.AreEqual(1, loaded.lastSaveUtcTicks);
        }

        [Test]
        public void SaveFromNewerVersion_IsRejected()
        {
            SaveSystem system = new SaveSystem(path);
            system.Write(new SaveData { version = SaveSystem.CurrentVersion + 5 });

            SaveData loaded = system.Read();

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

        // ------------------------------------------------------------------ Damaged, newer and older saves

        private SaveManager Manager(out Wallet wallet, FakeTime time = null)
        {
            SaveManager m = new SaveManager(new SaveSystem(path), time ?? new FakeTime());
            wallet = new Wallet();
            m.Register(wallet);
            return m;
        }

        /// <summary>Saves the wallet with this much money, as a new session would.</summary>
        private void SaveMoney(double money)
        {
            SaveManager m = Manager(out Wallet w);
            w.Add(new BigNumber(money));
            Assert.IsTrue(m.Save());
        }

        [Test]
        public void ChangedContents_AreNoticed_AndTheCopyBeforeIsUsed()
        {
            SaveMoney(100d);
            SaveMoney(200d);
            string text = File.ReadAllText(path);
            string broken = text.Replace("wallet", "wallex"); // still readable, but not what was saved
            Assert.AreNotEqual(text, broken);
            File.WriteAllText(path, broken);

            SaveManager m = Manager(out Wallet w);
            Assert.IsTrue(m.Load());
            Assert.AreEqual(SaveLoadResult.LoadedOlderCopy, m.LoadResult);
            Assert.AreEqual(100d, w.Money.ToDouble(), 1e-9);
            Assert.AreEqual(1, Directory.GetFiles(m.Files.DamagedFolder).Length, "the damaged file is kept");
            Assert.IsTrue(m.Save());
            Assert.IsTrue(Manager(out _).Load());
        }

        [Test]
        public void WhenSaveAndCopyAreGone_TheNewestBackupIsUsed()
        {
            SaveMoney(100d);
            new SaveSystem(path).Backup();
            SaveMoney(200d);
            SaveMoney(300d);
            File.WriteAllText(path, "");
            File.WriteAllText(path + ".bak", "{\"version\":2,\"modu");
            SaveManager m = Manager(out Wallet w);
            Assert.IsTrue(m.Load());
            Assert.AreEqual(100d, w.Money.ToDouble(), 1e-9);
        }

        [Test]
        public void WhenNothingCanBeRead_TheFilesAreKept_AndANewGameStarts()
        {
            SaveMoney(100d);
            SaveMoney(200d);
            File.WriteAllText(path, "garbage");
            File.WriteAllText(path + ".bak", "garbage");
            SaveManager m = Manager(out _);
            Assert.IsFalse(m.Load());
            Assert.AreEqual(SaveLoadResult.AllDamaged, m.LoadResult);
            Assert.IsTrue(m.Save());
            Assert.IsTrue(m.Save());
            Assert.AreEqual(2, Directory.GetFiles(m.Files.DamagedFolder).Length, "nothing was written over");
        }

        [Test]
        public void ASaveFromANewerVersion_IsKept_NotReplacedByAnOlderBackup()
        {
            SaveMoney(100d);
            new SaveSystem(path).Backup();
            new SaveSystem(path).Write(new SaveData { version = SaveSystem.CurrentVersion + 1 });
            SaveManager m = Manager(out _);
            Assert.IsFalse(m.Load());
            Assert.AreEqual(SaveLoadResult.TooNew, m.LoadResult);
            Assert.IsFalse(File.Exists(path));
            Assert.AreEqual(1, m.Files.Backups().Count);
            Assert.GreaterOrEqual(Directory.GetFiles(m.Files.DamagedFolder).Length, 1);
        }

        [Test]
        public void ABrokenModule_MakesItTryTheCopyBefore()
        {
            SaveMoney(100d);
            SaveData bad = new SaveData { lastSaveUtcTicks = 5 };
            bad.modules.Add(new ModuleSave { key = "wallet", json = "{ broken" });
            new SaveSystem(path).Write(bad);
            SaveManager m = Manager(out Wallet w);
            Assert.IsTrue(m.Load());
            Assert.AreEqual(100d, w.Money.ToDouble(), 1e-9);
        }

        [Test]
        public void Version1Saves_StillLoad()
        {
            Directory.CreateDirectory(dir);
            Wallet w = new Wallet();
            w.Add(new BigNumber(77d));
            File.WriteAllText(path, "{\"version\":1,\"lastSaveUtcTicks\":639000000000000000,\"modules\":[{\"key\":\"wallet\",\"json\":" + "\"" + w.Capture().Replace("\"", "\\\"") + "\"}]}");
            SaveManager m = Manager(out Wallet loaded);
            Assert.IsTrue(m.Load());
            Assert.AreEqual(SaveLoadResult.Loaded, m.LoadResult);
            Assert.AreEqual(77d, loaded.Money.ToDouble(), 1e-9);
        }

        [Test]
        public void WhenTheDiskRefuses_TheSaveBeforeStays_AndTheGameIsTold()
        {
            SaveMoney(100d);
            int told = 0;
            EventBus.Subscribe<GameEvents.SaveFailed>(_ => told++);
            Directory.CreateDirectory(path + ".tmp"); // a folder in the way of the temp file
            SaveManager m = Manager(out Wallet w);
            w.Add(new BigNumber(999d));
            Assert.IsFalse(m.Save());
            Assert.IsFalse(m.Save());
            Assert.AreEqual(1, told, "one message, not one every few seconds");
            Directory.Delete(path + ".tmp");
            SaveManager again = Manager(out Wallet before);
            Assert.IsTrue(again.Load());
            Assert.AreEqual(100d, before.Money.ToDouble(), 1e-9);
        }

        // ------------------------------------------------------------------ Backups and slots

        [Test]
        public void Backups_KeepTheNewestOnes_AndOneOfEachDay()
        {
            DateTime now = new DateTime(2030, 5, 20, 20, 0, 0);
            List<SaveBackup> all = new List<SaveBackup>();
            for (int h = 0; h < 24 * 12; h += 3) all.Add(new SaveBackup("h" + h, now.AddHours(-h), false));
            for (int d = 0; d < 14; d++) all.Add(new SaveBackup("own" + d, now.AddDays(-d), true));
            List<SaveBackup> drop = SaveSystem.TooMany(all, now);
            List<SaveBackup> kept = all.FindAll(b => !drop.Contains(b));
            Assert.AreEqual(SaveSystem.OwnBackups, kept.FindAll(b => b.Own).Count);
            List<SaveBackup> auto = kept.FindAll(b => !b.Own);
            for (int i = 0; i < SaveSystem.RecentBackups; i++) Assert.Contains(all[i], auto);
            HashSet<DateTime> days = new HashSet<DateTime>();
            foreach (SaveBackup b in auto) days.Add(b.Time.Date);
            Assert.AreEqual(SaveSystem.DailyBackups, days.Count);
            Assert.LessOrEqual(auto.Count, SaveSystem.RecentBackups + SaveSystem.DailyBackups);
        }

        [Test]
        public void LoadingABackup_KeepsTheCurrentGameAsABackupToo()
        {
            SaveMoney(100d);
            SaveSystem files = new SaveSystem(path);
            SaveBackup first = files.Backup(own: true);
            SaveMoney(200d);
            files.Restore(first);
            SaveManager m = Manager(out Wallet back);
            Assert.IsTrue(m.Load());
            Assert.AreEqual(100d, back.Money.ToDouble(), 1e-9);
            Assert.AreEqual(2, files.Backups().Count);
        }

        [Test]
        public void StartingOver_DoesNotBringTheOldGameBack()
        {
            SaveMoney(100d);
            SaveSystem files = new SaveSystem(path);
            files.Backup(own: true);
            files.Delete();
            SaveManager m = Manager(out _);
            Assert.IsFalse(m.Load());
            Assert.AreEqual(SaveLoadResult.NewGame, m.LoadResult);
            Assert.AreEqual(1, files.Backups().Count, "but it can be loaded from the backups");
        }

        [Test]
        public void Slots_TakeOverTheOldSave_AndKeepGamesApart()
        {
            SaveMoney(100d); // the one save.json of older versions, in the data folder
            SaveSlots slots = new SaveSlots(dir);
            Assert.AreEqual(1, slots.Current);
            Assert.AreEqual(100d, MoneyIn(slots.OpenCurrent()), 1e-9);
            Assert.IsFalse(File.Exists(path), "moved, not copied");
            Assert.AreEqual(1, slots.Open(1).Backups().Count, "with a backup of how it was");

            slots.Current = 3;
            Assert.AreEqual(3, new SaveSlots(dir).Current, "remembered");
            Assert.IsNull(slots.Peek(3));
            Assert.IsFalse(new SaveManager(slots.OpenCurrent(), new FakeTime()).Load());
            Assert.AreEqual(100d, MoneyIn(slots.Open(1)), 1e-9);
        }

        private static double MoneyIn(SaveSystem files)
        {
            SaveManager m = new SaveManager(files, new FakeTime());
            Wallet w = new Wallet();
            m.Register(w);
            Assert.IsTrue(m.Load());
            return w.Money.ToDouble();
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
