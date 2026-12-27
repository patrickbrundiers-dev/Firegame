using System;
using System.Linq;
using FireCommand.Core;
using FireCommand.Domain.Fire;
using NUnit.Framework;

namespace FireCommand.Domain.Tests
{
    /// <summary>Hitze, Luft und Wasser in einem einzelnen Brandraum.</summary>
    public sealed class RoomFireTests
    {
        private const double Step = 0.1;

        private BuildingFire _fire;
        private FireCell _room;

        [SetUp]
        public void SetUp() => Start(0.05);

        [Test]
        public void HeatRelease_GrowsFasterAndFaster()
        {
            Run(20);
            double early = _room.HeatRelease;
            Run(20);
            double middle = _room.HeatRelease;
            Run(20);
            Assert.That(middle - early, Is.GreaterThan(0.05));
            Assert.That(_room.HeatRelease - middle, Is.GreaterThan(middle - early));
        }

        [Test]
        public void ClosedRoom_IsLimitedByAir_AndCollectsUnburntGas()
        {
            RunUntil(() => _room.IsStarvedOfAir);
            Run(10);
            Assert.That(_room.HasBrokenWindows, Is.False);
            Assert.That(_room.HeatRelease, Is.InRange(1.5, 2.5));
            Assert.That(_room.UnburntGas, Is.GreaterThan(0.1));
        }

        [Test]
        public void HotLayer_FlashesOver_AndBreaksWindows_ThenEverythingBurns()
        {
            RunUntil(() => _room.HasFlashedOver);
            Assert.That(_room.Temperature, Is.GreaterThanOrEqualTo(600));
            RunUntil(() => _room.HasBrokenWindows);
            Assert.That(_fire.Flashes, Is.EqualTo(1));
            Run(40);
            Assert.That(_room.HeatRelease, Is.GreaterThan(4));
            Assert.That(_room.Seats.All(seat => seat.Burn > 0), Is.True);
            Assert.That(_room.Temperature, Is.InRange(700, 1100));
        }

        [Test]
        public void OpeningDoor_IgnitesHotGas_UnlessItWasCooledBefore()
        {
            int FlashesAfterOpening(double liters)
            {
                Start(0.05);
                RunUntil(() => _room.UnburntGas > 0.3);
                _fire.CoolSmoke(_room, liters);
                int before = _fire.Flashes;
                _fire.OpenDoor(_room);
                return _fire.Flashes - before;
            }

            Assert.That(FlashesAfterOpening(0), Is.EqualTo(1));
            Assert.That(FlashesAfterOpening(10), Is.Zero);
        }

        [Test]
        public void ShortPulses_CoolSmoke_ButLeaveTheSeatBurning()
        {
            RunUntil(() => _room.Temperature > 500);
            double temperature = _room.Temperature;
            double intensity = _room.Intensity;
            _fire.CoolSmoke(_room, 5);
            Assert.That(_room.Temperature, Is.LessThan(temperature - 150));
            Assert.That(_room.Steam, Is.GreaterThan(0));
            Assert.That(_room.Intensity, Is.EqualTo(intensity));
        }

        [Test]
        public void SteadyWater_WinsAgainstFullFire_ShortBurstDoesNot()
        {
            RunUntil(() => _room.HasBrokenWindows && _room.Intensity > 0.95);
            _fire.ApplyWater(_room, 30);
            double afterBurst = _room.Intensity;
            Run(60);
            Assert.That(_room.Intensity, Is.GreaterThan(afterBurst + 0.1), "Ohne Wasser wächst das Feuer wieder");

            double liters = 0;
            while (_room.State == FireCellState.Burning && liters < 1000)
            {
                _fire.ApplyWater(_room, 3.9 * Step);
                _fire.Tick(Step);
                liters += 3.9 * Step;
            }

            Assert.That(liters, Is.InRange(100, 300));
        }

        [Test]
        public void Water_FromInsideStartsAtTheSeat_FromOutsideAtTheWindow()
        {
            FireSeat FirstWet(bool throughWindow)
            {
                Start(1);
                _fire.ApplyWater(_room, 10, throughWindow);
                return _room.Seats.Single(seat => seat.Wetness > 0);
            }

            Assert.That(FirstWet(false).Index, Is.Zero);
            Assert.That(FirstWet(true).Index, Is.Not.Zero);
        }

        [Test]
        public void Smoke_LowersItsEdge_AndTheSight()
        {
            Assert.That(_room.SmokeBase, Is.GreaterThan(2));
            double sight = _room.Sight;
            Run(120);
            Assert.That(_room.SmokeBase, Is.LessThan(1.2));
            Assert.That(_room.Sight, Is.LessThan(sight / 3));
        }

        private void Start(double intensity)
        {
            _fire = new BuildingFire(1, 1, new SeededRandom(1), isEnclosed: true);
            _room = _fire.CellAt(0, 0);
            _fire.Ignite(_room, intensity);
        }

        private void Run(double seconds)
        {
            for (double t = 0; t < seconds; t += Step)
                _fire.Tick(Step);
        }

        private void RunUntil(Func<bool> condition)
        {
            for (double t = 0; t < 1000; t += Step)
            {
                if (condition())
                    return;
                _fire.Tick(Step);
            }

            Assert.Fail("Zustand nicht erreicht.");
        }
    }
}
