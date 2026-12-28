using System;
using System.Collections.Generic;
using System.Linq;
using FireCommand.Domain.Incidents;
using FireCommand.Domain.Vehicles;
using FireCommand.Domain.World;

namespace FireCommand.Application.Dispatch
{
    /// <summary>
    /// Raumordnung einer Einsatzstelle: Wo Löschfahrzeuge, Drehleiter, Rettungsdienst und Polizei beim Eintreffen halten.
    /// Regeln und Quellen stehen in Docs/FAHRZEUGAUFSTELLUNG.md. Der Spieler kann jedes Fahrzeug danach umstellen.
    /// </summary>
    public sealed class ScenePlan
    {
        /// <summary>Abstand vor und hinter einem brennenden Gebäude, außerhalb herabfallender Teile. Davor bleibt Platz für die Drehleiter.</summary>
        public const double BesideBuilding = 20;

        /// <summary>Abstand zu einem brennenden Fahrzeug auf freier Fläche.</summary>
        public const double BesideFire = 14;

        /// <summary>Der Absperrbereich um ein Unfallfahrzeug bleibt frei von Einsatzfahrzeugen.</summary>
        public const double BesideAccident = 10;

        private const double Slot = 13;
        private const double SmallSlot = 9;
        private const double PoliceDistance = 48;

        /// <summary>Lücke zwischen zwei Fahrzeugen, damit jedes für sich wieder herausfährt.</summary>
        private const double Gap = 2;
        private const int MaxSlots = 12;

        /// <summary>Weiter weg soll kein Fahrzeug halten, sonst dauert jeder Weg mit Gerät oder Trage zu lange.</summary>
        private const double MaxDistance = 110;
        private const double SearchStep = 10;

        private readonly Incident _incident;
        private readonly RoadGraph _roads;
        private readonly MapPoint _anchor;
        private readonly double _x;
        private readonly double _z;
        private readonly double _front;
        private readonly double _back;
        private readonly Dictionary<string, (MapPoint Place, double HalfLength)> _places = new Dictionary<string, (MapPoint, double)>();

        /// <param name="arrivalHeading">Fahrtrichtung des ersten Fahrzeugs auf der Straße vor dem Einsatzort.</param>
        public ScenePlan(Incident incident, RoadGraph roads, double arrivalHeading)
        {
            _incident = incident;
            _roads = roads;
            MapPoint node = roads.PositionOf(incident.Site.RoadNodeId);
            RoadSegment road = roads.NearestTo(node, skipDriveways: true).Segment;
            MapPoint from = roads.PositionOf(road.FromId);
            MapPoint to = roads.PositionOf(road.ToId);
            double length = from.DistanceTo(to);
            _x = (to.X - from.X) / length;
            _z = (to.Z - from.Z) / length;
            if (_x * Math.Sin(arrivalHeading * Math.PI / 180) + _z * Math.Cos(arrivalHeading * Math.PI / 180) < 0)
            {
                _x = -_x;
                _z = -_z;
            }

            MapPoint middle = incident.Scenario.HasInterior ? incident.Entrance : incident.Area.Center;
            double along = (middle.X - node.X) * _x + (middle.Z - node.Z) * _z;
            _anchor = new MapPoint(node.X + _x * along, node.Z + _z * along);
            double[] corners = new[] { incident.Area.West, incident.Area.East }
                .SelectMany(x => new[] { incident.Area.South, incident.Area.North }.Select(z => (x - _anchor.X) * _x + (z - _anchor.Z) * _z)).ToArray();
            _front = corners.Max();
            _back = corners.Min();
        }

        private enum VehicleRole
        {
            Pump,
            Ladder,
            Rescue,
            Medical,
            Police,
            Command
        }

        /// <summary>Halteplatz auf der Straße. Jedes Fahrzeug behält seinen Platz im ganzen Einsatz.</summary>
        public MapPoint PlaceFor(Vehicle vehicle)
        {
            if (_places.TryGetValue(vehicle.Id, out (MapPoint Place, double HalfLength) known))
                return known.Place;

            VehicleRole role = RoleOf(vehicle.Type);
            double halfLength = vehicle.Type.Length / 2;
            MapPoint? place = null;
            // Ist ein Platz vergeben oder endet die Straße dort, rückt das Fahrzeug einen Platz weiter.
            for (int index = 0; index < MaxSlots; index++)
            {
                MapPoint next = PlaceOf(role, index, halfLength);
                if (next.DistanceTo(_anchor) > MaxDistance)
                    break;
                if (!IsFree(next, halfLength))
                    continue;
                place = next;
                break;
            }

            MapPoint chosen = place ?? NearestFreePlace(halfLength) ?? PlaceOf(role, 0, halfLength);
            _places.Add(vehicle.Id, (chosen, halfLength));
            return chosen;
        }

