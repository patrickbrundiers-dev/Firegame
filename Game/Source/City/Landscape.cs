using System;
using System.Collections.Generic;
using System.Linq;
using FireCommand.Domain.World;
using FireCommand.Game.Incidents;
using FireCommand.Game.Presentation;
using Godot;

namespace FireCommand.Game.City;

/// <summary>
/// Gelände und alles, was darauf steht, ohne ein Gebäude zu sein: Wiese, Fluss mit Brücken, Plätze, Parkplätze,
/// Sportplatz, Hafen und Gleise. Lagen sind Kartenkoordinaten, Norden ist +Z.
/// </summary>
public sealed partial class Landscape
{
    private const string LandingSite = "location.quay";
    internal const float WaterLevel = -1.7f;

    /// <summary>Breite der Kiesböschung außerhalb der Stadt.</summary>
    internal const float BankWidth = 4.5f;
    private const float GroundTop = 0.016f;
    private const float MarkingTop = 0.030f;
    private const float ContainerLength = 12.2f;
    private const float ContainerWidth = 2.44f;
    private const float ContainerHeight = 2.6f;
    private const double CarSpacing = 2.7;
    private const double BayDepth = 5.2;

    /// <summary>Um einen Einsatzort auf einem Parkplatz bleibt Platz für Trupps und Fahrzeuge.</summary>
    private const double SiteClearance = 7;

    private readonly CityLayout _layout;
    private readonly GroundPlan _plan;
    private readonly double _surroundings;
    private readonly SurfaceBuilder _surfaces = new();
    private readonly Scatter _scatter = new();
    private readonly List<MapArea> _solids = new();
    private readonly Node3D _signs = new() { Name = "Schilder" };
    private readonly Random _random = new(Seed);
    private const int Seed = 144;

    /// <param name="surroundings">So weit reicht die Wiese über den Kartenrand hinaus.</param>
    public Landscape(CityLayout layout, GroundPlan plan, float surroundings)
    {
        _layout = layout;
        _plan = plan;
        _surroundings = surroundings;
        _streets = new StreetPlan(layout);
    }

    /// <summary>Gewässer und Bauwerke, die Personen und Fahrzeugen im Weg stehen. Gefüllt nach <see cref="Build"/>.</summary>
    public IReadOnlyList<MapArea> Solids => _solids;

    public Node3D Build()
    {
        _solids.AddRange(_layout.Barriers);
        RegisterCars();
        AddMeadow();
        foreach (GroundArea ground in _layout.Grounds)
        {
            switch (ground.Kind)
            {
                case GroundKind.River:
                    AddRiver(ground);
                    break;
                case GroundKind.Pond:
                    AddPond(ground.Area);
                    break;
                case GroundKind.Plaza:
                    AddPlaza(ground);
                    break;
                case GroundKind.CarPark:
                    AddCarPark(ground.Area);
                    break;
                case GroundKind.SportsField:
                    AddSportsField(ground.Area);
                    break;
                case GroundKind.ContainerYard:
                    AddContainerYard(ground.Area);
                    break;
                case GroundKind.Railway:
                    AddRailway(ground.Area);
                    break;
                case GroundKind.Tramway:
                    AddTramway(ground.Area);
                    break;
                case GroundKind.Allotments:
                    AddAllotments(ground.Area);
                    break;
                case GroundKind.Field:
                    AddField(ground.Area);
                    break;
                case GroundKind.Farmyard:
                    AddFarmyard(ground.Area);
                    break;
                case GroundKind.AlarmParking:
                    AddAlarmParking(ground.Area);
                    break;
                case GroundKind.Forest:
                    _solids.AddRange(ThicketOf(ground.Area));
                    break;
                case GroundKind.FuelStation:
                    AddFuelStation(ground.Area);
                    break;
            }
        }

        foreach ((MapArea garden, bool houseIsSouth) in _plan.Gardens)
            AddGarden(garden, houseIsSouth);
        FurnishStreets();

        var root = new Node3D { Name = "Gelaende" };
        MeshInstance3D surfaces = _surfaces.Build("Flaechen");
        ShadowCaster.Simplify(surfaces, lowest: 0.12f);
        root.AddChild(surfaces);
        root.AddChild(_scatter.Build("ParkendeAutos"));
        root.AddChild(_signs);
        root.AddChild(Signals);
        return root;
    }

