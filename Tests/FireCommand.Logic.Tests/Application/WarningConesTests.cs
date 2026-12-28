using System.Collections.Generic;
using System.Linq;
using FireCommand.Application.Dispatch;
using FireCommand.Application.Vehicles;
using FireCommand.Domain.Vehicles;
using FireCommand.Domain.World;
using NUnit.Framework;

namespace FireCommand.Application.Tests
{
    public sealed class WarningConesTests
    {
        private static readonly CityLayout Layout = City.Create();

        /// <summary>Unfallstelle an der Nordstraße, Mitte bei z = 22.</summary>
        private static readonly MapPoint Site = new MapPoint(210, 34);

        [Test]
        public void Cones_StandBehindTheLastVehicle_AndLeadFromTheCurbToTheMiddle()
        {
            VehicleType type = StarterFleet.Engine.Type;
            var first = (new VehiclePose(new MapPoint(205, 19), 90), type);
            var last = (new VehiclePose(new MapPoint(190, 19), 90), type);
            IReadOnlyList<MapPoint> cones = WarningCones.For(new[] { first, last }, Site, Layout);

            Assert.That(cones, Has.Count.EqualTo(WarningCones.Count));
            Assert.That(cones.Max(cone => cone.X), Is.LessThan(190 - type.Length / 2 - 3), "Alle stehen hinter dem Heck");
            Assert.That(cones, Is.Ordered.By(nameof(MapPoint.X)).And.Ordered.By(nameof(MapPoint.Z)));
            Assert.That(cones[0].Z, Is.LessThan(17.5), "Der erste steht am Fahrbahnrand");
            Assert.That(cones.All(cone => cone.Z > 16 && cone.Z < 28), Is.True, "Keiner steht neben der Straße");
        }

        [Test]
        public void VehiclesBesideTheRoad_NeedNoCones()
        {
            var parked = (new VehiclePose(new MapPoint(210, 34), 90), StarterFleet.Engine.Type);
            Assert.That(WarningCones.For(new[] { parked }, Site, Layout), Is.Empty);
            Assert.That(WarningCones.For(new (VehiclePose, VehicleType)[0], Site, Layout), Is.Empty);
        }

        [Test]
        public void VehiclesPastTheSite_GetNoCones_BecauseTheyWouldStandInTheSite()
        {
            VehicleType type = StarterFleet.Engine.Type;
            var past = (new VehiclePose(new MapPoint(Site.X + 15, 19), 90), type);
            Assert.That(WarningCones.For(new[] { past }, Site, Layout), Is.Empty);
        }
    }
}
