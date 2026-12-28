using System;
using System.Collections.Generic;
using System.Linq;
using FireCommand.Application.Vehicles;
using FireCommand.Domain.World;
using FireCommand.Game.Presentation;
using Godot;

namespace FireCommand.Game.City;

/// <summary>Parkbuchten, Ampeln, Verkehrsschilder, Bushaltestellen und Vorgartenhecken entlang der Straßen.</summary>
public sealed partial class Landscape
{
    private const float BayTop = 0.052f;
    private const float BayInner = 6.2f;
    private const float BayOuter = 8.35f;
    private const float BayLength = 5.8f;
    private const float IslandLength = 1.5f;
    private const int CarsPerBay = 3;

    /// <summary>Der Gehweg weicht hinter der Parkbucht nach außen aus.</summary>
    private const float WalkOuter = 10.4f;

    private readonly StreetPlan _streets;

    private void FurnishStreets()
    {
        foreach (StreetPlan.Junction junction in _streets.Junctions.Where(junction => junction.Arms.Count > 2))
        {
            foreach (StreetPlan.Arm arm in junction.Arms)
                AddTrafficControl(junction, arm);
        }

        foreach (StationSignal signal in StationSignal.CreateAll(_layout))
        {
            foreach (StopLine line in signal.StopLines)
                AddStationSignal(signal.StationId, line);
        }

        foreach (StreetPlan.Street street in _streets.Streets.Where(street => street.Kind is RoadKind.Main or RoadKind.Side))
        {
            foreach (float side in new[] { -1f, 1f })
            {
                if (street.Kind == RoadKind.Main)
                    AddBusStop(street, side);
                AddParkingBays(street, side);
            }
        }

        foreach (Building house in _layout.Buildings.Where(building => building.Kind == BuildingKind.House))
            AddFrontHedge(house);
    }

    /// <summary>Längsparkplätze neben der Fahrbahn, wo zwischen Straße und Grundstücken Platz ist. Auf der Fahrbahn selbst parkt niemand.</summary>
    private void AddParkingBays(StreetPlan.Street street, float side)
    {
        const float length = CarsPerBay * BayLength + IslandLength * 2;
        float at = street.Begin + 8;
        while (at + length < street.End - 8)
        {
            if (!IsRoomBeside(street, side, at, length, BayInner + 0.6f, WalkOuter))
            {
                at += 2;
                continue;
            }

            if (_random.NextDouble() < 0.8)
                AddParkingBay(street, side, at, length);
            at += length + 5;
        }
    }

    /// <summary>Ist der Streifen neben einem geraden Straßenstück innerhalb der Karte frei?</summary>
    private bool IsRoomBeside(StreetPlan.Street street, float side, float at, float length, float inner, float outer)
    {
        Vector2 ahead = street.DirectionAt(at);
        if (Mathf.Max(Mathf.Abs(ahead.X), Mathf.Abs(ahead.Y)) < 0.9999f || !ahead.IsEqualApprox(street.DirectionAt(at + length)))
            return false;
        for (float along = 0; along <= length; along += 1.5f)
        {
            foreach (float aside in new[] { inner, (inner + outer) / 2, outer })
            {
                MapPoint point = OnMap(street.At(at + along, side * aside));
                if (!GroundPlan.Contains(_layout.Area, point, -6) || !_plan.IsFree(point, 6, 1))
                    return false;
            }
        }

        return true;
    }

