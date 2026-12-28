using System;
using System.Linq;
using FireCommand.Domain.World;
using FireCommand.Game.Presentation;
using Godot;

namespace FireCommand.Game.City;

/// <summary>Baut die sichtbare Hülle eines Gebäudes. Der Ursprung liegt mittig auf dem Boden, Norden ist -Z.</summary>
public sealed partial class BuildingBuilder
{
    private const float RoofOverhang = 0.55f;
    private const float ParapetHeight = 0.45f;

    /// <summary>Knoten des Dachs unter der Hülle. Beim Einsturz tritt <see cref="RoofWreck"/> an seine Stelle.</summary>
    public const string Roof = "Dach";

    private readonly SurfaceBuilder _shell = new();
    private readonly SurfaceBuilder _roof = new();
    private SurfaceBuilder _surfaces;
    private readonly Node3D _signs = new() { Name = "Schilder" };
    private readonly Node3D _doors = new() { Name = DoorNode };
    private readonly SurfaceBuilder _lockers = new();

    /// <summary>Teile der Hülle, die im Schnitt durch eine Wache fehlen oder ganz bleiben.</summary>
    public const string DoorNode = "Innentueren";
    public const string LockerNode = "Spinde";
    private readonly Building _building;
    private readonly FacadePlan _plan;
    private readonly float _width;
    private readonly float _depth;
    private readonly float _walls;
    private readonly int _variant;
    private readonly bool _isAttachedEast;
    private readonly bool _isAttachedWest;
    private readonly bool _facesNorth;
    private readonly bool _isSite;
    private int _windowCount;
    private Material _gateWall = CityMaterials.StationWall;

    private BuildingBuilder(CityLayout layout, Building building)
    {
        _surfaces = _shell;
        _building = building;
        _plan = FacadePlan.Of(layout, building);
        _width = (float)building.Width;
        _depth = (float)building.Depth;
        _walls = FacadePlan.WallHeightOf(building);
        _variant = (int)Math.Abs(building.Center.X * 7 + building.Center.Z * 3);
        _isAttachedEast = layout.Buildings.Any(other => IsSameRow(other) && Math.Abs(other.Area.West - building.Area.East) < 0.1);
        _isAttachedWest = layout.Buildings.Any(other => IsSameRow(other) && Math.Abs(other.Area.East - building.Area.West) < 0.1);
        _facesNorth = !GroundPlan.IsRoadSouthOf(layout, building);
        _isSite = layout.IncidentSites.Any(site => site.BuildingId == building.Id);
    }

    private bool IsSameRow(Building other) => other.Kind == _building.Kind && Math.Abs(other.Center.Z - _building.Center.Z) < 0.1;

    private Facade South => new(new Vector3(0, 0, _depth / 2), Vector3.Right, _width);
    private Facade North => new(new Vector3(0, 0, -_depth / 2), Vector3.Left, _width);
    private Facade East => new(new Vector3(_width / 2, 0, 0), Vector3.Forward, _depth);
    private Facade West => new(new Vector3(-_width / 2, 0, 0), Vector3.Back, _depth);

    public static Node3D Build(CityLayout layout, Building building)
    {
        var builder = new BuildingBuilder(layout, building);
        switch (building.Kind)
        {
            case BuildingKind.House:
                builder.BuildHouse();
                break;
            case BuildingKind.ApartmentBlock:
                builder.BuildApartments();
                break;
            case BuildingKind.FireStation:
                builder.BuildStation();
                break;
            case BuildingKind.Clinic:
                builder.BuildClinic();
                break;
            case BuildingKind.Police:
                builder.BuildPolice();
                break;
            case BuildingKind.Townhouse:
                builder.BuildTownhouse();
                break;
            case BuildingKind.TownHall:
                builder.BuildTownHall();
                break;
            case BuildingKind.Church:
                builder.BuildChurch();
                break;
            case BuildingKind.School:
                builder.BuildSchool();
                break;
            case BuildingKind.RailwayStation:
                builder.BuildRailwayStation();
                break;
            case BuildingKind.Stand:
                builder.BuildStand();
                break;
            case BuildingKind.VolunteerStation:
                builder.BuildVolunteerStation();
                break;
            case BuildingKind.Farmhouse:
                builder.BuildFarmhouse();
                break;
            case BuildingKind.Barn:
                builder.BuildBarn();
                break;
            case BuildingKind.VehicleHall:
                builder.BuildVehicleHall(layout.BayGroups.Single(site => site.HallId == building.Id), layout.Roads);
                break;
            case BuildingKind.Industrial:
                builder.BuildHall();
                break;
            default:
                if (building.Height > 12)
                    builder.BuildOffice();
                else
                    builder.BuildMarket();
                break;
        }

        MeshInstance3D shell = builder._surfaces.Build("Huelle");
        shell.AddChild(builder._roof.Build(Roof));
        shell.AddChild(builder._signs);
        shell.AddChild(builder._doors);
        shell.AddChild(builder._lockers.Build(LockerNode));
        return shell;
    }

    private void BuildHouse()
    {
        bool isBungalow = FacadePlan.IsBungalow(_building);
        bool isVilla = FacadePlan.IsVilla(_building);
        Material wall = isBungalow || _variant % 4 == 1 ? CityMaterials.Brick : CityMaterials.HouseWall(_variant);
        Material frame = _variant % 5 == 2 ? CityMaterials.Anthracite : CityMaterials.White;
        AddWalls(wall);
        AddPlinth(0.45f);
        AddWindowGrid(South, _width, frame, shutters: _variant % 3 == 0 && !isBungalow);
        AddWindowGrid(North, _width, frame, shutters: false);
        AddGableWindows(frame);
        AddEntrance(CityMaterials.Door, canopy: true);
        AddDoor(North, 0, 1.0f, 2.10f, CityMaterials.Door, canopy: true);
        if (isVilla)
        {
            AddHippedRoof(CityMaterials.Roof(_variant));
            AddBay();
        }
        else
        {
            AddPitchedRoof(wall, CityMaterials.Roof(_variant));
        }

        AddChimney(_width * (isVilla ? 0.12f : 0.24f), 0.7f);
        if (isBungalow || isVilla)
            return;

        // Manche Häuser tragen Solarzellen statt der Dachfenster.
        if (_variant % 5 == 3)
        {
            AddSolarPanels();
            return;
        }

        AddRoofWindow(-_width * 0.22f);
        AddRoofWindow(_width * 0.05f);
    }

