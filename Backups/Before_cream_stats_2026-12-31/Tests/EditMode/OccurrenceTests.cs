using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using TrainIdle.Core;
using TrainIdle.Data;
using TrainIdle.Game;
using TrainIdle.Game.UI;
using UnityEditor;
using UnityEngine;

namespace TrainIdle.Tests
{
    /// <summary>Random occurrences: when they come up, what an answer does, how it runs out, saving, and the real content.</summary>
    public class OccurrenceTests
    {
        private DefinitionDatabase db;
        private GameBalance balance;
        private readonly List<string> files = new List<string>();
        private readonly List<GameContext> games = new List<GameContext>();
        private readonly List<Object> made = new List<Object>();

        [SetUp]
        public void SetUp()
        {
            EventBus.Clear();
            db = AssetDatabase.LoadAssetAtPath<DefinitionDatabase>("Assets/_Project/Data/DefinitionDatabase.asset");
            balance = AssetDatabase.LoadAssetAtPath<GameBalance>("Assets/_Project/Data/GameBalance.asset");
        }

        [TearDown]
        public void TearDown()
        {
            foreach (GameContext g in games) g.Dispose();
            foreach (string f in files) new SaveSystem(f).Delete();
            foreach (Object o in made) Object.DestroyImmediate(o);
            games.Clear(); files.Clear(); made.Clear();
            EventBus.Clear();
        }

        private GameContext NewGame(string file = null)
        {
            if (file == null) files.Add(file = Path.Combine(Path.GetTempPath(), $"trainidle_occ_{System.Guid.NewGuid():N}.json"));
            GameContext g = new GameContext(db, balance, new SystemTimeProvider(), new SaveSystem(file));
            games.Add(g);
            return g;
        }

        private GameContext Started(string file = null)
        {
            GameContext g = NewGame(file);
            g.Fleet.EnsureStarterFleet(grantStartingMoney: true);
            TrainState t = g.Fleet.Trains[0];
            if (!FleetManager.HasLine(t))
            {
                RouteData line = new RouteData { mode = RouteMode.PingPong, stops = new List<string> { "lakeside", "millbrook" } };
                Assert.IsTrue(g.Fleet.TrySetRoute(t.id, line, out string why), why);
            }
            return g;
        }

        private OccurrenceDef Make(OccurrenceChoice a, OccurrenceChoice b = null)
        {
            OccurrenceDef def = ScriptableObject.CreateInstance<OccurrenceDef>();
            made.Add(def);
            def.EditorFill(OccurrenceKind.TradeOff, 1f, 0, 0, null, a, b ?? new OccurrenceChoice { label = "no", result = "no", minutes = 0f });
            return def;
        }

        private static OccurrenceChoice Does(float minutes, params (StatType stat, float value)[] effects) => new OccurrenceChoice
        {
            label = "yes", result = "done", minutes = minutes,
            effects = effects.Select(e => new BuildEffect { stat = e.stat, op = ModifierOp.Multiply, value = e.value }).ToList()
        };

        private static void Answer(GameContext g, OccurrenceDef def, int index = 0)
        {
            g.Occurrences.Show(def);
            Assert.IsTrue(g.Occurrences.TryChoose(index, out string why), why);
        }

        private static void Live(GameContext g, double seconds)
        {
            for (int i = 0; i < Mathf.RoundToInt((float)(seconds / 0.1d)); i++) g.Fleet.Simulate(0.1d);
        }

        // ------------------------------------------------------------------ Coming up

        [Test]
        public void OneComesUp_AndWaitsWithoutAnotherOne()
        {
            GameContext g = Started();
            int came = 0;
            void Count(OccurrenceAppeared _) => came++;
            EventBus.Subscribe<OccurrenceAppeared>(Count);
            double first = balance.occurrences.firstAfterMinutes * 60d;
            for (double s = 0d; s < first - 5d; s += 1d) g.Occurrences.Simulate(1d);
            Assert.IsNull(g.Occurrences.Waiting, "not yet");
            for (int s = 0; s < 4 * 3600; s++) g.Occurrences.Simulate(1d);
            Assert.IsNotNull(g.Occurrences.Waiting);
            Assert.AreEqual(1, came, "it waits, no second one comes");
            Assert.AreEqual(0, g.Occurrences.Active.Count, "nothing happens without an answer");
        }

        [Test]
        public void NothingComesUpWhileAway()
        {
            GameContext g = Started();
            for (int i = 0; i < 600; i++) g.Occurrences.Simulate(60d);
            Assert.IsNull(g.Occurrences.Waiting);
        }

