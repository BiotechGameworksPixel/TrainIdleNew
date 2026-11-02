using System;
using NUnit.Framework;
using TrainIdle.Core;

namespace TrainIdle.Tests
{
    public sealed class FakeTime : ITimeProvider
    {
        public DateTime UtcNow { get; set; } = new DateTime(2030, 1, 1, 12, 0, 0, DateTimeKind.Utc);
        public void Advance(TimeSpan span) => UtcNow += span;
    }

    public class EventBusTests
    {
        private readonly struct Ping { public readonly int Value; public Ping(int v) { Value = v; } }

        [SetUp] public void SetUp() => EventBus.Clear();
        [TearDown] public void TearDown() => EventBus.Clear();

        [Test]
        public void Publish_ReachesSubscribers_UntilUnsubscribed()
        {
            int total = 0;
            Action<Ping> handler = p => total += p.Value;

            EventBus.Subscribe(handler);
            EventBus.Publish(new Ping(2));
            EventBus.Publish(new Ping(3));
            EventBus.Unsubscribe(handler);
            EventBus.Publish(new Ping(100));

            Assert.AreEqual(5, total);
        }

        [Test]
        public void ThrowingHandler_DoesNotBlockOthers()
        {
            int calls = 0;
            EventBus.Subscribe<Ping>(_ => throw new InvalidOperationException("boom"));
            EventBus.Subscribe<Ping>(_ => calls++);

            UnityEngine.TestTools.LogAssert.Expect(UnityEngine.LogType.Exception, "InvalidOperationException: boom");
            EventBus.Publish(new Ping(1));

            Assert.AreEqual(1, calls);
        }
    }

    public class TickSystemTests
    {
        private sealed class Counter : ISimulated
        {
            public double Total;
            public int Steps;
            public void Simulate(double dt) { Total += dt; Steps++; }
        }

        [Test]
        public void Update_RunsFixedSteps()
        {
            TickSystem ticks = new TickSystem(0.1);
            Counter c = new Counter();
            ticks.Register(c);

            ticks.Update(0.35);

            Assert.AreEqual(3, c.Steps);
            Assert.AreEqual(0.3, c.Total, 1e-9);
        }

        [Test]
        public void TimeScale_MultipliesSpeed_AndZeroPauses()
        {
            TickSystem ticks = new TickSystem(0.1);
            Counter c = new Counter();
            ticks.Register(c);

            ticks.TimeScale = 0;
            ticks.Update(5);
            Assert.AreEqual(0, c.Steps);

            ticks.TimeScale = 2;
            ticks.Update(0.5);
            Assert.AreEqual(1.0, c.Total, 1e-9);
        }

        [Test]
        public void FastForward_SimulatesExactTotal_WithBoundedSteps()
        {
            TickSystem ticks = new TickSystem(0.1);
            Counter c = new Counter();
            ticks.Register(c);

            ticks.FastForward(3600, 600);

            Assert.AreEqual(3600, c.Total, 1e-6);
            Assert.LessOrEqual(c.Steps, 601);
            Assert.AreEqual(3600, ticks.SimulatedSeconds, 1e-6);
        }

        [Test]
        public void HugeFrameHitch_IsBounded()
        {
            TickSystem ticks = new TickSystem(0.1);
            Counter c = new Counter();
            ticks.Register(c);

            ticks.Update(1000);

            Assert.AreEqual(TickSystem.MaxStepsPerUpdate, c.Steps);
        }

        [Test]
        public void Unregister_StopsUpdates()
        {
            TickSystem ticks = new TickSystem(0.1);
            Counter c = new Counter();
            ticks.Register(c);
            ticks.Unregister(c);

            ticks.Update(1);

            Assert.AreEqual(0, c.Steps);
        }
    }

    public class OfflineProgressTests
    {
        private static readonly DateTime T0 = new DateTime(2030, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        [Test]
        public void Calculate_ReturnsAwayTime()
        {
            OfflineProgress.Result r = new OfflineProgress().Calculate(T0, T0.AddMinutes(30));
            Assert.AreEqual(1800, r.SimulatedSeconds, 1e-9);
            Assert.IsFalse(r.WasCapped);
        }

        [Test]
        public void Calculate_CapsLongAbsences()
        {
            OfflineProgress.Result r = new OfflineProgress(maxSeconds: 3600).Calculate(T0, T0.AddDays(3));
            Assert.AreEqual(3600, r.SimulatedSeconds, 1e-9);
            Assert.IsTrue(r.WasCapped);
        }

        [Test]
        public void Calculate_IgnoresClockGoingBackwards_AndTinyGaps()
        {
            OfflineProgress offline = new OfflineProgress();
            Assert.AreEqual(0, offline.Calculate(T0, T0.AddHours(-5)).SimulatedSeconds);
            Assert.AreEqual(0, offline.Calculate(T0, T0.AddMilliseconds(200)).SimulatedSeconds);
        }

        [Test]
        public void Apply_FastForwardsSimulation_AndPublishesEvent()
        {
            EventBus.Clear();
            FakeTime time = new FakeTime { UtcNow = T0.AddHours(2) };
            TickSystem ticks = new TickSystem();
            GameEvents.OfflineProgressApplied? received = null;
            EventBus.Subscribe<GameEvents.OfflineProgressApplied>(e => received = e);

            new OfflineProgress().Apply(T0, time, ticks);

            Assert.AreEqual(7200, ticks.SimulatedSeconds, 1e-6);
            Assert.IsTrue(received.HasValue);
            Assert.AreEqual(7200, received.Value.SimulatedSeconds, 1e-6);
            EventBus.Clear();
        }
    }
}