    private void BuildApartments()
    {
        AddWalls(CityMaterials.BlockWall);
        AddPlinth(0.7f);
        foreach (Facade side in new[] { South, North })
        {
            // Treppenhäuser gliedern die lange Front.
            foreach (float x in new[] { -_width / 4, 0, _width / 4 })
            {
                bool entrance = x == 0;
                Box(side, CityMaterials.BlockAccent, x, _walls / 2, 0.06f, entrance ? 3.0f : 1.6f, _walls, 0.12f);
                for (int floor = entrance ? 1 : 0; floor < _plan.Floors; floor++)
                    AddWindow(side, x, (floor + 0.55f) * _plan.FloorHeight, new Vector2(entrance ? 1.5f : 0.8f, 1.9f), CityMaterials.Anthracite, 0.12f, false);
            }

            for (int floor = 1; floor < _plan.Floors; floor++)
                Box(side, CityMaterials.Curb, 0, floor * _plan.FloorHeight, 0.04f, _width, 0.14f, 0.08f);
            AddWindowGrid(side, _width, CityMaterials.White, false);
        }

        AddEntrance(CityMaterials.Anthracite, canopy: true);
        AddGableWindows(CityMaterials.White);
        AddBalconies();
        AddPitchedRoof(CityMaterials.BlockWall, CityMaterials.Roof(_variant + 1));
        foreach (float x in new[] { -_width * 0.36f, -_width * 0.12f, _width * 0.12f, _width * 0.36f })
            AddChimney(x, 0.9f);
        for (int i = 0; i < 6; i++)
            AddRoofWindow((i - 2.5f) * _width / 6.5f);
    }

    private void BuildStation()
    {
        AddWalls(CityMaterials.StationWall, South, North, West);
        AddPlinth(0.5f, South, North, West);
        AddFlatRoof(CityMaterials.Red);
        foreach (Facade side in new[] { South, North, West })
        {
            foreach (float x in side.Width > 30 ? _plan.LongSide(side.Width) : new[] { -8f, -2.7f, 2.7f, 8f })
            {
                for (int floor = 0; floor < _plan.Floors; floor++)
                    AddWindow(side, x, (floor + FacadePlan.WindowShare) * _plan.FloorHeight, _plan.WindowSize, CityMaterials.Anthracite, 0, true);
            }

            Box(side, CityMaterials.Red, 0, _plan.FloorHeight, 0.05f, side.Width, 0.35f, 0.10f);
        }

        Facade front = East;
        AddGateFront(front, StationGates.Places, (float)StationQuarters.HallDepth, 5.4f, CityMaterials.Red, passage: (float)StationQuarters.CorridorHalf);
        foreach (float z in new[] { -9f, -3f, 3f, 9f })
            AddWindow(front, z, _walls - 1.7f, new Vector2(2.4f, 1.2f), CityMaterials.Anthracite, 0, true);
        AddDoor(front, 10.2f, 1.1f, 2.2f, CityMaterials.Anthracite, canopy: true);
        AddSign(front, "FEUERWEHR", 0, _walls + 0.05f, 1.5f, new Color(0.95f, 0.95f, 0.93f), 0.36f);
        Box(front, CityMaterials.Red, 0, _walls + 0.05f, 0.15f, 13, 2.0f, 0.3f);
        AddDoor(South, 0, 1.4f, 2.3f, CityMaterials.Anthracite, canopy: true);

        // Schlauchturm an der hinteren Ecke
        var tower = new Vector3(-_width / 2 + 2.6f, 0, -_depth / 2 + 2.6f);
        _surfaces.Box(CityMaterials.StationWall, tower + Vector3.Up * 7.5f, new Vector3(5.3f, 15, 5.3f));
        _surfaces.Box(CityMaterials.Red, tower + Vector3.Up * 14.6f, new Vector3(5.6f, 0.9f, 5.6f));
        _surfaces.Box(CityMaterials.Anthracite, tower + Vector3.Up * 15.15f, new Vector3(5.8f, 0.2f, 5.8f));
        foreach (Facade side in Sides(tower, 5.3f))
        {
            for (float y = 9.6f; y < 13; y += 0.5f)
                Box(side, CityMaterials.Anthracite, 0, y, 0.05f, 1.6f, 0.28f, 0.10f);
        }

        AddSkylights(3, 9);
        AddVent(new Vector3(_width * 0.3f, 0, -_depth * 0.28f), 2.2f);
        AddVent(new Vector3(_width * 0.02f, 0, _depth * 0.3f), 1.6f);
    }