    private void RegisterCars()
    {
        for (int i = 0; i < CarKinds * CityBuilder.CarColors.Length; i++)
        {
            CarModel car = CarModel.Create(CarModel.Paint(CityBuilder.CarColors[i % CityBuilder.CarColors.Length]), i);
            var mesh = (Mesh)car.Mesh.Duplicate();
            for (int part = 0; part < mesh.GetSurfaceCount(); part++)
                mesh.SurfaceSetMaterial(part, car.GetSurfaceOverrideMaterial(part) ?? car.Mesh.SurfaceGetMaterial(part));
            _scatter.Register("Auto" + i, mesh);
            car.Free();
        }
    }

    private const int CarKinds = 3;

    private (double West, double East, double South, double North) Outer => (
        _layout.Area.West - _surroundings, _layout.Area.East + _surroundings, _layout.Area.South - _surroundings, _layout.Area.North + _surroundings);

    /// <summary>Die Wiese lässt nur den Fluss frei, der tiefer liegt.</summary>
    /// <summary>Dichter Wald, durch den niemand geht. Um einen Einsatzort bleibt eine Lichtung frei.</summary>
    private IEnumerable<MapArea> ThicketOf(MapArea forest)
    {
        MapArea Between(double west, double east, double south, double north) => new(new MapPoint((west + east) / 2, (south + north) / 2), east - west, north - south);
        if (_plan.ClearingIn(forest) is not { } clearing)
            return new[] { forest };
        return new[]
        {
            Between(forest.West, clearing.West, forest.South, forest.North),
            Between(clearing.West, forest.East, forest.South, clearing.South),
            Between(clearing.West, forest.East, clearing.North, forest.North)
        }.Where(area => area.Width > 0.5 && area.Depth > 0.5);
    }

    private void AddMeadow()
    {
        double south = Outer.South;
        foreach (MapArea river in _layout.Grounds.Where(ground => ground.Kind == GroundKind.River).Select(ground => ground.Area).OrderBy(area => area.South))
        {
            Floor(CityMaterials.Grass, Outer.West, Outer.East, south, river.South, 0);
            south = river.North;
        }

        Floor(CityMaterials.Grass, Outer.West, Outer.East, south, Outer.North, 0);
    }

    private void AddRiver(GroundArea river)
    {
        MapArea area = river.Area;
        Floor(CityMaterials.Water, Outer.West, Outer.East, area.South, area.North, WaterLevel);

        // In der Stadt fasst eine Kaimauer den Fluss ein, außerhalb ein Ufer aus Kies.
        double cityWest = NorthDistrict.QuayWest;
        foreach ((double edge, int inward) in new[] { (area.South, 1), (area.North, -1) })
        {
            foreach ((double west, double east) in new[] { (Outer.West, cityWest), (area.East, Outer.East) })
            {
                Vector3 topA = At(inward > 0 ? east : west, edge, 0);
                Vector3 topB = At(inward > 0 ? west : east, edge, 0);
                Vector3 inside = At(0, inward * BankWidth, WaterLevel - 0.3f) - At(0, 0, 0);
                _surfaces.Quad(CityMaterials.Shore, topA + inside, topB + inside, topB, topA);
            }

            double middle = (cityWest + area.East) / 2;
            double length = area.East - cityWest;
            Box(CityMaterials.Sandstone, middle, edge - inward * 0.3, (WaterLevel - 0.5f) / 2, length, 0.6, -WaterLevel + 0.5f);
            foreach ((double west, double east) in GapsBetweenBridges(river, cityWest, area.East))
            {
                Box(CityMaterials.Curb, (west + east) / 2, edge - inward * 0.3, 0.09f, east - west, 0.8, 0.2f);
                AddQuayRailing(west, east, edge, inward);
            }
        }

        foreach (double x in _layout.BridgesOver(river))
            AddBridge(x, area);
    }