        [Test]
        public void TheMixIsWhatTheSettingsSay()
        {
            GameContext g = Started();
            Dictionary<OccurrenceKind, int> seen = new Dictionary<OccurrenceKind, int>();
            OccurrenceManager m = new OccurrenceManager(db, balance, g.Wallet, g.Inventory, g.Fleet, seed: 7);
            const int rolls = 4000;
            for (int i = 0; i < rolls; i++)
            {
                OccurrenceKind k = m.Pick().Kind;
                seen[k] = (seen.TryGetValue(k, out int n) ? n : 0) + 1;
            }
            List<OccurrenceKind> there = db.All<OccurrenceDef>().Where(m.Fits).Select(o => o.Kind).Distinct().ToList();
            float all = there.Sum(k => balance.occurrences.ShareOf(k));
            foreach (OccurrenceKind k in there)
                Assert.AreEqual(balance.occurrences.ShareOf(k) / all, seen.TryGetValue(k, out int n) ? n / (float)rolls : 0f, 0.03f, k.ToString());
        }

        // ------------------------------------------------------------------ Answers

        [Test]
        public void AnAnswerChangesTheTrains_UntilItRunsOut()
        {
            GameContext g = Started();
            TrainState t = g.Fleet.Trains[0];
            TrainStats before = g.Fleet.GetStats(t);
            Answer(g, Make(Does(10f, (StatType.PassengerPay, 1.2f), (StatType.CargoPay, 0.9f), (StatType.Speed, 1.1f))));
            TrainStats now = g.Fleet.GetStats(t);
            Assert.AreEqual(before.PassengerPay * 1.2f, now.PassengerPay, 1e-4f);
            Assert.AreEqual(before.CargoPay * 0.9f, now.CargoPay, 1e-4f);
            Assert.AreEqual(before.MaxSpeed * 1.1f, now.MaxSpeed, 1e-3f);
            g.Fleet.Simulate(599d);
            Assert.AreEqual(1, g.Occurrences.Active.Count);
            g.Fleet.Simulate(2d);
            Assert.AreEqual(0, g.Occurrences.Active.Count);
            Assert.AreEqual(before.PassengerPay, g.Fleet.GetStats(t).PassengerPay, 1e-4f);
        }

        [Test]
        public void SlotsAreNeverTouched()
        {
            GameContext g = Started();
            int slots = g.Fleet.GetStats(g.Fleet.Trains[0]).WagonSlots;
            Answer(g, Make(Does(10f, (StatType.WagonSlots, 0f), (StatType.PassengerSlots, 0f))));
            Assert.AreEqual(slots, g.Fleet.GetStats(g.Fleet.Trains[0]).WagonSlots);
        }

        [Test]
        public void ATrainUnderWayDoesNotJump()
        {
            GameContext g = Started();
            TrainState t = g.Fleet.Trains[0];
            for (int i = 0; i < 6000 && (t.docked || t.segmentTime < 40d); i++) g.Fleet.Simulate(0.1d);
            Assert.IsFalse(t.docked);
            float at = g.Fleet.GetNormalizedProgress(t);
            Answer(g, Make(Does(1f, (StatType.Speed, 1.5f))));
            Assert.AreEqual(at, g.Fleet.GetNormalizedProgress(t), 2e-3f, "start");
        }

        [Test]
        public void APriceNeedsTheMoney_AndAGiftPays()
        {
            GameContext g = Started();
            OccurrenceDef def = Make(new OccurrenceChoice { label = "pay", result = "paid", minutes = 0f, moneyMinutes = -10f },
                new OccurrenceChoice { label = "take", result = "taken", minutes = 0f, moneyMinutes = 5f, materialMinutes = 30f });
            g.Occurrences.Show(def);
            BigNumber price = -g.Occurrences.GetMoney(def.Choices[0]);
            Assert.IsTrue(price > BigNumber.Zero);
            g.Wallet.TrySpend(g.Wallet.Money);
            Assert.IsFalse(g.Occurrences.CanChoose(0));
            Assert.IsFalse(g.Occurrences.TryChoose(0, out _));
            Assert.AreSame(def, g.Occurrences.Waiting, "still there");
            Assert.IsTrue(g.Occurrences.TryChoose(1, out _));
            Assert.AreEqual((price * new BigNumber(0.5d)).ToDouble(), g.Wallet.Money.ToDouble(), 1e-3);
            Assert.IsNull(g.Occurrences.Waiting);
            Assert.IsFalse(g.Occurrences.TryChoose(1, out _), "only once");
        }