    /// <summary>Wand mit offenen Toröffnungen und der Fahrzeughalle dahinter. Die Tore selbst sind beweglich, siehe <see cref="StationGates"/>.</summary>
    /// <param name="passage">Halbe Breite des Durchgangs in der Rückwand, 0 ohne.</param>
    private void AddGateFront(Facade front, float[] places, float hallDepth, float hallHeight, Material trim, float passage = 0)
    {
        const float half = StationGates.Width / 2;
        void Wall(Material material, float left, float right, float bottom, float top, float offset, bool inside = false)
        {
            Vector3 a = front.At(inside ? right : left, bottom, offset);
            Vector3 b = front.At(inside ? left : right, bottom, offset);
            Vector3 up = Vector3.Up * (top - bottom);
            _surfaces.Quad(material, a, b, b + up, a + up);
        }

        float edge = -front.Width / 2;
        foreach (float place in places.Append(front.Width / 2 + half))
        {
            float width = place - half - edge;
            Wall(_gateWall, edge, place - half, 0, StationGates.Height, 0);
            Wall(CityMaterials.White, edge, place - half, 0, StationGates.Height, -0.3f, inside: true);
            Box(front, CityMaterials.Plinth, edge + width / 2, 0.25f, 0.02f, width, 0.5f, 0.04f);
            edge = place + half;
        }

        Wall(_gateWall, -front.Width / 2, front.Width / 2, StationGates.Height, _walls, 0);
        Wall(CityMaterials.White, -front.Width / 2, front.Width / 2, StationGates.Height, hallHeight, -0.3f, inside: true);
        foreach (float place in places)
        {
            foreach (float side in new[] { -1f, 1f })
                Box(front, trim, place + side * (half + 0.16f), StationGates.Height / 2, 0, 0.34f, StationGates.Height, 0.5f);
            Box(front, trim, place, StationGates.Height + 0.2f, 0, StationGates.Width + 0.66f, 0.4f, 0.5f);
        }

        // Halle: Boden, Decke, Wände, dazu Spinde und Regale an der Rückwand
        float inner = front.Width / 2 - 0.3f;
        Vector3 Corner(float x, float y, float depth) => front.At(x, y, -depth);
        _surfaces.Quad(CityMaterials.Lot, Corner(-inner, 0.03f, 0), Corner(inner, 0.03f, 0), Corner(inner, 0.03f, hallDepth), Corner(-inner, 0.03f, hallDepth));
        _surfaces.Quad(CityMaterials.White, Corner(-inner, hallHeight, hallDepth), Corner(inner, hallHeight, hallDepth), Corner(inner, hallHeight, 0), Corner(-inner, hallHeight, 0));
        void Rear(float left, float right, float bottom) =>
            _surfaces.Quad(CityMaterials.White, Corner(left, bottom, hallDepth), Corner(right, bottom, hallDepth), Corner(right, hallHeight, hallDepth), Corner(left, hallHeight, hallDepth));
        if (passage > 0)
        {
            const float doorHeight = 2.4f;
            Rear(-inner, -passage, 0);
            Rear(passage, inner, 0);
            Rear(-passage, passage, doorHeight);
            var door = new SurfaceBuilder();
            door.Box(CityMaterials.Anthracite, front.At(0, doorHeight / 2, -hallDepth - 0.05f), front.Right, Vector3.Up, new Vector3(passage * 2, doorHeight, 0.08f));
            _doors.AddChild(door.Build("Flurtuer"));
        }
        else
        {
            Rear(-inner, inner, 0);
        }

        _surfaces.Quad(CityMaterials.White, Corner(-inner, 0, 0), Corner(-inner, 0, hallDepth), Corner(-inner, hallHeight, hallDepth), Corner(-inner, hallHeight, 0));
        _surfaces.Quad(CityMaterials.White, Corner(inner, 0, hallDepth), Corner(inner, 0, 0), Corner(inner, hallHeight, 0), Corner(inner, hallHeight, hallDepth));
        int lockers = Mathf.FloorToInt((front.Width - 2.4f) / 1.2f);
        for (int i = 0; i < lockers; i++)
        {
            float x = (i - (lockers - 1) / 2f) * 1.2f;
            if (Mathf.Abs(x) < passage)
                continue;
            _lockers.Box(i % 6 == 5 ? CityMaterials.Anthracite : trim, front.At(x, 1.05f, -hallDepth + 0.35f), front.Right, Vector3.Up, new Vector3(1.12f, 2.1f, 0.6f));
            _lockers.Box(CityMaterials.Metal, front.At(x + 0.4f, 1.1f, -hallDepth + 0.67f), front.Right, Vector3.Up, new Vector3(0.05f, 0.25f, 0.04f));
        }

        foreach (float place in places)
        {
            foreach (float side in new[] { -1.7f, 1.7f })
                _surfaces.Quad(CityMaterials.Marking, Corner(place + side - 0.07f, 0.05f, 0.4f), Corner(place + side + 0.07f, 0.05f, 0.4f),
                    Corner(place + side + 0.07f, 0.05f, hallDepth - 2), Corner(place + side - 0.07f, 0.05f, hallDepth - 2));
            Box(front, CityMaterials.Lamp, place, hallHeight - 0.08f, -hallDepth / 2, 0.3f, 0.08f, 7);
        }
    }