    private void AddParkingBay(StreetPlan.Street street, float side, float at, float length)
    {
        Ribbon(street, side, CityMaterials.Curb, BayTop - 0.006f, at, at + length, BayInner - 0.2f, BayOuter + 0.2f);
        Ribbon(street, side, CityMaterials.Setts, BayTop, at + IslandLength, at + length - IslandLength, BayInner - 0.04f, BayOuter);
        Ribbon(street, side, CityMaterials.Paving, BayTop - 0.010f, at - 2, at + length + 2, BayOuter + 0.1f, WalkOuter);
        foreach (float island in new[] { at, at + length - IslandLength })
        {
            Ribbon(street, side, CityMaterials.Grass, BayTop + 0.02f, island + 0.15f, island + IslandLength - 0.15f, BayInner + 0.05f, BayOuter - 0.05f);
            _plan.IslandTrees.Add(OnMap(street.At(island + IslandLength / 2, side * (BayInner + BayOuter) / 2)));
        }

        for (int i = 0; i <= CarsPerBay; i++)
        {
            float line = at + IslandLength + i * BayLength;
            Ribbon(street, side, CityMaterials.Marking, BayTop + 0.006f, line - 0.05f, line + 0.05f, BayInner, BayOuter);
        }

        Vector2 ahead = street.DirectionAt(at);
        bool alongX = Mathf.Abs(ahead.X) > 0.5f;
        for (int i = 0; i < CarsPerBay; i++)
        {
            if (_random.NextDouble() > 0.72)
                continue;

            MapPoint car = OnMap(street.At(at + IslandLength + (i + 0.5f) * BayLength, side * (BayInner + BayOuter) / 2));
            // Rechtsverkehr: Autos stehen in Fahrtrichtung. Links der Laufrichtung kommt der Gegenverkehr.
            Vector2 heading = side < 0 ? ahead : -ahead;
            _scatter.Add("Auto" + _random.Next(CarKinds * CityBuilder.CarColors.Length), car.ToWorld(BayTop), Mathf.Atan2(-heading.X, heading.Y));
            _solids.Add(alongX ? new MapArea(car, CarModel.Length, CarModel.Width) : new MapArea(car, CarModel.Width, CarModel.Length));
        }

        ReserveBeside(street, side, at, length, BayInner, WalkOuter);
    }

    private void ReserveBeside(StreetPlan.Street street, float side, float at, float length, float inner, float outer)
    {
        Vector2 a = street.At(at, side * inner);
        Vector2 b = street.At(at + length, side * outer);
        _plan.Reserve(new MapArea(OnMap((a + b) / 2), Math.Abs(a.X - b.X), Math.Abs(a.Y - b.Y)));
    }

    /// <summary>Streifen neben der Straße, auf der rechten (-1) oder linken (1) Seite in Laufrichtung.</summary>
    private void Ribbon(StreetPlan.Street street, float side, Material material, float top, float from, float to, float inner, float outer)
    {
        float right = Mathf.Min(side * inner, side * outer);
        float left = Mathf.Max(side * inner, side * outer);
        _surfaces.Quad(material, OnMap(street.At(from, right)).ToWorld(top), OnMap(street.At(to, right)).ToWorld(top),
            OnMap(street.At(to, left)).ToWorld(top), OnMap(street.At(from, left)).ToWorld(top));
    }

    /// <summary>Höchstens eine Haltestelle je Straßenzug und Seite: Wartehäuschen, Bank und das H-Schild.</summary>
    private void AddBusStop(StreetPlan.Street street, float side)
    {
        const float length = 9;
        for (float at = street.Begin + 22; at + length < street.End - 14; at += 3)
        {
            if (!IsRoomBeside(street, side, at, length, BayInner + 0.6f, WalkOuter))
                continue;

            Vector2 ahead = street.DirectionAt(at);
            Vector3 along = OnMap(ahead).ToWorld();
            Vector3 towardsRoad = OnMap(street.At(at) - street.At(at, side)).ToWorld();
            Ribbon(street, side, CityMaterials.Slabs, BayTop - 0.008f, at, at + length, BayInner + 0.1f, WalkOuter);
            Ribbon(street, side, CityMaterials.White, BayTop, at, at + length, BayInner + 0.35f, BayInner + 0.65f);
            Vector3 center = OnMap(street.At(at + length / 2, side * 9.4f)).ToWorld();
            AddShelter(center, along, towardsRoad, 4.6f);
            AddStopSign(OnMap(street.At(at + 0.7f, side * 7)).ToWorld(), along);
            ReserveBeside(street, side, at, length, BayInner, WalkOuter);
            bool alongX = Mathf.Abs(ahead.X) > 0.5f;
            _solids.Add(new MapArea(center.ToMap(), alongX ? 4.6 : 1.5, alongX ? 1.5 : 4.6));
            return;
        }
    }

