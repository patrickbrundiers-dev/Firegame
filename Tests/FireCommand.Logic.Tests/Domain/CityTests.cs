using System;
using System.Linq;
using FireCommand.Core;
using FireCommand.Domain.Incidents;
using FireCommand.Domain.Management;
using FireCommand.Domain.World;
using NUnit.Framework;

namespace FireCommand.Domain.Tests
{
    public sealed class CityTests
    {
        private readonly CityLayout _layout = City.Create();

        [Test]
        public void EveryIncidentSite_IsReachableFromStation()
        {
            Assert.That(_layout.IncidentSites, Is.Not.Empty);
            foreach (StationSite station in _layout.Stations)
                foreach (MapLocation site in _layout.IncidentSites)
                    Assert.That(_layout.Roads.FindRoute(station.RoadNodeId, site.RoadNodeId), Is.Not.Empty, site.Id);
        }

        [Test]
        public void Ids_AreUnique_AndLocationsReferToBuildings()
        {
            var buildingIds = _layout.Buildings.Select(b => b.Id).ToList();
            var all = buildingIds.Concat(_layout.Hydrants.Select(h => h.Id))
                .Concat(_layout.IncidentSites.Select(s => s.Id)).Concat(_layout.Stations.Select(s => s.Id));

            Assert.That(all, Is.Unique);
            Assert.That(_layout.IncidentSites.Select(s => s.BuildingId).Where(id => id != null), Is.SubsetOf(buildingIds));
            Assert.That(_layout.Stations.Select(s => s.BuildingId).Distinct(), Is.SubsetOf(buildingIds));
        }

        [Test]
        public void Buildings_StayOnMap_AndClearOfRoadsAndEachOther()
        {
            foreach (Building building in _layout.Buildings)
            {
                Assert.That(building.Area.West >= _layout.Area.West && building.Area.East <= _layout.Area.East, building.Id);
                Assert.That(building.Area.South >= _layout.Area.South && building.Area.North <= _layout.Area.North, building.Id);

                // Die Zufahrten einer Wache mit Halle führen absichtlich durch die Tore hinein.
                string[] ownBays = _layout.BayGroups.Where(station => station.HallId == building.Id)
                    .SelectMany(station => station.Bays).ToArray();
                foreach (RoadSegment segment in _layout.Roads.Segments
                    .Where(segment => !ownBays.Contains(segment.FromId) && !ownBays.Contains(segment.ToId)))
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

        [Test]
        public void OpenSites_AreClearOfRoadsAndBuildings()
        {
            Assert.Multiple(() => _layout.IncidentSites.Where(s => s.BuildingId == null).ToList().ForEach(AssertClear));

            void AssertClear(MapLocation site)
            {
                // Ölspur, Baum, Wasser und Wild liegen auf oder an der Straße, der Krankentransport wartet vor der Praxis. Am Gehweg arbeiten die Trupps vom Fahrbahnrand aus.
                bool isOnRoad = new[] { "location.oil", "location.tree", "location.transfer", "location.sidewalk", "location.deer", "location.flood", "location.quay" }.Any(start => site.Id.StartsWith(start, StringComparison.Ordinal));
                MapArea area = site.Area;
                foreach (Building building in _layout.Buildings)
                    Assert.That(Overlaps(building, area.Center, area.Width, area.Depth), Is.False, $"{site.Id} / {building.Id}");
                double toRoad = _layout.Roads.PointAt(_layout.Roads.NearestTo(new MapPoint(area.Center.X, area.South))).DistanceTo(
                    new MapPoint(area.Center.X, area.South));
                if (isOnRoad)
                    return;
                Assert.That(toRoad, Is.GreaterThan(_layout.RoadWidth / 2 + 6), $"{site.Id}: Platz für den Löschangriff");
            }
        }

        [Test]
        public void Water_AndTracks_AreOnlyCrossedOnBridges()
        {
            GroundArea river = _layout.Grounds.Single(ground => ground.Kind == GroundKind.River);
            Assert.That(_layout.BridgesOver(river).Count(), Is.EqualTo(5));
            foreach (MapArea barrier in _layout.Barriers)
            {
                foreach (Building building in _layout.Buildings)
                    Assert.That(Overlaps(building, barrier.Center, barrier.Width, barrier.Depth), Is.False, building.Id);
                foreach (RoadSegment segment in _layout.Roads.Segments)
                {
                    MapPoint a = _layout.Roads.PositionOf(segment.FromId);
                    MapPoint b = _layout.Roads.PositionOf(segment.ToId);
                    bool crosses = Math.Abs((a.X + b.X) / 2 - barrier.Center.X) < (Math.Abs(a.X - b.X) + _layout.RoadWidth + barrier.Width) / 2
                        && Math.Abs((a.Z + b.Z) / 2 - barrier.Center.Z) < (Math.Abs(a.Z - b.Z) + _layout.RoadWidth + barrier.Depth) / 2;
                    Assert.That(crosses, Is.False, segment.FromId);
                }
            }
        }

        [Test]
        public void Scenarios_FitTheirSites()
        {
            Assert.That(IncidentCatalog.All.Select(s => s.Id), Is.Unique);
            foreach (IncidentScenario scenario in IncidentCatalog.All.Concat(IncidentCatalog.Medical))
            {
                MapLocation site = _layout.IncidentSites.Single(s => s.Id == scenario.SiteId);
                Assert.That(site.BuildingId != null, Is.EqualTo(scenario.HasInterior), scenario.Id);
                Assert.DoesNotThrow(() => new Incident(scenario, site, new SeededRandom(1)).RaiseAlarm(), scenario.Id);
            }
        }

        [Test]
        public void Stations_MatchTheirProfiles()
        {
            Assert.That(_layout.Stations.Select(s => s.Id), Is.EquivalentTo(StationCatalog.WithPartners.Select(s => s.Id)));
            foreach (StationProfile profile in StationCatalog.WithPartners)
            {
                StationSite site = _layout.Stations.Single(s => s.Id == profile.Id);
                Assert.That(site.Bays.All(_layout.Roads.Contains), Is.True);
                Assert.That(profile.Vehicles.Count, Is.LessThanOrEqualTo(site.Bays.Count));
                Assert.That(profile.AllVehicles.Select(vehicle => profile.PlaceOf(vehicle, _layout).Bay), Is.Unique.And.All.Matches<string>(_layout.Roads.Contains));
            }

            Assert.That(StationCatalog.WithPartners.SelectMany(s => s.Squads).Select(s => s.Id), Is.Unique);
        }

        [Test]
        public void SingleDistrict_WorksWithoutNeighbours()
        {
            CityLayout west = StarterDistrict.Create();
            Assert.That(west.Area.Width, Is.EqualTo(350));
            Assert.That(west.Roads.Contains("road.accident-01"), Is.False);
        }

        private static bool Overlaps(Building building, MapPoint center, double width, double depth)
        {
            return Math.Abs(building.Center.X - center.X) < (building.Width + width) / 2
                && Math.Abs(building.Center.Z - center.Z) < (building.Depth + depth) / 2;
        }
    }
}