    /// <summary>Flache Halle mit einem Tor je Stellplatz. Über den Toren steht, wem sie gehört.</summary>
    private void BuildVehicleHall(StationSite station, RoadGraph roads)
    {
        bool isRescue = station.Id == StarterDistrict.ClinicId;
        bool isVolunteer = station.Id == VillageDistrict.StationId;
        Material wall = isRescue ? CityMaterials.ClinicWall : isVolunteer ? CityMaterials.DarkSheet : CityMaterials.StationWall;
        Material trim = isRescue ? CityMaterials.ClinicAccent : isVolunteer ? CityMaterials.Anthracite : CityMaterials.Red;
        _gateWall = isVolunteer ? wall : CityMaterials.StationWall;
        Facade[] sides = { South, North, East, West };
        Vector3 ahead = Vector3.Forward.Rotated(Vector3.Down, Mathf.DegToRad((float)station.BayHeading));
        Facade front = sides.MaxBy(side => side.Normal.Dot(ahead));
        Facade[] closed = sides.Where(side => side.Normal.Dot(ahead) < 0.5f).ToArray();
        AddWalls(wall, closed);
        AddPlinth(0.5f, closed);
        AddFlatRoof(trim);

        float[] places = station.Bays.Select(bay => (roads.PositionOf(bay).ToWorld() - _building.Center.ToWorld()).Dot(front.Right)).OrderBy(place => place).ToArray();
        float length = Mathf.Abs(front.Normal.X) > 0.5f ? _width : _depth;
        AddGateFront(front, places, length - 0.6f, _walls - 0.15f, trim);
        foreach (Facade side in closed.Where(side => Mathf.Abs(side.Normal.Dot(ahead)) < 0.5f))
        {
            foreach (float x in new[] { -0.28f, 0, 0.28f })
                AddWindow(side, x * side.Width, 2.9f, new Vector2(2.0f, 1.0f), CityMaterials.Anthracite, 0, true);
        }

        // Türen und Fenster in den breiten Wandstücken zwischen den Toren
        for (int i = 0; i + 1 < places.Length; i++)
        {
            float middle = (places[i] + places[i + 1]) / 2;
            if (places[i + 1] - places[i] < 9)
                continue;
            AddDoor(front, middle - 1.6f, 1.1f, 2.2f, CityMaterials.Anthracite, canopy: true);
            AddWindow(front, middle + 1.0f, 1.9f, new Vector2(2.0f, 1.4f), CityMaterials.Anthracite, 0, true);
        }

        float center = (places[0] + places[^1]) / 2;
        if (isVolunteer)
        {
            AddVolunteerSign(front, center);
            return;
        }

        Box(front, trim, center, _walls + 0.45f, 0.15f, isRescue ? 15 : 9, 1.3f, 0.3f);
        AddSign(front, isRescue ? "NOTAUFNAHME" : "FEUERWEHR", center, _walls + 0.45f, 1.0f, new Color(0.95f, 0.95f, 0.93f), 0.36f);
    }

    /// <summary>Zweigeschossige Polizeiwache. Der Eingang liegt im Norden zu den Stellplätzen der Streifen.</summary>
    private void BuildPolice()
    {
        AddWalls(CityMaterials.ClinicWall);
        AddPlinth(0.6f);
        AddFlatRoof(CityMaterials.PoliceBlue);
        foreach (Facade side in new[] { South, North, East, West })
        {
            Box(side, CityMaterials.PoliceBlue, 0, _plan.FloorHeight, 0.05f, side.Width, 0.45f, 0.10f);
            int panes = Mathf.RoundToInt(side.Width / 3.4f) - 1;
            for (int i = 0; i < panes; i++)
            {
                float x = (i - (panes - 1) / 2f) * 3.4f;
                for (int floor = 0; floor < _plan.Floors; floor++)
                {
                    if (floor > 0 || side.Normal.Z == 0 || Mathf.Abs(x) > 2.4f)
                        AddWindow(side, x, (floor + FacadePlan.WindowShare) * _plan.FloorHeight, new Vector2(2.2f, 1.5f), CityMaterials.Anthracite, 0, true);
                }
            }
        }

        AddDoor(North, 0, 2.2f, 2.4f, CityMaterials.Anthracite, canopy: true);
        AddDoor(South, 0, 1.4f, 2.3f, CityMaterials.Anthracite, canopy: true);
        Box(North, CityMaterials.PoliceBlue, 0, _walls + 0.5f, 0.15f, 9, 1.5f, 0.3f);
        AddSign(North, "POLIZEI", 0, _walls + 0.5f, 1.1f, new Color(0.95f, 0.95f, 0.93f), 0.36f);
        AddVent(new Vector3(-_width * 0.25f, 0, _depth * 0.1f), 2.2f);
        AddVent(new Vector3(_width * 0.28f, 0, _depth * 0.15f), 1.6f);
    }

    private void BuildClinic()
    {
        AddWalls(CityMaterials.ClinicWall);
        AddPlinth(0.6f);
        AddFlatRoof(CityMaterials.ClinicAccent);
        foreach (Facade side in new[] { South, North, East, West })
        {
            int panes = Mathf.RoundToInt(side.Width / 3.4f) - 1;
            for (int floor = 0; floor < _plan.Floors; floor++)
            {
                float y = (floor + FacadePlan.WindowShare) * _plan.FloorHeight;
                if (floor > 0)
                    Box(side, CityMaterials.ClinicAccent, 0, floor * _plan.FloorHeight + 0.12f, 0.04f, side.Width, 0.30f, 0.08f);
                for (int i = 0; i < panes; i++)
                {
                    float x = (i - (panes - 1) / 2f) * 3.4f;
                    bool behindBay = floor == 0 && side.Normal.X < 0;
                    if (!behindBay && (floor > 0 || side.Normal.Z == 0 || Mathf.Abs(x) > 2.4f))
                        AddWindow(side, x, y, new Vector2(2.3f, 1.7f), CityMaterials.White, 0, true);
                }
            }
        }

        AddDoor(South, 0, 3.2f, 2.6f, CityMaterials.Anthracite, canopy: true);
        AddDoor(North, 0, 1.6f, 2.4f, CityMaterials.Anthracite, canopy: true);
        AddSign(South, "KLINIK", 0, _walls - 1.0f, 1.7f, new Color(0.05f, 0.42f, 0.46f), 0.10f);

        // Davor steht die Halle des Rettungsdienstes.
        Facade front = West;
        AddSign(front, "KLINIK", 0, _walls - 0.9f, 1.8f, new Color(0.05f, 0.42f, 0.46f), 0.10f);
        AddVent(new Vector3(-_width * 0.25f, 0, -_depth * 0.2f), 3.4f);
        AddVent(new Vector3(_width * 0.22f, 0, _depth * 0.18f), 2.8f);
        AddVent(new Vector3(_width * 0.30f, 0, -_depth * 0.28f), 1.8f);
        AddSkylights(2, 8);
    }