    /// <summary>Wartehäuschen aus Glas mit Bank, zur Straße hin offen.</summary>
    private void AddShelter(Vector3 center, Vector3 along, Vector3 towardsRoad, float width)
    {
        const float height = 2.45f;
        const float half = 0.75f;
        void Part(Material material, float x, float y, float z, float sizeX, float sizeY, float sizeZ) =>
            _surfaces.Box(material, center + along * x + towardsRoad * z + Vector3.Up * y, along, Vector3.Up, new Vector3(sizeX, sizeY, sizeZ));

        Part(CityMaterials.Anthracite, 0, height + 0.06f, 0.05f, width + 0.3f, 0.14f, half * 2 + 0.3f);
        foreach (float edge in new[] { -1f, 0, 1f })
            Part(CityMaterials.Anthracite, edge * width / 2, height / 2, -half, 0.09f, height, 0.09f);
        foreach (float edge in new[] { -1f, 1f })
        {
            Part(CityMaterials.Anthracite, edge * width / 2, height / 2, half - 0.35f, 0.07f, height, 0.07f);
            Part(CityMaterials.ShelterGlass, edge * width / 2, height / 2 + 0.1f, -0.15f, 0.03f, height - 0.5f, half * 1.5f);
        }

        Part(CityMaterials.ShelterGlass, 0, height / 2 + 0.1f, -half, width, height - 0.5f, 0.03f);
        Part(CityMaterials.Door, -0.4f, 0.48f, -half + 0.4f, width * 0.6f, 0.07f, 0.42f);
        Part(CityMaterials.Anthracite, -0.4f, 0.23f, -half + 0.4f, width * 0.5f, 0.45f, 0.08f);

        // Leuchtkasten mit Plakat
        Part(CityMaterials.Anthracite, width / 2 - 0.05f, 1.25f, 0, 0.16f, 1.9f, 1.2f);
        Part(CityMaterials.Lamp, width / 2 - 0.05f, 1.3f, 0, 0.18f, 1.6f, 1.0f);
    }

    /// <summary>Gelbe Scheibe mit grünem Rand und H.</summary>
    private void AddStopSign(Vector3 place, Vector3 along)
    {
        Vector3 across = along.Cross(Vector3.Up);
        _surfaces.Box(CityMaterials.Metal, place + Vector3.Up * 1.35f, new Vector3(0.08f, 2.7f, 0.08f));
        Vector3 center = place + Vector3.Up * 2.75f;
        foreach ((Material material, float radius, float depth) in new[] { (CityMaterials.ShutterGreen, 0.42f, 0.05f), (CityMaterials.CraneYellow, 0.34f, 0.07f) })
            _surfaces.Lathe(material, center - along * depth / 2, along, 16, false, new Vector2(0.01f, 0), new Vector2(radius, 0), new Vector2(radius, depth), new Vector2(0.01f, depth));
        foreach (float x in new[] { -0.11f, 0.11f })
            _surfaces.Box(CityMaterials.ShutterGreen, center + across * x, across, Vector3.Up, new Vector3(0.07f, 0.36f, 0.09f));
        _surfaces.Box(CityMaterials.ShutterGreen, center, across, Vector3.Up, new Vector3(0.2f, 0.07f, 0.09f));
        Box(CityMaterials.White, place.ToMap().X, place.ToMap().Z, 1.6f, 0.4, 0.4, 0.55f);
        _solids.Add(new MapArea(place.ToMap(), 0.2, 0.2));
    }

