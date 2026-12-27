using System;
using System.Linq;
using FireCommand.Domain.World;
using NUnit.Framework;

namespace FireCommand.Domain.Tests
{
    public sealed class StarterDistrictTests
    {
        private readonly CityLayout _layout = StarterDistrict.Create();

        [Test]
        public void EveryIncidentSite_IsReachableFromStation()
        {
            Assert.That(_layout.IncidentSites, Is.Not.Empty);
            foreach (MapLocation site in _layout.IncidentSites)
                Assert.That(_layout.Roads.FindRoute(_layout.Station.RoadNodeId, site.RoadNodeId), Is.Not.Empty, site.Id);
        }

        [Test]
        public void Ids_AreUnique_AndLocationsReferToBuildings()
        {
            var locations = _layout.IncidentSites.Append(_layout.Station).ToList();
            var buildingIds = _layout.Buildings.Select(b => b.Id).ToList();
            var all = buildingIds.Concat(_layout.Hydrants.Select(h => h.Id)).Concat(locations.Select(l => l.Id));

            Assert.That(all, Is.Unique);
            Assert.That(locations.Select(l => l.BuildingId), Is.SubsetOf(buildingIds));
        }

        [Test]
        public void Buildings_StayOnMap_AndClearOfRoadsAndEachOther()
        {
            foreach (Building building in _layout.Buildings)
            {
                Assert.That(Math.Abs(building.Center.X) + building.Width / 2, Is.LessThanOrEqualTo(_layout.Width / 2), building.Id);
                Assert.That(Math.Abs(building.Center.Z) + building.Depth / 2, Is.LessThanOrEqualTo(_layout.Depth / 2), building.Id);

                foreach (RoadSegment segment in _layout.Roads.Segments)
                {
                    MapPoint a = _layout.Roads.PositionOf(segment.FromId);
                    MapPoint b = _layout.Roads.PositionOf(segment.ToId);
                    var center = new MapPoint((a.X + b.X) / 2, (a.Z + b.Z) / 2);
                    double width = segment.IsDriveway ? _layout.DrivewayWidth : _layout.RoadWidth;
                    bool overlaps = Overlaps(building, center, Math.Abs(a.X - b.X) + width, Math.Abs(a.Z - b.Z) + width);
                    Assert.That(overlaps, Is.False, $"{building.Id} / {segment.FromId}");
                }

                foreach (Building other in _layout.Buildings.Where(o => o != building))
                    Assert.That(Overlaps(building, other.Center, other.Width, other.Depth), Is.False, $"{building.Id} / {other.Id}");
            }
        }

        private static bool Overlaps(Building building, MapPoint center, double width, double depth)
        {
            return Math.Abs(building.Center.X - center.X) < (building.Width + width) / 2
                && Math.Abs(building.Center.Z - center.Z) < (building.Depth + depth) / 2;
        }
    }
}
