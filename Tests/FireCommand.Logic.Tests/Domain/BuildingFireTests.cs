using System.Linq;
using FireCommand.Core;
using FireCommand.Domain.Fire;
using NUnit.Framework;

namespace FireCommand.Domain.Tests
{
    public sealed class BuildingFireTests
    {
        private BuildingFire _fire;

        [SetUp]
        public void SetUp()
        {
            _fire = new BuildingFire(3, 4, new SeededRandom(1));
            _fire.Ignite(_fire.CellAt(1, 1), 0.35);
        }

        [Test]
        public void Fire_ReachesFlatAbove_BeforeFlatBeside_AndBelow()
        {
            double above = SecondsUntilBurning(2, 1);
            SetUp();
            double beside = SecondsUntilBurning(1, 2);
            SetUp();
            double below = SecondsUntilBurning(0, 1);

            Assert.That(above, Is.LessThan(beside));
            Assert.That(beside, Is.LessThan(below));
        }

        [Test]
        public void Water_ReducesIntensity_AndExtinguishesForGood()
        {
            FireCell cell = _fire.CellAt(1, 1);
            _fire.ApplyWater(cell, 26);
            Assert.That(cell.Intensity, Is.EqualTo(0.25).Within(0.001));

            _fire.ApplyWater(cell, 150);
            Assert.That(cell.State, Is.EqualTo(FireCellState.Extinguished));
            Run(300);
            Assert.That(_fire.IsBurning, Is.False);
        }

        [Test]
        public void Fire_WithoutWater_BurnsOutEventually()
        {
            Run(5000);
            Assert.That(_fire.IsBurning, Is.False);
            Assert.That(_fire.Damage, Is.GreaterThan(0.5));
        }

        [Test]
        public void Smoke_RisesInsteadOfSinking()
        {
            Run(60);
            Assert.That(_fire.CellAt(2, 1).Smoke, Is.GreaterThan(0.1));
            Assert.That(_fire.CellAt(0, 1).Smoke, Is.Zero);
        }

        [Test]
        public void SameSeed_GivesSameFire()
        {
            Run(400);
            double[] first = _fire.Cells.Select(cell => cell.Intensity).ToArray();
            SetUp();
            Run(400);
            Assert.That(_fire.Cells.Select(cell => cell.Intensity), Is.EqualTo(first));
        }

        private void Run(double seconds)
        {
            for (double t = 0; t < seconds; t += 0.1)
                _fire.Tick(0.1);
        }

        private double SecondsUntilBurning(int floor, int column)
        {
            double seconds = 0;
            while (_fire.CellAt(floor, column).State != FireCellState.Burning && seconds < 5000)
            {
                _fire.Tick(0.1);
                seconds += 0.1;
            }

            return seconds;
        }
    }
}