    /// <summary>Ampel, „Vorfahrt gewähren“ oder Vorfahrtstraße, je nach Kreuzung. Der Mast steht rechts der ankommenden Fahrzeuge.</summary>
    private void AddTrafficControl(StreetPlan.Junction junction, StreetPlan.Arm arm)
    {
        if (arm.Kind == RoadKind.Pedestrian || junction.Arms.All(other => other.Kind != RoadKind.Main))
            return;

        float half = StreetPlan.SizeOf(arm.Kind, StreetPlan.Layer.Road).Half;
        Vector3 At(float along, float left) => OnMap(junction.Center + arm.Direction * along + arm.Left * left).ToWorld();
        Vector3 left = OnMap(arm.Left).ToWorld();
        Vector3 outward = OnMap(arm.Direction).ToWorld();
        Vector3 pole = At(arm.Cut + 1.4f, Mathf.Max(half, 6) + 0.6f);
        if (!GroundPlan.Contains(_layout.Area, pole.ToMap(), 0) || _layout.Hydrants.Any(hydrant => hydrant.Position.DistanceTo(pole.ToMap()) < 0.8))
            return;

        _solids.Add(new MapArea(pole.ToMap(), 0.25, 0.25));
        if (!StreetBuilder.HasSignals(junction))
        {
            _surfaces.Box(CityMaterials.Metal, pole + Vector3.Up * 1.25f, new Vector3(0.07f, 2.5f, 0.07f));
            Vector3 sign = pole + Vector3.Up * 2.55f + outward * 0.05f;
            if (arm.Kind == RoadKind.Main)
                AddPrioritySign(sign, left, outward);
            else
                AddGiveWaySign(sign, left, outward);
            return;
        }

        Signals.AddJunction(junction.NodeId);
        bool isFirstPhase = Mathf.Abs(arm.Direction.X) > 0.7f;
        AddSignalMast(pole, half - 1.6f, left, outward, (place, color) => Signals.AddLamp(place, left, outward, color, isFirstPhase));
    }

    /// <summary>Ampel vor der Ausfahrt einer Feuerwache mit eigener Haltlinie. Sie zeigt nur Gelb und Rot, sonst ist sie dunkel.</summary>
    private void AddStationSignal(string stationId, StopLine line)
    {
        float half = StreetPlan.SizeOf(_layout.Roads.KindOf(_layout.Roads.NearestTo(line.Position, true).Segment), StreetPlan.Layer.Road).Half;
        var center = new VehiclePose(new VehiclePose(line.Position, line.HeadingDegrees).Local(0, -DrivingPath.LaneOffset), line.HeadingDegrees);
        Vector3 origin = center.Position.ToWorld();
        Vector3 right = center.Local(0, 1).ToWorld() - origin;
        Vector3 outward = center.Local(-1, 0).ToWorld() - origin;

        Vector3 middle = origin + right * half / 2 + Vector3.Up * StreetBuilder.StopLineTop;
        Vector3 across = right * (half - 0.3f) / 2;
        Vector3 along = outward * 0.225f;
        _surfaces.Quad(CityMaterials.Marking, middle + across + along, middle + across - along, middle - across - along, middle - across + along);

        Vector3 pole = origin + right * (Mathf.Max(half, 6) + 0.6f) - outward * 0.8f;
        _solids.Add(new MapArea(pole.ToMap(), 0.25, 0.25));
        AddSignalMast(pole, half - 1.6f, right, outward, (place, color) =>
        {
            if (color < 2)
                Signals.AddStationLamp(stationId, place, outward, color);
        });
    }

    /// <summary>Peitschenmast mit Ausleger über der ankommenden Spur, dazu ein Signalgeber am Mast.</summary>
    private void AddSignalMast(Vector3 pole, float reach, Vector3 right, Vector3 outward, Action<Vector3, int> addLamp)
    {
        const float height = 5.6f;
        _surfaces.Box(CityMaterials.Metal, pole + Vector3.Up * height / 2, new Vector3(0.16f, height, 0.16f));
        _surfaces.Box(CityMaterials.Metal, pole + Vector3.Up * height - right * reach / 2, right, Vector3.Up, new Vector3(reach, 0.12f, 0.12f));
        AddSignalHead(pole - right * reach + Vector3.Up * (height - 0.35f), right, outward, addLamp);
        AddSignalHead(pole + Vector3.Up * 2.9f, right, outward, addLamp);
    }