    private void BuildHall()
    {
        AddWalls(CityMaterials.HallSheet);
        AddPlinth(0.9f);
        AddFlatRoof(CityMaterials.Anthracite);
        AddWindowGrid(South, _width, CityMaterials.White, false);
        AddWindowGrid(North, _width, CityMaterials.White, false);
        AddGableWindows(CityMaterials.White);
        AddEntrance(CityMaterials.Anthracite, canopy: true);
        foreach (Facade side in new[] { South, North })
        {
            for (int column = 0; column < _plan.Columns; column += 2)
            {
                float x = (column + 0.5f) * _width / _plan.Columns - _width / 2;
                if (Mathf.Abs(x) < 4)
                    continue;

                Box(side, CityMaterials.Anthracite, x, 1.95f, 0.06f, 4.3f, 3.9f, 0.12f);
                Box(side, CityMaterials.Gate, x, 1.85f, 0.10f, 3.8f, 3.6f, 0.12f);
                foreach (float edge in new[] { -2.5f, 2.5f })
                    Box(side, CityMaterials.Red, x + edge, 0.5f, 0.35f, 0.2f, 1.0f, 0.2f);
            }

            Box(side, CityMaterials.Red, 0, _walls - 0.9f, 0.05f, _width, 0.4f, 0.10f);
        }

        AddSign(South, _building.Sign ?? (_building.Width > 58 ? "LAGERHAUS NORD" : "WERKSTATT & HANDEL"), -_width * 0.25f, _walls - 2.0f, 1.0f, new Color(0.15f, 0.17f, 0.20f), 0.08f);
        AddSkylights(4, 14);
        for (int i = 0; i < 4; i++)
            AddVent(new Vector3((i - 1.5f) * _width * 0.24f, 0, -_depth * 0.36f), 1.3f);
    }

    private void BuildMarket()
    {
        AddWalls(CityMaterials.MarketSheet);
        AddPlinth(0.4f);
        AddFlatRoof(CityMaterials.Anthracite);
        foreach (Facade side in new[] { South, North })
        {
            AddWindowGrid(side, _width, CityMaterials.Anthracite, false);
            int panes = Mathf.RoundToInt(_width * 0.8f / 2.4f);
            for (int i = 0; i < panes; i++)
            {
                float x = (i - (panes - 1) / 2f) * 2.4f;
                if (Mathf.Abs(x) < 1.8f)
                    continue;

                Box(side, CityMaterials.Anthracite, x, 1.35f, 0.04f, 2.4f, 2.5f, 0.08f);
                AddPane(side, x, 1.35f, new Vector2(2.24f, 2.3f), 0.09f, shop: true);
            }

            Box(side, CityMaterials.Red, 0, 2.95f, 0.65f, _width * 0.82f, 0.22f, 1.3f);
        }

        AddGableWindows(CityMaterials.Anthracite);
        AddEntrance(CityMaterials.Anthracite, canopy: false);
        string name = _building.Sign ?? (_building.Width > 45 ? "MÖBELHAUS" : "MARKT");
        AddSign(South, name, 0, _walls + 0.7f, 1.8f, new Color(0.80f, 0.10f, 0.07f), 0.05f);
        AddSign(East, name, 0, _walls - 0.9f, 1.1f, new Color(0.80f, 0.10f, 0.07f), 0.05f);
        AddSkylights(3, 10);
        AddVent(new Vector3(-_width * 0.3f, 0, -_depth * 0.25f), 2.4f);
        AddVent(new Vector3(-_width * 0.2f, 0, -_depth * 0.25f), 2.4f);
        AddVent(new Vector3(_width * 0.32f, 0, _depth * 0.25f), 1.8f);
    }

    private void BuildOffice()
    {
        AddWalls(CityMaterials.OfficeWall);
        AddPlinth(0.5f);
        AddFlatRoof(CityMaterials.Anthracite);
        foreach (Facade side in new[] { South, North, East, West })
        {
            int panes = Mathf.RoundToInt(side.Width / 1.7f) - 1;
            for (int floor = 0; floor < _plan.Floors; floor++)
            {
                float y = (floor + FacadePlan.WindowShare) * _plan.FloorHeight;
                Box(side, CityMaterials.Anthracite, 0, y, 0.03f, panes * 1.7f + 0.2f, 2.0f, 0.06f);
                for (int i = 0; i < panes; i++)
                {
                    float x = (i - (panes - 1) / 2f) * 1.7f;
                    if (floor > 0 || side.Normal.Z == 0 || Mathf.Abs(x) > 1.6f)
                        AddPane(side, x, y, new Vector2(1.56f, 1.84f), 0.07f, shop: floor == 0);
                }
            }
        }

        AddDoor(South, 0, 2.0f, 2.5f, CityMaterials.Anthracite, canopy: true);
        AddDoor(North, 0, 2.0f, 2.5f, CityMaterials.Anthracite, canopy: true);
        if (_building.Sign != null)
        {
            foreach (Facade side in new[] { South, North })
            {
                Box(side, CityMaterials.White, 0, _walls + 1.55f, -0.05f, _building.Sign.Length * 1.9f, 2.4f, 0.12f);
                AddSign(side, _building.Sign, 0, _walls + 1.55f, 1.9f, new Color(0.80f, 0.10f, 0.07f), 0.05f);
            }
        }

        AddVent(new Vector3(-_width * 0.2f, 0, 0), 3.2f);
        AddVent(new Vector3(_width * 0.15f, 0, -_depth * 0.2f), 2.4f);
        AddSkylights(1, 6);
    }