        private bool IsFree(MapPoint place, double halfLength) =>
            _places.Values.All(taken => taken.Place.DistanceTo(place) > taken.HalfLength + halfLength + Gap);

        /// <summary>Ist die Straße vor dem Einsatzort voll, hält das Fahrzeug in der nächsten Querstraße.</summary>
        private MapPoint? NearestFreePlace(double halfLength)
        {
            int steps = (int)(MaxDistance / SearchStep);
            return Enumerable.Range(-steps, 2 * steps + 1)
                .SelectMany(east => Enumerable.Range(-steps, 2 * steps + 1).Select(north => new MapPoint(_anchor.X + east * SearchStep, _anchor.Z + north * SearchStep)))
                .Select(point => _roads.PointAt(_roads.NearestTo(point, skipDriveways: true)))
                .Where(point => point.DistanceTo(_anchor) is > Slot and < MaxDistance && IsFree(point, halfLength))
                .OrderBy(point => point.DistanceTo(_anchor)).Select(point => (MapPoint?)point).FirstOrDefault();
        }

        /// <summary>Gibt die Plätze dieser Fahrzeuge wieder frei.</summary>
        public void Release(IEnumerable<string> vehicleIds)
        {
            foreach (string id in vehicleIds)
                _places.Remove(id);
        }

        private MapPoint PlaceOf(VehicleRole role, int index, double halfLength)
        {
            if (_incident.Scenario.IsMedical)
                return role == VehicleRole.Medical && index == 0 ? _incident.Entrance : OnRoad(_back - Slot * (index + 1));
            return _incident.Scenario.IsCasualtyTrapped ? PlaceAtAccident(role, index, halfLength) : PlaceAtFire(role, index, halfLength);
        }

        private MapPoint PlaceAtFire(VehicleRole role, int index, double halfLength)
        {
            double gap = _incident.Scenario.HasInterior ? BesideBuilding : BesideFire;
            double behind = _front + gap + halfLength;
            double before = _back - gap - halfLength;
            return OnRoad(role switch
            {
                // Vor der Einsatzstelle in Anfahrtsrichtung: Wer später kommt, fährt am Einsatzleitwagen vorbei.
                VehicleRole.Command => before - Slot - (index + 2) * SmallSlot,
                VehicleRole.Ladder => index * Slot,
                // Das erste zieht am Gebäude vorbei, das zweite bleibt davor. Dazwischen hat die Drehleiter Platz.
                VehicleRole.Pump => index % 2 == 0 ? behind + index / 2 * Slot : before - index / 2 * Slot,
                VehicleRole.Rescue => behind + Slot * (index + 1),
                // Hinter der Feuerwehr, damit niemand den Weg zur Klinik zustellt.
                VehicleRole.Medical => before - Slot - index * SmallSlot,
                _ => index % 2 == 0 ? before - PoliceDistance - index / 2 * SmallSlot : behind + PoliceDistance + index / 2 * SmallSlot
            });
        }

        private MapPoint PlaceAtAccident(VehicleRole role, int index, double halfLength)
        {
            double behind = _front + BesideAccident + halfLength;
            double before = _back - BesideAccident - halfLength;
            return OnRoad(role switch
            {
                VehicleRole.Command => before - 2 * Slot - index * SmallSlot,
                // Das erste Löschfahrzeug schirmt die Unfallstelle gegen den Verkehr ab.
                VehicleRole.Pump or VehicleRole.Ladder => before - index * Slot,
                VehicleRole.Rescue => behind + index * Slot,
                VehicleRole.Medical => behind + Slot + index * SmallSlot,
                _ => index % 2 == 0 ? before - PoliceDistance - index / 2 * SmallSlot : behind + PoliceDistance + index / 2 * SmallSlot
            });
        }

        private MapPoint OnRoad(double meters) =>
            _roads.PointAt(_roads.NearestTo(new MapPoint(_anchor.X + _x * meters, _anchor.Z + _z * meters), skipDriveways: true));

        private static VehicleRole RoleOf(VehicleType type)
        {
            if (type.IsPolice)
                return VehicleRole.Police;
            if (type.IsCommand)
                return VehicleRole.Command;
            if (type.IsMedical)
                return VehicleRole.Medical;
            if (type.HasLadder)
                return VehicleRole.Ladder;
            return type.TankLiters > 0 ? VehicleRole.Pump : VehicleRole.Rescue;
        }
    }
}