    /// <summary>Geländer auf der Kaimauer. Am Bootssteg ist es unterbrochen.</summary>
    private void AddQuayRailing(double west, double east, double edge, int inward)
    {
        double at = edge - inward * 0.3;
        MapLocation landing = _layout.IncidentSites.FirstOrDefault(site => site.Id.StartsWith(LandingSite, StringComparison.Ordinal)
            && site.Area.Center.X > west && site.Area.Center.X < east && Math.Abs(site.Area.Center.Z - edge) < 5);
        if (landing == null)
        {
            AddRailing(west, east, at, true);
            return;
        }

        double x = landing.Area.Center.X;
        AddRailing(west, x - 1.1, at, true);
        AddRailing(x + 1.1, east, at, true);
        Node3D pier = SiteModels.CreateLanding(WaterLevel);
        pier.Position = At(x, edge, 0);
        _signs.AddChild(pier);
    }

    private IEnumerable<(double West, double East)> GapsBetweenBridges(GroundArea river, double west, double east)
    {
        double half = _layout.BridgeWidth / 2;
        foreach (double bridge in _layout.BridgesOver(river).Where(x => x > west))
        {
            yield return (west, bridge - half);
            west = bridge + half;
        }

        yield return (west, east);
    }

    private void AddBridge(double x, MapArea river)
    {
        double width = _layout.BridgeWidth;
        double length = river.Depth + 1.2;
        double z = river.Center.Z;
        Box(CityMaterials.Curb, x, z, -0.36f, width, length, 0.7f);
        foreach (double side in new[] { -1.0, 1 })
        {
            double edge = x + side * (width / 2 - 0.25);
            Box(CityMaterials.Sandstone, edge, z, -0.25f, 0.6, length, 1.0f);
            AddRailing(z - length / 2, z + length / 2, edge, false);
        }

        foreach (double pier in new[] { -river.Depth / 6, river.Depth / 6 })
            Box(CityMaterials.Sandstone, x, z + pier, (WaterLevel - 1.5f) / 2 - 0.3f, width - 1, 1.6, -WaterLevel + 1.5f);
    }

    /// <summary>Geländer mit Pfosten und zwei Holmen.</summary>
    private void AddRailing(double from, double to, double at, bool alongX)
    {
        const float height = 1.1f;
        double length = to - from;
        double middle = (from + to) / 2;
        foreach (float y in new[] { height, height * 0.55f })
            Box(CityMaterials.Anthracite, alongX ? middle : at, alongX ? at : middle, y, alongX ? length : 0.07, alongX ? 0.07 : length, 0.07f);
        int posts = Math.Max(2, (int)(length / 2.4));
        for (int i = 0; i <= posts; i++)
        {
            double place = from + length * i / posts;
            Box(CityMaterials.Anthracite, alongX ? place : at, alongX ? at : place, height / 2 + 0.1f, 0.08, 0.08, height);
        }
    }

    /// <summary>Ovaler Teich mit Kiesrand, aus schmalen Streifen zusammengesetzt.</summary>
    private void AddPond(MapArea pond)
    {
        void Oval(Material material, double margin, float top)
        {
            const int strips = 40;
            double halfWidth = pond.Width / 2 + margin;
            double halfDepth = pond.Depth / 2 + margin;
            double Reach(double x)
            {
                double share = x / halfWidth;
                // Eine leichte Welle nimmt dem Ufer die gezirkelte Form.
                return halfDepth * Math.Sqrt(Math.Max(0, 1 - share * share)) * (0.95 + 0.05 * Math.Cos(share * 7));
            }

            for (int i = 0; i < strips; i++)
            {
                double west = -halfWidth * Math.Cos(Math.PI * i / strips);
                double east = -halfWidth * Math.Cos(Math.PI * (i + 1) / strips);
                double a = Math.Max(Reach(west), 0.02);
                double b = Math.Max(Reach(east), 0.02);
                MapPoint c = pond.Center;
                _surfaces.Quad(material, At(c.X + west, c.Z - a, top), At(c.X + east, c.Z - b, top), At(c.X + east, c.Z + b, top), At(c.X + west, c.Z + a, top));
            }
        }

        Oval(CityMaterials.Shore, 1.6, GroundTop);
        Oval(CityMaterials.Water, 0, MarkingTop);
    }