    private static Facade[] Sides(Vector3 center, float size)
    {
        float half = size / 2;
        return new[]
        {
            new Facade(center + Vector3.Back * half, Vector3.Right, size), new Facade(center + Vector3.Forward * half, Vector3.Left, size),
            new Facade(center + Vector3.Right * half, Vector3.Forward, size), new Facade(center + Vector3.Left * half, Vector3.Back, size)
        };
    }

    private void AddWalls(Material material) => AddWalls(material, South, North, East, West);

    private void AddWalls(Material material, params Facade[] sides)
    {
        foreach (Facade side in sides)
        {
            Vector3 half = side.Right * side.Width / 2;
            Vector3 up = Vector3.Up * _walls;
            _surfaces.Quad(material, side.Origin - half, side.Origin + half, side.Origin + half + up, side.Origin - half + up);
        }
    }

    private void AddPlinth(float height) => AddPlinth(height, South, North, East, West);

    private void AddPlinth(float height, params Facade[] sides)
    {
        foreach (Facade side in sides)
            Box(side, CityMaterials.Plinth, 0, height / 2, 0.02f, side.Width + 0.08f, height, 0.04f);
    }

    private void AddWindowGrid(Facade side, float width, Material frame, bool shutters)
    {
        for (int floor = 0; floor < _plan.Floors; floor++)
        {
            foreach (float x in _plan.LongSide(width))
            {
                float y = (floor + FacadePlan.WindowShare) * _plan.FloorHeight;
                AddWindow(side, x, y, _plan.WindowSize, frame, 0, true);
                if (!shutters)
                    continue;

                foreach (float edge in new[] { -1f, 1f })
                    Box(side, CityMaterials.Door, x + edge * (_plan.WindowSize.X / 2 + 0.30f), y, 0.04f, 0.42f, _plan.WindowSize.Y, 0.05f);
            }
        }
    }

    private void AddGableWindows(Material frame)
    {
        foreach (Facade side in new[] { East, West })
        {
            for (int floor = 0; floor < _plan.Floors; floor++)
            {
                foreach (float x in _plan.Gable())
                    AddWindow(side, x, (floor + FacadePlan.WindowShare) * _plan.FloorHeight, _plan.WindowSize, frame, 0, true);
            }
        }
    }

    private void AddWindow(Facade side, float x, float y, Vector2 size, Material frame, float offset, bool sill)
    {
        const float bar = 0.08f;
        const float depth = 0.09f;
        float middle = offset + depth / 2;
        AddPane(side, x, y, size, offset + 0.03f, shop: false);
        foreach (float edge in new[] { -1f, 1f })
        {
            Box(side, frame, x + edge * (size.X / 2), y, middle, bar, size.Y + bar, depth);
            Box(side, frame, x, y + edge * (size.Y / 2), middle, size.X, bar, depth);
        }

        if (size.X > 1)
            Box(side, frame, x, y, offset + 0.03f, 0.06f, size.Y, 0.05f);
        if (sill)
            Box(side, CityMaterials.Curb, x, y - size.Y / 2 - 0.08f, offset + 0.09f, size.X + 0.24f, 0.07f, 0.18f);
    }

    private void AddPane(Facade side, float x, float y, Vector2 size, float offset, bool shop)
    {
        // Der Goldene Schnitt verteilt die Kennwerte gleichmäßig auf benachbarte Fenster.
        float seed = Mathf.PosMod(++_windowCount * 0.618034f + _variant * 0.137f, 1);
        Vector3 center = side.At(x, y, offset);
        Vector3 right = side.Right * size.X / 2;
        Vector3 up = Vector3.Up * size.Y / 2;
        _surfaces.Quad(CityMaterials.Glass, center - right - up, center + right - up, center + right + up, center - right + up,
            unitUv: true, new Color(seed, shop ? 1 : 0, 0));
    }

    private void AddEntrance(Material material, bool canopy)
    {
        (float width, float height, float offset) = FacadePlan.EntranceOf(_building);
        AddDoor(South, 0, width, height, material, canopy, offset);
    }

    private void AddDoor(Facade side, float x, float width, float height, Material material, bool canopy, float offset = 0)
    {
        Box(side, CityMaterials.White, x, height / 2, offset + 0.05f, width + 0.22f, height + 0.14f, 0.10f);
        Box(side, material, x, height / 2, offset + 0.09f, width, height, 0.08f);
        AddPane(side, x, height * 0.62f, new Vector2(width * 0.6f, height * 0.5f), offset + 0.14f, shop: false);
        Box(side, CityMaterials.Curb, x, 0.05f, offset + 0.5f, width + 0.8f, 0.10f, 1.0f);
        if (canopy)
            Box(side, CityMaterials.Anthracite, x, height + 0.25f, offset + 0.55f, width + 0.9f, 0.10f, 1.1f);
    }

