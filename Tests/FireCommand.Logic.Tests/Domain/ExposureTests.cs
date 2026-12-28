using FireCommand.Core;
using FireCommand.Domain.Incidents;
using FireCommand.Domain.World;
using NUnit.Framework;

namespace FireCommand.Domain.Fire.Tests
{
    public sealed class ExposureTests
    {
        private static readonly MapArea Site = new MapArea(new MapPoint(0, 0), 10, 10);

        [Test]
        public void Radiation_FallsWithDistance_AndIgnitesNearThingsFirst()
        {
            BuildingFire fire = OpenFire();
            var surroundings = new Surroundings();
            Exposure near = At(ExposureKind.Tree, 3), far = At(ExposureKind.Tree, 13);
            Assert.That(surroundings.Add(Site, near) && surroundings.Add(Site, far), Is.True);
            Assert.That(surroundings.Add(Site, At(ExposureKind.Tree, 20)), Is.False, "Zu weit weg");
            Assert.That(surroundings.Add(Site, At(ExposureKind.House, 0)), Is.False, "Brandwand");

            Run(fire, surroundings, 90);
            Assert.That(near.State, Is.Not.EqualTo(ExposureState.Safe));
            Assert.That(far.State, Is.EqualTo(ExposureState.Safe));
            Assert.That(near.Radiation + far.Radiation, Is.GreaterThan(0));
        }

        [Test]
        public void WetExposure_Resists_AndWaterPutsItOut()
        {
            BuildingFire fire = OpenFire();
            var surroundings = new Surroundings();
            Exposure car = At(ExposureKind.Car, 3);
            surroundings.Add(Site, car);
            for (int i = 0; i < 60; i++)
            {
                car.ApplyWater(3);
                Run(fire, surroundings, 1);
            }

            Assert.That(car.State, Is.EqualTo(ExposureState.Safe));
            Assert.That(car.Heat, Is.LessThan(0.1));

            for (int i = 0; i < 200 && !car.IsBurning; i++)
                Run(fire, surroundings, 1);
            Assert.That(car.IsBurning, Is.True, "Ohne Wasser trocknet und brennt es");
            car.ApplyWater(100);
            Assert.That(car.State, Is.EqualTo(ExposureState.Extinguished));
            Assert.That(surroundings.Damage, Is.GreaterThan(0).And.LessThan(car.Weight));
        }

        private static BuildingFire OpenFire()
        {
            var fire = new BuildingFire(1, 1, new SeededRandom(3));
            fire.Ignite(fire.CellAt(0, 0), 1);
            return fire;
        }

        private static Exposure At(ExposureKind kind, double gap) => new Exposure("x", kind, new MapArea(new MapPoint(5 + gap + 1, 0), 2, 2));

        private static void Run(BuildingFire fire, Surroundings surroundings, double seconds)
        {
            for (double t = 0; t < seconds; t += 0.5)
                surroundings.Tick(fire, Site, false, 0.5);
        }
    }
}