    private void AddPlaza(GroundArea ground)
    {
        MapArea area = ground.Area;
        Floor(ground.Id == NorthDistrict.Schoolyard ? CityMaterials.Lot : CityMaterials.Cobbles, area, GroundTop);
        switch (ground.Id)
        {
            case NorthDistrict.MarketSquare:
                AddFountain(area.West + 40, area.South + 26);
                for (int i = 0; i < 7; i++)
                    AddMarketStall(area.West + 8 + i % 4 * 7.5, area.South + 34 + i / 4 * 8, i);
                break;
            case VillageDistrict.VillageSquare:
                AddFountain(area.West + 9, area.Center.Z);
                AddMaypole(area.East - 9, area.Center.Z + 3);
                break;
            case NorthDistrict.Schoolyard:
                AddCourt(new MapArea(new MapPoint(area.West + 13, area.Center.Z - 1), 18, 12));
                break;
        }
    }

    private void AddFountain(double x, double z)
    {
        const double size = 6;
        foreach (double side in new[] { -1.0, 1 })
        {
            Box(CityMaterials.Sandstone, x, z + side * size / 2, 0.35f, size + 0.5, 0.5, 0.7f);
            Box(CityMaterials.Sandstone, x + side * size / 2, z, 0.35f, 0.5, size + 0.5, 0.7f);
        }

        Floor(CityMaterials.Water, x - size / 2, x + size / 2, z - size / 2, z + size / 2, 0.5f);
        _surfaces.Lathe(CityMaterials.Sandstone, At(x, z, 0), Vector3.Up, 16, true,
            new Vector2(0.7f, 0), new Vector2(0.35f, 0.9f), new Vector2(0.3f, 1.7f), new Vector2(1.5f, 2.1f), new Vector2(1.5f, 2.3f), new Vector2(0.25f, 2.25f),
            new Vector2(0.2f, 3.1f), new Vector2(0.01f, 3.3f));
        _solids.Add(new MapArea(new MapPoint(x, z), size + 0.6, size + 0.6));
    }

    private void AddMarketStall(double x, double z, int variant)
    {
        const double width = 4;
        const double depth = 2.6;
        foreach (double dx in new[] { -width / 2, width / 2 })
        {
            foreach (double dz in new[] { -depth / 2, depth / 2 })
                Box(CityMaterials.Metal, x + dx, z + dz, 1.15f, 0.08, 0.08, 2.3f);
        }

        Box(CityMaterials.Door, x, z - 0.6, 0.45f, width - 0.3, 0.9, 0.9f);
        for (int i = 0; i < 6; i++)
            Box(CityMaterials.Awning(variant + i), x - width / 2 + 0.55 + i * 0.58, z - 0.6, 1.0f, 0.45, 0.6, 0.22f);
        foreach (float side in new[] { -1f, 1f })
        {
            Vector3 up = new Vector3(0, 1, side * 0.45f).Normalized();
            _surfaces.Box(CityMaterials.Awning(variant), At(x, z, 2.55f) + Vector3.Back * side * 0.78f, Vector3.Right, up, new Vector3((float)width + 0.5f, 0.06f, 1.75f));
        }

        _solids.Add(new MapArea(new MapPoint(x, z), width, depth));
    }

    /// <summary>Aufgemaltes Spielfeld auf dem Schulhof.</summary>
    private void AddCourt(MapArea court)
    {
        Outline(court, 0.1);
        Line(court.Center.X, court.Center.Z, 0.1, court.Depth);
        Circle(court.Center, 1.8, 0.1);
        foreach (double x in new[] { court.West, court.East })
        {
            Box(CityMaterials.Metal, x, court.Center.Z, 1.6f, 0.14, 0.14, 3.2f);
            Box(CityMaterials.White, x, court.Center.Z, 3.2f, 0.08, 1.7, 1.0f);
        }
    }