    private void AddPitchedRoof(Material gable, Material tiles, float sideOverhang = RoofOverhang * 0.8f)
    {
        _surfaces = _roof;
        float rise = (float)_building.Height - _walls;
        float half = _depth / 2;
        float slope = rise / half;
        float eaveY = _walls - RoofOverhang * slope;
        float eaveZ = half + RoofOverhang;
        float x = _width / 2 + sideOverhang;
        const float thickness = 0.18f;
        var up = Vector3.Up * thickness;
        foreach (float side in new[] { 1f, -1f })
        {
            var eaveLeft = new Vector3(-x * side, eaveY, eaveZ * side);
            var eaveRight = new Vector3(x * side, eaveY, eaveZ * side);
            var ridgeRight = new Vector3(x * side, _walls + rise, 0);
            var ridgeLeft = new Vector3(-x * side, _walls + rise, 0);
            _surfaces.Quad(tiles, eaveLeft + up, eaveRight + up, ridgeRight + up, ridgeLeft + up);
            _surfaces.Quad(CityMaterials.White, ridgeLeft, ridgeRight, eaveRight, eaveLeft);
            _surfaces.Quad(CityMaterials.White, eaveLeft, eaveRight, eaveRight + up, eaveLeft + up);
            _surfaces.Quad(CityMaterials.White, eaveRight, ridgeRight, ridgeRight + up, eaveRight + up);
            _surfaces.Quad(CityMaterials.White, ridgeLeft, eaveLeft, eaveLeft + up, ridgeLeft + up);

            // Regenrinne und Fallrohr
            _surfaces.Box(CityMaterials.Metal, new Vector3(0, eaveY + 0.10f, (eaveZ + 0.07f) * side), new Vector3(x * 2, 0.13f, 0.14f));
            _surfaces.Box(CityMaterials.Metal, new Vector3((_width / 2 - 0.25f) * side, _walls / 2, (half + 0.08f) * side), new Vector3(0.10f, _walls, 0.10f));

            // Giebeldreieck als Viereck mit doppelter Spitze
            float end = _width / 2 * side;
            var peak = new Vector3(end, _walls + rise, 0);
            _surfaces.Quad(gable, new Vector3(end, _walls, half * side), new Vector3(end, _walls, -half * side), peak, peak);
        }

        _surfaces.Box(tiles, new Vector3(0, _walls + rise + thickness, 0), new Vector3(x * 2, 0.14f, 0.34f));
        _surfaces = _shell;
    }

    /// <summary>Walmdach: Alle vier Seiten fallen zur Traufe ab.</summary>
    private void AddHippedRoof(Material tiles)
    {
        _surfaces = _roof;
        float rise = (float)_building.Height - _walls;
        float x = _width / 2 + RoofOverhang;
        float z = _depth / 2 + RoofOverhang;
        float ridge = (_width - _depth) / 2 + 0.6f;
        float eave = _walls - RoofOverhang * rise / (_depth / 2);
        var left = new Vector3(-ridge, _walls + rise, 0);
        var right = new Vector3(ridge, _walls + rise, 0);
        foreach (float side in new[] { 1f, -1f })
        {
            var a = new Vector3(-x * side, eave, z * side);
            var b = new Vector3(x * side, eave, z * side);
            var c = new Vector3(x * side, eave, -z * side);
            Vector3 near = side > 0 ? left : right;
            Vector3 far = side > 0 ? right : left;
            _surfaces.Quad(tiles, a, b, far, near);
            _surfaces.Quad(tiles, b, c, far + Vector3.Forward * 0.01f * side, far + Vector3.Back * 0.01f * side);
            _surfaces.Box(CityMaterials.White, new Vector3(0, eave - 0.06f, z * side), new Vector3(x * 2, 0.16f, 0.12f));
            _surfaces.Box(CityMaterials.White, new Vector3(x * side, eave - 0.06f, 0), new Vector3(0.12f, 0.16f, z * 2));
        }

        _surfaces.Quad(CityMaterials.White, new Vector3(-x, eave, -z), new Vector3(x, eave, -z), new Vector3(x, eave, z), new Vector3(-x, eave, z));
        _surfaces.Box(tiles, new Vector3(0, _walls + rise, 0), new Vector3(ridge * 2 + 0.3f, 0.16f, 0.32f));
        _surfaces = _shell;
    }

    /// <summary>Erker mit Balkon darüber auf der Gartenseite.</summary>
    private void AddBay()
    {
        Facade garden = _facesNorth ? South : North;
        float x = _width * 0.27f;
        Box(garden, CityMaterials.White, x, 1.5f, 0.9f, 3.6f, 3.0f, 1.8f);
        AddWindow(garden, x, 1.7f, new Vector2(3.0f, 1.9f), CityMaterials.Anthracite, 1.8f, true);
        Box(garden, CityMaterials.Anthracite, x, 3.55f, 1.75f, 3.6f, 0.9f, 0.06f);
    }

    private void AddSolarPanels()
    {
        _surfaces = _roof;
        float rise = (float)_building.Height - _walls;
        float half = _depth / 2;
        Vector3 up = new Vector3(0, rise, -half).Normalized();
        Vector3 middle = new Vector3(0, _walls + rise * 0.5f, half * 0.5f) + Vector3.Right.Cross(up) * 0.24f;
        for (int column = 0; column < 6; column++)
        {
            for (int row = 0; row < 2; row++)
            {
                Vector3 center = middle + Vector3.Right * ((column - 2.5f) * 1.12f - 0.8f) + up * (row - 0.5f) * 1.75f;
                _surfaces.Box(CityMaterials.Solar, center, Vector3.Right, up, new Vector3(1.05f, 1.68f, 0.05f));
            }
        }

        _surfaces = _shell;
    }

    private void AddChimney(float x, float size)
    {
        _surfaces = _roof;
        float top = (float)_building.Height + 0.9f;
        var place = new Vector3(x, top - 1.1f, -_depth * 0.10f);
        _surfaces.Box(CityMaterials.Brick, place, new Vector3(size, 2.2f, size * 0.8f));
        _surfaces.Box(CityMaterials.Curb, place + Vector3.Up * 1.14f, new Vector3(size + 0.16f, 0.10f, size * 0.8f + 0.16f));
        _surfaces.Box(CityMaterials.Dark, place + Vector3.Up * 1.25f, new Vector3(size * 0.4f, 0.2f, size * 0.4f));
        _surfaces = _shell;
    }