    private void AddSignalHead(Vector3 center, Vector3 right, Vector3 outward, Action<Vector3, int> addLamp)
    {
        _surfaces.Box(CityMaterials.Dark, center + outward * 0.12f, right, Vector3.Up, new Vector3(0.36f, 1.02f, 0.22f));
        _surfaces.Box(CityMaterials.White, center + outward * 0.02f, right, Vector3.Up, new Vector3(0.62f, 1.3f, 0.03f));
        for (int lamp = 0; lamp < 3; lamp++)
        {
            Vector3 place = center + outward * 0.24f + Vector3.Up * (0.32f - lamp * 0.32f);
            _surfaces.Box(CityMaterials.Anthracite, place, right, Vector3.Up, new Vector3(0.26f, 0.26f, 0.03f));
            addLamp(place + outward * 0.02f, lamp);
        }
    }

    /// <summary>Leuchtende Lampen aller Ampeln, vom Spiel nach Phasen geschaltet.</summary>
    public TrafficSignals Signals { get; } = new();

    /// <summary>Auf der Spitze stehendes weißes Quadrat mit gelbem Kern.</summary>
    private void AddPrioritySign(Vector3 center, Vector3 right, Vector3 outward)
    {
        Vector3 diagonal = (right + Vector3.Up).Normalized();
        Vector3 up = (Vector3.Up - right).Normalized();
        _surfaces.Box(CityMaterials.White, center, diagonal, up, new Vector3(0.6f, 0.6f, 0.03f));
        _surfaces.Box(CityMaterials.CraneYellow, center + outward * 0.02f, diagonal, up, new Vector3(0.42f, 0.42f, 0.03f));
    }

    /// <summary>Weißes Dreieck mit rotem Rand, Spitze nach unten.</summary>
    private void AddGiveWaySign(Vector3 center, Vector3 right, Vector3 outward)
    {
        // Von der Straße aus gesehen liegt rechts, was vom Mast aus links liegt.
        void Triangle(Material material, float size, float offset)
        {
            Vector3 a = center + outward * offset + right * size * 0.5f + Vector3.Up * size * 0.3f;
            Vector3 b = center + outward * offset - right * size * 0.5f + Vector3.Up * size * 0.3f;
            Vector3 tip = center + outward * offset + Vector3.Down * size * 0.57f;
            _surfaces.Quad(material, tip, a, b, b);
            _surfaces.Quad(CityMaterials.Metal, tip - outward * 0.01f, b - outward * 0.01f, a - outward * 0.01f, a - outward * 0.01f);
        }

        Triangle(CityMaterials.Red, 0.95f, 0.02f);
        Triangle(CityMaterials.White, 0.58f, 0.045f);
    }

    /// <summary>Niedrige Hecke zwischen Vorgarten und Gehweg mit Lücken für Weg und Einfahrt. An Einsatzorten bleibt der Zugang offen.</summary>
    private void AddFrontHedge(Building house)
    {
        if (_layout.IncidentSites.Any(site => site.BuildingId == house.Id) || _random.Next(4) == 0)
            return;

        bool roadIsSouth = GroundPlan.IsRoadSouthOf(_layout, house);
        double road = _plan.RoadLineOf(house);
        double z = road + (roadIsSouth ? 10.8 : -10.8);
        double wall = roadIsSouth ? house.Area.South : house.Area.North;
        if (Math.Abs(wall - z) < 1.8)
            return;

        const double piece = 1.4;
        for (double x = house.Area.West - 2.8 + piece / 2; x < house.Area.East + 2; x += piece)
        {
            var place = new MapPoint(x, z);
            if (!_plan.IsFree(place, 9, 1))
                continue;
            Box(CityMaterials.Hedge, x, z, 0.45f, piece, 0.6, 0.9f);
            _solids.Add(new MapArea(place, piece, 0.6));
        }
    }

    private static MapPoint OnMap(Vector2 point) => new(point.X, point.Y);
}