    /// <summary>Stellplätze an beiden Längsseiten, dazwischen die Fahrgasse.</summary>
    private void AddCarPark(MapArea area)
    {
        Floor(CityMaterials.Curb, area.West - 0.2, area.East + 0.2, area.South - 0.2, area.North + 0.2, GroundTop - 0.004f);
        Floor(CityMaterials.Lot, area, GroundTop + 0.006f);
        bool alongX = area.Width >= area.Depth;
        double length = alongX ? area.Width : area.Depth;
        double across = (alongX ? area.Depth : area.Width) / 2 - BayDepth / 2 - 0.3;
        List<MapArea> sites = _layout.IncidentSites.Where(site => site.BuildingId == null).Select(site => site.Area).ToList();
        int bays = (int)((length - 3) / CarSpacing);
        foreach (int side in new[] { -1, 1 })
        {
            for (int bay = 0; bay <= bays; bay++)
            {
                double along = (bay - bays / 2.0) * CarSpacing;
                MapPoint Place(double at) => alongX
                    ? new MapPoint(area.Center.X + at, area.Center.Z + side * across)
                    : new MapPoint(area.Center.X + side * across, area.Center.Z + at);
                MapPoint line = Place(along);
                if (IsNear(line))
                    continue;
                Line(line.X, line.Z, alongX ? 0.12 : BayDepth, alongX ? BayDepth : 0.12);
                MapPoint car = Place(along + CarSpacing / 2);
                if (bay == bays || IsNear(car) || _random.NextDouble() > 0.62)
                    continue;

                float angle = (alongX ? 0 : Mathf.Pi / 2) + (_random.Next(2) == 0 ? 0 : Mathf.Pi);
                _scatter.Add("Auto" + _random.Next(CarKinds * CityBuilder.CarColors.Length), At(car.X, car.Z, GroundTop), angle);
                _solids.Add(alongX ? new MapArea(car, CarModel.Width, CarModel.Length) : new MapArea(car, CarModel.Length, CarModel.Width));
            }
        }

        bool IsNear(MapPoint point) => sites.Any(site => point.X > site.West - SiteClearance && point.X < site.East + SiteClearance
            && point.Z > site.South - SiteClearance * 3 && point.Z < site.North + SiteClearance);
    }

    private void AddSportsField(MapArea area)
    {
        // Rasen in Bahnen, wie ihn ein Mäher hinterlässt
        const int stripes = 12;
        double stripe = area.Width / stripes;
        for (int i = 0; i < stripes; i++)
            Floor(i % 2 == 0 ? CityMaterials.Pitch : CityMaterials.PitchLight, area.West + i * stripe, area.West + (i + 1) * stripe, area.South, area.North, GroundTop);

        var field = new MapArea(area.Center, area.Width - 6, area.Depth - 5);
        Outline(field, 0.14);
        Line(field.Center.X, field.Center.Z, 0.14, field.Depth);
        Circle(field.Center, 7, 0.14);
        foreach (int side in new[] { -1, 1 })
        {
            double goal = field.Center.X + side * field.Width / 2;
            Outline(new MapArea(new MapPoint(goal - side * 6, field.Center.Z), 12, 26), 0.14);
            Outline(new MapArea(new MapPoint(goal - side * 2.2, field.Center.Z), 4.4, 13), 0.14);
            foreach (double post in new[] { -3.6, 3.6 })
                Box(CityMaterials.White, goal, field.Center.Z + post, 1.2f, 0.12, 0.12, 2.4f);
            Box(CityMaterials.White, goal, field.Center.Z, 2.4f, 0.12, 7.3, 0.12f);
            Box(CityMaterials.Metal, goal + side * 1.4, field.Center.Z, 0.9f, 0.05, 7.2, 0.05f);
            foreach (double z in new[] { area.South - 1.5, area.North + 1.5 })
                AddFloodlight(field.Center.X + side * field.Width * 0.4, z, z < area.Center.Z ? 1 : -1);
        }
    }

    private void AddFloodlight(double x, double z, int towards)
    {
        Box(CityMaterials.Metal, x, z, 6, 0.3, 0.3, 12);
        for (int i = 0; i < 4; i++)
            Box(CityMaterials.Lamp, x - 1.2 + i * 0.8, z + towards * 0.25, 12, 0.6, 0.2, 0.5f);
        Box(CityMaterials.Anthracite, x, z, 12, 3.3, 0.25, 0.7f);
        _solids.Add(new MapArea(new MapPoint(x, z), 0.4, 0.4));
    }