    private void AddRoofWindow(float x)
    {
        _surfaces = _roof;
        float rise = (float)_building.Height - _walls;
        float half = _depth / 2;
        var along = new Vector3(0, rise, -half);
        Vector3 up = along.Normalized();
        Vector3 center = new Vector3(x, _walls + rise * 0.5f, half * 0.5f) + Vector3.Right.Cross(up) * 0.20f;
        _surfaces.Box(CityMaterials.Anthracite, center, Vector3.Right, up, new Vector3(1.0f, 1.3f, 0.14f));
        Vector3 face = center + Vector3.Right.Cross(up) * 0.08f;
        Vector3 right = Vector3.Right * 0.42f;
        Vector3 rising = up * 0.56f;
        _surfaces.Quad(CityMaterials.Glass, face - right - rising, face + right - rising, face + right + rising, face - right + rising, true, new Color(0.31f, 0, 0));
        _surfaces = _shell;
    }

    private void AddFlatRoof(Material trim)
    {
        _surfaces = _roof;
        _surfaces.Floor(CityMaterials.Gravel, new Vector3(0, _walls, 0), _width, _depth);
        foreach (Facade side in new[] { South, North, East, West })
        {
            Box(side, CityMaterials.Curb, 0, _walls + ParapetHeight / 2 - 0.1f, -0.13f, side.Width, ParapetHeight + 0.2f, 0.30f);
            Box(side, trim, 0, _walls + ParapetHeight, -0.11f, side.Width + 0.1f, 0.14f, 0.40f);
        }
        _surfaces = _shell;
    }

    private void AddSkylights(int rows, float length)
    {
        _surfaces = _roof;
        for (int i = 0; i < rows; i++)
        {
            var place = new Vector3((i - (rows - 1) / 2f) * _width / (rows + 0.5f), _walls + 0.3f, 0);
            float depth = Mathf.Min(length, _depth * 0.6f);
            _surfaces.Box(CityMaterials.Curb, place, new Vector3(2.4f, 0.6f, depth));
            foreach (float side in new[] { 1f, -1f })
            {
                Vector3 eave = place + new Vector3(1.15f * side, 0.3f, 0);
                Vector3 ridge = place + Vector3.Up * 1.0f;
                Vector3 along = Vector3.Forward * (depth / 2 - 0.05f) * side;
                _surfaces.Quad(CityMaterials.Glass, eave - along, eave + along, ridge + along, ridge - along, true, new Color(0.4f, 1, 0));
                for (float at = -depth / 2 + 0.1f; at <= depth / 2; at += 1.6f)
                {
                    Vector3 middle = (eave + ridge) / 2 + Vector3.Back * at;
                    _surfaces.Box(CityMaterials.White, middle, Vector3.Back, (ridge - eave).Normalized(), new Vector3(0.08f, 1.36f, 0.06f));
                }
            }
        }
        _surfaces = _shell;
    }

    private void AddVent(Vector3 place, float size)
    {
        _surfaces = _roof;
        place.Y = _walls + size * 0.3f;
        _surfaces.Box(CityMaterials.Metal, place, new Vector3(size, size * 0.6f, size * 0.7f));
        _surfaces.Box(CityMaterials.Dark, place + Vector3.Back * (size * 0.36f), new Vector3(size * 0.8f, size * 0.4f, 0.04f));
        _surfaces.Box(CityMaterials.Anthracite, place + Vector3.Up * (size * 0.33f), new Vector3(size * 0.45f, size * 0.10f, size * 0.45f));
        _surfaces = _shell;
    }

    private void AddBalconies()
    {
        for (int floor = 1; floor < _plan.Floors; floor++)
        {
            for (int column = 0; column < _plan.Columns; column++)
            {
                float x = (column + 0.5f) * _width / _plan.Columns - _width / 2;
                float y = floor * _plan.FloorHeight + 0.5f;
                Box(North, CityMaterials.Curb, x, y, 0.75f, 6.4f, 0.16f, 1.5f);
                Box(North, CityMaterials.BlockAccent, x, y + 0.55f, 1.46f, 6.4f, 0.85f, 0.06f);
                Box(North, CityMaterials.Metal, x, y + 1.05f, 1.46f, 6.4f, 0.06f, 0.07f);
                foreach (float edge in new[] { -3.17f, 3.17f })
                    Box(North, CityMaterials.BlockAccent, x + edge, y + 0.55f, 0.75f, 0.06f, 0.85f, 1.5f);
            }
        }
    }

    private void AddSign(Facade side, string text, float x, float y, float height, Color color, float offset)
    {
        var sign = new MeshInstance3D
        {
            Mesh = new TextMesh { Text = text, FontSize = 64, PixelSize = height / 48, Depth = 0.08f },
            MaterialOverride = new StandardMaterial3D { AlbedoColor = color, Roughness = 0.5f, EmissionEnabled = true, Emission = color, EmissionEnergyMultiplier = 0.25f },
            Transform = new Transform3D(new Basis(side.Right, Vector3.Up, side.Normal), side.At(x, y, offset))
        };
        _signs.AddChild(sign);
    }

    private void Box(Facade side, Material material, float x, float y, float offset, float width, float height, float depth)
    {
        _surfaces.Box(material, side.At(x, y, offset), side.Right, Vector3.Up, new Vector3(width, height, depth));
    }

    /// <summary>Außenwand mit Fußpunkt in der Mitte und Richtung nach rechts, von außen gesehen.</summary>
    private readonly struct Facade
    {
        public Facade(Vector3 origin, Vector3 right, float width)
        {
            Origin = origin;
            Right = right;
            Width = width;
        }

        public Vector3 Origin { get; }
        public Vector3 Right { get; }
        public float Width { get; }
        public Vector3 Normal => Right.Cross(Vector3.Up);

        public Vector3 At(float x, float y, float offset) => Origin + Right * x + Vector3.Up * y + Normal * offset;
    }
}