        [Test]
        public void ConditionStaysBetweenFloorAndFull()
        {
            GameContext g = Started();
            TrainState t = g.Fleet.Trains[0];
            Answer(g, Make(new OccurrenceChoice { label = "a", result = "a", minutes = 0f, condition = -0.5f }));
            Assert.GreaterOrEqual(t.condition, g.Fleet.GetConditionFloor(t) - 1e-5);
            Answer(g, Make(new OccurrenceChoice { label = "a", result = "a", minutes = 0f, condition = 1f }));
            Assert.AreEqual(1d, t.condition, 1e-6);
        }

        // ------------------------------------------------------------------ Live = away, saving

        [Test]
        public void LiveAndAwayAgree()
        {
            OccurrenceDef def = Make(Does(17f, (StatType.Speed, 1.3f), (StatType.PassengerPay, 1.4f), (StatType.StopPenalty, 0.8f)));
            GameContext a = Started(), b = Started();
            Answer(a, def);
            Answer(b, def);
            Live(a, 3600d);
            for (int i = 0; i < 25; i++) b.Fleet.Simulate(144d);
            Assert.AreEqual(a.Fleet.Trains[0].tripsCompleted, b.Fleet.Trains[0].tripsCompleted);
            Assert.AreEqual(a.Fleet.Trains[0].odometer, b.Fleet.Trains[0].odometer, a.Fleet.Trains[0].odometer * 1e-3);
            Assert.AreEqual(a.Wallet.LifetimeEarned.ToDouble(), b.Wallet.LifetimeEarned.ToDouble(), a.Wallet.LifetimeEarned.ToDouble() * 1e-3);
        }

        [Test]
        public void WaitingAndRunningOnesAreSaved()
        {
            OccurrenceDef[] two = db.All<OccurrenceDef>().Where(o => o.Choices[0].HasLasting && o.Choices[0].moneyMinutes >= 0f).Take(2).ToArray();
            string file = Path.Combine(Path.GetTempPath(), $"trainidle_occ_{System.Guid.NewGuid():N}.json");
            files.Add(file);
            GameContext a = Started(file);
            Answer(a, two[0]);
            a.Fleet.Simulate(100d);
            a.Occurrences.Show(two[1]);
            Assert.IsTrue(a.Saves.Save());

            GameContext b = NewGame(file);
            Assert.IsTrue(b.Saves.Load());
            Assert.AreSame(two[1], b.Occurrences.Waiting);
            Assert.AreEqual(1, b.Occurrences.Active.Count);
            Assert.AreEqual(a.Occurrences.Active[0].SecondsLeft, b.Occurrences.Active[0].SecondsLeft, 1e-3);
            Assert.AreEqual(a.Fleet.GetStats(a.Fleet.Trains[0]).PassengerPay, b.Fleet.GetStats(b.Fleet.Trains[0]).PassengerPay, 1e-4f);
        }

        [Test]
        public void SavesWithoutOccurrences_AndUnknownOnes_Load()
        {
            GameContext g = Started();
            g.Occurrences.Restore(null);
            g.Occurrences.Restore("{\"waiting\":\"gone\",\"toNext\":50,\"active\":[{\"id\":\"gone\",\"choice\":0,\"left\":60}],\"recent\":[\"gone\"]}");
            Assert.IsNull(g.Occurrences.Waiting);
            Assert.AreEqual(0, g.Occurrences.Active.Count);
            Assert.AreEqual(50d, g.Occurrences.SecondsToNext, 1e-6);
        }

        // ------------------------------------------------------------------ The real content

        [Test]
        public void EveryOccurrenceKeepsItsPromise()
        {
            List<OccurrenceDef> all = db.All<OccurrenceDef>().ToList();
            Assert.Greater(all.Count, 0);
            List<string> wrong = all.Where(o => o.Problem() != null).Select(o => $"{o.Id}: {o.Problem()}").ToList();
            Assert.IsEmpty(wrong, string.Join("\n", wrong));
            foreach (OccurrenceDef o in all) Assert.IsNotNull(o.Icon, o.Id);
        }

        [Test]
        public void TheWindowAndTheBarAreInThePrefabs()
        {
            GameObject window = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/UI/Widget/PF_Panel_Occurrence.prefab");
            Assert.AreEqual(2, window.GetComponentsInChildren<OccurrenceChoiceCard>(true).Length);
            GameObject bar = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/UI/Widget/PF_OccurrenceBar.prefab");
            Assert.IsNotNull(bar.GetComponent<OccurrenceBar>());
            Assert.IsNotNull(bar.GetComponentInChildren<OccurrenceChip>(true));
        }
    }
}