    /// <summary>Gestapelte Container in Reihen, dazu am Kai ein Kran und ein Frachtschiff.</summary>
    private void AddContainerYard(MapArea area)
    {
        Floor(CityMaterials.Lot, area, GroundTop);
        const double row = ContainerWidth * 3 + 6.5;
        for (double z = area.South + 7; z < area.North - 5; z += row)
        {
            for (double x = area.West + 9; x < area.East - 7; x += ContainerLength + 1.2)
            {
                for (int lane = 0; lane < 3; lane++)
                {
                    int levels = _random.Next(0, 4);
                    for (int level = 0; level < levels; level++)
                        AddContainer(x, z + (lane - 1) * (ContainerWidth + 0.15), level, 0);
                    if (levels > 0)
                        _solids.Add(new MapArea(new MapPoint(x, z + (lane - 1) * (ContainerWidth + 0.15)), ContainerLength, ContainerWidth));
                }
            }
        }

        GroundArea river = _layout.Grounds.First(ground => ground.Kind == GroundKind.River);
        AddCrane(area.Center.X, river.Area.North);
        AddShip(area.Center.X + 4, river.Area.North - 7.5);
    }

    private void AddContainer(double x, double z, int level, float foot)
    {
        Material paint = CityMaterials.Container(_random.Next(5));
        float y = foot + (level + 0.5f) * ContainerHeight;
        Box(paint, x, z, y, ContainerLength, ContainerWidth, ContainerHeight - 0.05f);
        foreach (double end in new[] { -1.0, 1 })
        {
            foreach (double side in new[] { -1.0, 1 })
                Box(CityMaterials.Anthracite, x + end * (ContainerLength / 2 - 0.08), z + side * (ContainerWidth / 2 - 0.05), y, 0.2, 0.16, ContainerHeight);
            Box(CityMaterials.Metal, x + end * (ContainerLength / 2 + 0.02), z, y, 0.04, 0.05, ContainerHeight * 0.85f);
        }
    }

    /// <summary>Portalkran mit Ausleger über dem Wasser.</summary>
    private void AddCrane(double x, double quay)
    {
        const double gauge = 9;
        const double span = 11;
        const float height = 17;
        double front = quay + 2;
        foreach (double dx in new[] { -span / 2, span / 2 })
        {
            foreach (double dz in new[] { 0, gauge })
            {
                Box(CityMaterials.CraneYellow, x + dx, front + dz, height / 2, 0.8, 0.8, height);
                Box(CityMaterials.Anthracite, x + dx, front + dz, 0.4f, 1.8, 1.0, 0.8f);
                _solids.Add(new MapArea(new MapPoint(x + dx, front + dz), 1.8, 1));
            }

            Box(CityMaterials.CraneYellow, x + dx, front + gauge / 2, height * 0.55f, 0.5, gauge, 0.6f);
            Box(CityMaterials.CraneYellow, x + dx * 0.35, front - 5, height + 0.5f, 0.7, 40, 1.1f);
        }

        foreach (double dz in new[] { 0, gauge })
            Box(CityMaterials.CraneYellow, x, front + dz, height, span + 0.8, 0.9, 1.2f);
        foreach (double z in new[] { front - 24, front - 12, front + 14 })
            Box(CityMaterials.CraneYellow, x, z, height + 0.5f, span * 0.35, 0.5, 0.8f);

        // Laufkatze mit Container am Haken
        double trolley = quay - 8;
        Box(CityMaterials.Anthracite, x, trolley, height + 0.2f, 4.6, 2.6, 0.7f);
        Box(CityMaterials.White, x + 3, trolley + 2.6, height - 1.4f, 1.8, 2, 2.2f);
        foreach (double side in new[] { -2.0, 2 })
            Box(CityMaterials.Dark, x + side, trolley, height - 3.2f, 0.06, 0.06, 6.4f);
        Box(CityMaterials.CraneYellow, x, trolley, height - 6.3f, ContainerLength * 0.8, 2, 0.3f);
        AddContainer(x, trolley, 0, height - 6.4f - ContainerHeight);
        Box(CityMaterials.Anthracite, x, front + gauge + 3, height + 1.8f, 5, 5, 2.8f);
        _plan.Reserve(new MapArea(new MapPoint(x, front + gauge / 2), span + 4, gauge + 4));
    }

