using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace FireCommand.Core.Tests
{
    public sealed class SimulationClockTests
    {
        private static readonly Action<long> Ignore = _ => { };

        [Test]
        public void SameRealTime_GivesSameTicks_AtDifferentFrameRates()
        {
            var slow = new SimulationClock(0.125, 100);
            var fast = new SimulationClock(0.125, 100);

            for (int i = 0; i < 40; i++) slow.Advance(0.25, Ignore);
            for (int i = 0; i < 640; i++) fast.Advance(0.015625, Ignore);

            Assert.That(slow.Tick, Is.EqualTo(80));
            Assert.That(fast.Tick, Is.EqualTo(80));
            Assert.That(fast.ElapsedSeconds, Is.EqualTo(10.0));
        }

        [Test]
        public void PartialStep_IsKeptForNextAdvance()
        {
            var clock = new SimulationClock(0.5, 10);

            Assert.That(clock.Advance(0.25, Ignore), Is.EqualTo(0));
            Assert.That(clock.Advance(0.25, Ignore), Is.EqualTo(1));
        }

        [Test]
        public void Callback_ReceivesConsecutiveTicks()
        {
            var clock = new SimulationClock(0.5, 10);
            var ticks = new List<long>();

            clock.Advance(1.5, ticks.Add);

            Assert.That(ticks, Is.EqualTo(new long[] { 1, 2, 3 }));
        }

        [Test]
        public void Pause_StopsTime_AndDoesNotCatchUpAfterwards()
        {
            var clock = new SimulationClock(0.5, 10) { IsPaused = true };
            Assert.That(clock.Advance(5.0, Ignore), Is.EqualTo(0));

            clock.IsPaused = false;

            Assert.That(clock.Advance(0.5, Ignore), Is.EqualTo(1));
        }

        [Test]
        public void PauseInsideCallback_StopsRemainingSteps()
        {
            var clock = new SimulationClock(0.5, 10);

            int steps = clock.Advance(2.0, _ => clock.IsPaused = true);

            Assert.That(steps, Is.EqualTo(1));
        }

        [Test]
        public void LongHitch_IsCapped_AndExcessTimeIsDropped()
        {
            var clock = new SimulationClock(0.5, 4);

            Assert.That(clock.Advance(100.0, Ignore), Is.EqualTo(4));
            Assert.That(clock.Advance(0.0, Ignore), Is.EqualTo(0));
        }

        [Test]
        public void InvalidArguments_AreRejected()
        {
            var clock = new SimulationClock(0.5, 4);

            Assert.Throws<ArgumentOutOfRangeException>(() => new SimulationClock(0.0, 4));
            Assert.Throws<ArgumentOutOfRangeException>(() => new SimulationClock(double.NaN, 4));
            Assert.Throws<ArgumentOutOfRangeException>(() => new SimulationClock(0.5, 0));
            Assert.Throws<ArgumentOutOfRangeException>(() => clock.Advance(-0.1, Ignore));
            Assert.Throws<ArgumentNullException>(() => clock.Advance(0.1, null));
        }
    }
}