    private void AddShip(double x, double z)
    {
        const double length = 62;
        const double width = 9;
        const float deck = 0.5f;
        float hull = deck - WaterLevel + 0.4f;
        Box(CityMaterials.PoliceBlue, x, z, deck - hull / 2, length - 8, width, hull);
        Box(CityMaterials.Red, x, z, WaterLevel + 0.1f, length - 7.9, width + 0.06, 0.5f);

        // Spitz zulaufender Bug nach Westen
        double bow = x - (length - 8) / 2;
        Vector3 tipTop = At(bow - 8, z, deck + 0.6f);
        Vector3 tipFoot = At(bow - 6.5, z, deck - hull);
        foreach (int side in new[] { -1, 1 })
        {
            Vector3 top = At(bow, z + side * width / 2, deck);
            Vector3 foot = At(bow, z + side * width / 2, deck - hull);
            if (side < 0)
                _surfaces.Quad(CityMaterials.PoliceBlue, tipFoot, foot, top, tipTop);
            else
                _surfaces.Quad(CityMaterials.PoliceBlue, foot, tipFoot, tipTop, top);
        }

        _surfaces.Quad(CityMaterials.Anthracite, At(bow, z - width / 2, deck), At(bow, z + width / 2, deck), tipTop + Vector3.Forward * 0.05f, tipTop + Vector3.Back * 0.05f);
        Floor(CityMaterials.Anthracite, bow, x + (length - 8) / 2, z - width / 2, z + width / 2, deck + 0.01f);
        for (int i = 0; i < 3; i++)
        {
            for (int lane = 0; lane < 3; lane++)
            {
                for (int level = 0; level < 1 + _random.Next(2); level++)
                    AddContainer(bow + 7.5 + i * (ContainerLength + 0.3), z + (lane - 1) * (ContainerWidth + 0.1), level, deck);
            }
        }

        double bridge = x + (length - 8) / 2 - 6;
        Box(CityMaterials.White, bridge, z, deck + 2.2f, 7, width - 1.5, 4.4f);
        Box(CityMaterials.Dark, bridge, z, deck + 3.6f, 7.06, width - 1.4, 1.1f);
        Box(CityMaterials.White, bridge + 1, z, deck + 4.6f, 3, 3, 0.5f);
        Box(CityMaterials.Metal, bridge + 1, z, deck + 6, 0.12, 0.12, 3);
    }

    private void AddRailway(MapArea area)
    {
        double center = area.Center.Z;
        Floor(CityMaterials.Ballast, Outer.West, Outer.East, area.South + 4.5, area.North, GroundTop);
        double[] tracks = { center - 3, center + 3 };
        foreach (double track in tracks)
        {
            for (double x = Outer.West; x < Outer.East; x += 0.9)
                Floor(CityMaterials.Sleeper, x, x + 0.28, track - 1.3, track + 1.3, 0.05f);
            foreach (double rail in new[] { -0.72, 0.72 })
                Box(CityMaterials.Rail, (Outer.West + Outer.East) / 2, track + rail, 0.12f, Outer.East - Outer.West, 0.08, 0.14f);
        }

        // Oberleitung
        for (double x = _layout.Area.West - 100; x < _layout.Area.East + 100; x += 48)
        {
            Box(CityMaterials.Metal, x, area.North - 1.5, 3.8f, 0.3, 0.3, 7.6f);
            Box(CityMaterials.Metal, x, center + 1.5, 6.9f, 0.12, area.North - center + 3, 0.12f);
        }

        foreach (double track in tracks)
            Box(CityMaterials.Dark, _layout.Area.Center.X, track, 6.1f, _layout.Area.Width + 200, 0.04, 0.04f);

        Building station = _layout.Buildings.FirstOrDefault(building => building.Kind == BuildingKind.RailwayStation);
        if (station == null)
            return;

        double platform = tracks[0] - 1.75;
        const double platformLength = 96;
        double middle = station.Center.X;
        Box(CityMaterials.Paving, middle, (area.South + platform) / 2, 0.2f, platformLength, platform - area.South, 0.4f);
        Floor(CityMaterials.Marking, middle - platformLength / 2, middle + platformLength / 2, platform - 0.9, platform - 0.75, 0.41f);
        for (double x = middle - 30; x <= middle + 30.1; x += 12)
        {
            Box(CityMaterials.Anthracite, x, area.South + 1.8, 2.1f, 0.2, 0.2, 3.6f);
            Box(CityMaterials.Door, x + 5, area.South + 1.2, 0.8f, 1.8, 0.5, 0.1f);
        }

        Box(CityMaterials.Anthracite, middle, area.South + 2.2, 4.0f, 66, 3.6, 0.2f);
        AddTrain(middle - 6, tracks[0]);
        // Durch den Bahnhof fährt gerade ein Güterzug auf dem zweiten Gleis.
        for (int i = 0; i < 9; i++)
        {
            double x = middle + 60 + i * 14.5;
            Box(CityMaterials.Anthracite, x, tracks[1], 0.85f, 13.6, 2.4, 0.4f);
            AddContainer(x, tracks[1], 0, 1.1f);
        }
    }

    /// <summary>Regionalzug aus drei Wagen.</summary>
    private void AddTrain(double x, double z)
    {
        const double wagon = 22;
        const double width = 2.9;
        for (int i = -1; i <= 1; i++)
        {
            double center = x + i * (wagon + 0.7);
            Box(CityMaterials.TrainRed, center, z, 2.2f, wagon, width, 2.9f);
            Box(CityMaterials.Anthracite, center, z, 0.6f, wagon - 1, width - 0.3, 0.7f);
            Box(CityMaterials.Metal, center, z, 3.75f, wagon - 0.4, width - 0.5, 0.35f);
            Box(CityMaterials.White, center, z, 1.2f, wagon + 0.02, width + 0.03, 0.25f);
            for (int window = 0; window < 8; window++)
            {
                double at = center - wagon / 2 + 2.2 + window * 2.5;
                bool door = window is 2 or 5;
                Box(door ? CityMaterials.White : CityMaterials.Dark, at, z, door ? 2.05f : 2.6f, door ? 1.5 : 1.9, width + 0.05, door ? 2.3f : 1.0f);
            }
        }

        foreach (int end in new[] { -1, 1 })
        {
            double nose = x + end * (1.5 * wagon + 0.7);
            Box(CityMaterials.Dark, nose + end * 0.02, z, 2.75f, 0.08, width - 0.5, 1.1f);
            foreach (double lamp in new[] { -0.9, 0.9 })
                Box(CityMaterials.Lamp, nose + end * 0.05, z + lamp, 1.5f, 0.08, 0.35, 0.2f);
        }
    }

    private void Outline(MapArea area, double width)
    {
        foreach (double z in new[] { area.South, area.North })
            Line(area.Center.X, z, area.Width + width, width);
        foreach (double x in new[] { area.West, area.East })
            Line(x, area.Center.Z, width, area.Depth);
    }

    private void Circle(MapPoint center, double radius, double width)
    {
        const int parts = 32;
        for (int i = 0; i < parts; i++)
        {
            Vector3 Point(int step, double reach) => At(
                center.X + Math.Cos(Math.Tau * step / parts) * reach, center.Z + Math.Sin(Math.Tau * step / parts) * reach, MarkingTop);
            _surfaces.Quad(CityMaterials.Marking, Point(i, radius - width / 2), Point(i, radius + width / 2), Point(i + 1, radius + width / 2), Point(i + 1, radius - width / 2));
        }
    }

    private void Line(double x, double z, double width, double depth) =>
        Floor(CityMaterials.Marking, x - width / 2, x + width / 2, z - depth / 2, z + depth / 2, MarkingTop);

    private void Floor(Material material, MapArea area, float top) => Floor(material, area.West, area.East, area.South, area.North, top);

    private void Floor(Material material, double west, double east, double south, double north, float top) =>
        _surfaces.Floor(material, At((west + east) / 2, (south + north) / 2, top), (float)(east - west), (float)(north - south));

    /// <param name="width">Ausdehnung von West nach Ost.</param>
    /// <param name="depth">Ausdehnung von Süd nach Nord.</param>
    /// <param name="y">Höhe der Mitte.</param>
    private void Box(Material material, double x, double z, float y, double width, double depth, float height) =>
        _surfaces.Box(material, At(x, z, y), new Vector3((float)width, height, (float)depth));

    private static Vector3 At(double x, double z, float height) => new MapPoint(x, z).ToWorld(height);
}
