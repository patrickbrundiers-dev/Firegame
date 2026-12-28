using System;
using System.Collections.Generic;
using System.Linq;
using FireCommand.Domain.World;
using FireCommand.Game.Presentation;
using Godot;

namespace FireCommand.Game.City;

/// <summary>Gebäude der Innenstadt: Altbauten, Rathaus, Kirche, Schule, Bahnhof und Tribüne.</summary>
public sealed partial class BuildingBuilder
{
    private static readonly string[] Shops =
        { "BÄCKEREI", "APOTHEKE", "CAFÉ", "BLUMEN", "FRISEUR", "BÜCHER", "OPTIKER", "EISDIELE", "SCHUHE", "IMBISS", "FAHRRÄDER" };

    private static readonly Color SignLight = new(0.95f, 0.93f, 0.86f);

    /// <summary>Haus einer geschlossenen Zeile: Laden im Erdgeschoss, darüber drei Wohngeschosse mit Gesims und Gauben.</summary>
    private void BuildTownhouse()
    {
        if (FacadePlan.IsTerrace(_building))
        {
            BuildTerrace();
            return;
        }

        if (!_isSite && _variant % 7 == 3)
        {
            BuildInfill();
            return;
        }

        bool isBrick = _variant % 6 == 0;
        Material wall = isBrick ? CityMaterials.Brick : CityMaterials.TownWall(_variant);
        Facade front = _facesNorth ? North : South;
        Facade back = _facesNorth ? South : North;
        List<Facade> gables = FreeGables();
        Facade[] open = new[] { South, North }.Concat(gables).ToArray();
        AddWalls(wall, open);
        AddPlinth(0.5f, open);

        // An Einsatzorten müssen alle Fenster zum Brandmodell passen, deshalb ohne Laden.
        bool hasShop = !_isSite && _variant % 5 != 2;
        float ground = _plan.FloorHeight;
        foreach (Facade side in open)
        {
            bool isFront = side.Normal == front.Normal;
            bool isGable = side.Normal.X != 0;
            bool isShop = hasShop && isFront;
            float[] columns = isGable ? new[] { -_depth * 0.28f, 0, _depth * 0.28f } : _plan.LongSide(_width).ToArray();
            for (int floor = isShop ? 1 : 0; floor < _plan.Floors; floor++)
            {
                float y = (floor + FacadePlan.WindowShare) * ground;
                foreach (float x in columns)
                {
                    if (floor == 0 && !isGable && Mathf.Abs(x) < 1.6f)
                        continue;
                    AddWindow(side, x, y, _plan.WindowSize, CityMaterials.White, 0, true);
                    Box(side, CityMaterials.Trim, x, y + _plan.WindowSize.Y / 2 + 0.16f, 0.07f, _plan.WindowSize.X + 0.36f, 0.14f, 0.14f);

                    // Im ersten Stock tragen die Fenster eine Verdachung.
                    if (floor == 1 && !isBrick && (isFront || isGable))
                        Box(side, CityMaterials.Trim, x, y + _plan.WindowSize.Y / 2 + 0.42f, 0.14f, _plan.WindowSize.X + 0.6f, 0.12f, 0.28f);
                }
            }

            Box(side, CityMaterials.Trim, 0, ground, 0.08f, side.Width + 0.2f, 0.24f, 0.16f);
            Box(side, CityMaterials.Trim, 0, _walls - 0.18f, 0.12f, side.Width + 0.4f, 0.36f, 0.24f);
            if (isShop)
                AddShopFront(side);
            else if (!isBrick && (isFront || isGable))
                AddRustication(side, ground);
        }

        if (!_isSite && !isBrick && _variant % 4 == 1)
            AddOriel(front, wall);
        AddDoorAt(front, 0, CityMaterials.Door);
        AddDoorAt(back, 0, CityMaterials.Door);
        bool hasMansard = !_isSite && _variant % 3 == 1;
        AddTownRoof(wall, hasMansard ? CityMaterials.Slate : CityMaterials.Roof(_variant), hasMansard);
        AddChimney(_width * (_variant % 2 == 0 ? 0.28f : -0.28f), 0.8f);
        AddDormers(_variant % 3 == 0 ? 3 : 2);
    }

    /// <summary>Seiten, an die kein Nachbarhaus anschließt.</summary>
    private List<Facade> FreeGables()
    {
        var gables = new List<Facade>();
        if (!_isAttachedEast) gables.Add(East);
        if (!_isAttachedWest) gables.Add(West);
        return gables;
    }

    /// <summary>Waagerechte Fugen im Putz des Erdgeschosses.</summary>
    private void AddRustication(Facade side, float ground)
    {
        for (float y = 0.95f; y < ground - 0.3f; y += 0.55f)
            Box(side, CityMaterials.Trim, 0, y, 0.012f, side.Width, 0.05f, 0.03f);
    }

    /// <summary>Erker über dem Eingang vom ersten bis zum dritten Stock.</summary>
    private void AddOriel(Facade side, Material wall)
    {
        const float width = 3.4f;
        const float depth = 0.9f;
        float bottom = _plan.FloorHeight + 0.35f;
        float top = _walls - _plan.FloorHeight * 0.25f;
        Box(side, wall, 0, (bottom + top) / 2, depth / 2, width, top - bottom, depth);
        Box(side, CityMaterials.Trim, 0, bottom, depth / 2, width + 0.2f, 0.3f, depth + 0.2f);
        Box(side, CityMaterials.Copper, 0, top + 0.1f, depth / 2, width + 0.3f, 0.2f, depth + 0.3f);
        for (int floor = 1; floor < _plan.Floors; floor++)
        {
            foreach (float x in new[] { -0.8f, 0.8f })
                AddWindow(side, x, (floor + FacadePlan.WindowShare) * _plan.FloorHeight - 0.1f, new Vector2(1.2f, 1.8f), CityMaterials.White, depth, true);
        }
    }

    /// <summary>
    /// Dach einer Häuserzeile, als Satteldach oder Mansarddach. An freien Enden fällt es auch zur Seite ab,
    /// zum Nachbarn hin schließt eine Brandwand.
    /// </summary>
    private void AddTownRoof(Material wall, Material tiles, bool hasMansard)
    {
        _surfaces = _roof;
        float rise = (float)_building.Height - _walls;
        float half = _depth / 2;
        float eave = _walls - RoofOverhang * rise / half;
        (float Inset, float Y)[] levels = hasMansard
            ? new[] { (-0.35f, _walls), (1.15f, _walls + rise * 0.76f), (half, _walls + rise) }
            : new[] { (-RoofOverhang, eave), (half, _walls + rise) };
        bool hipsEast = !_isAttachedEast && !_isSite;
        bool hipsWest = !_isAttachedWest && !_isSite;
        for (int i = 0; i + 1 < levels.Length; i++)
        {
            (float low, float lowY) = levels[i];
            (float high, float highY) = levels[i + 1];
            Material material = hasMansard && i > 0 ? CityMaterials.RoofFelt : tiles;
            float East(float inset) => _width / 2 - (hipsEast ? inset : 0);
            float West(float inset) => -_width / 2 + (hipsWest ? inset : 0);
            Vector3 Corner(bool isHigh, bool isEast, float side)
            {
                float inset = isHigh ? high : low;
                return new Vector3(isEast ? East(inset) : West(inset), isHigh ? highY : lowY, side * (half - inset));
            }

            _surfaces.Quad(material, Corner(false, false, 1), Corner(false, true, 1), Corner(true, true, 1), Corner(true, false, 1));
            _surfaces.Quad(material, Corner(false, true, -1), Corner(false, false, -1), Corner(true, false, -1), Corner(true, true, -1));
            _surfaces.Quad(hipsEast ? material : wall, Corner(false, true, 1), Corner(false, true, -1), Corner(true, true, -1), Corner(true, true, 1));
            _surfaces.Quad(hipsWest ? material : wall, Corner(false, false, -1), Corner(false, false, 1), Corner(true, false, 1), Corner(true, false, -1));
            if (i > 0)
                continue;

            // Traufe von unten und Regenrinne
            _surfaces.Quad(CityMaterials.White, Corner(false, false, -1), Corner(false, true, -1), Corner(false, true, 1), Corner(false, false, 1));
            foreach (float side in new[] { 1f, -1f })
            {
                Vector3 middle = (Corner(false, false, side) + Corner(false, true, side)) / 2;
                _surfaces.Box(CityMaterials.Metal, middle, new Vector3(East(low) - West(low), 0.14f, 0.14f));
            }

            if (hipsEast)
                _surfaces.Box(CityMaterials.Metal, new Vector3(East(low), lowY, 0), new Vector3(0.14f, 0.14f, _depth - low * 2));
            if (hipsWest)
                _surfaces.Box(CityMaterials.Metal, new Vector3(West(low), lowY, 0), new Vector3(0.14f, 0.14f, _depth - low * 2));
        }

        _surfaces = _shell;
    }

    /// <summary>Reihenhaus mit Vordach vorn und Terrasse mit Sichtschutz zum Garten.</summary>
    private void BuildTerrace()
    {
        Material wall = _variant % 3 == 0 ? CityMaterials.Brick : CityMaterials.HouseWall(_variant);
        var open = new List<Facade> { South, North };
        if (!_isAttachedEast) open.Add(East);
        if (!_isAttachedWest) open.Add(West);
        AddWalls(wall, open.ToArray());
        AddPlinth(0.4f, open.ToArray());
        Facade front = _facesNorth ? North : South;
        Facade garden = _facesNorth ? South : North;
        for (int floor = 0; floor < _plan.Floors; floor++)
        {
            float y = (floor + FacadePlan.WindowShare) * _plan.FloorHeight;
            foreach (float x in new[] { -1.9f, 1.9f })
            {
                if (floor > 0 || x > 0)
                    AddWindow(front, x, y, _plan.WindowSize, CityMaterials.White, 0, true);
                if (floor > 0)
                    AddWindow(garden, x, y, _plan.WindowSize, CityMaterials.White, 0, true);
            }
        }

        AddDoor(front, -1.9f, 1.1f, 2.15f, _variant % 2 == 0 ? CityMaterials.Door : CityMaterials.Anthracite, canopy: true);
        AddWindow(garden, 0.4f, 1.2f, new Vector2(3.2f, 2.2f), CityMaterials.Anthracite, 0, false);
        Box(garden, CityMaterials.Door, -_width / 2 + 0.06f, 0.95f, 2, 0.1f, 1.9f, 4);
        Box(garden, CityMaterials.Curb, 0.2f, 0.03f, 1.8f, _width - 1, 0.06f, 3.4f);
        AddPitchedRoof(wall, CityMaterials.Roof(_building.Id[^3]), 0);
        if (_variant % 4 == 1)
            AddSolarPanels();
        else
            AddRoofWindow(_width * 0.15f);
        AddChimney(_width * 0.34f, 0.6f);
    }

    private void AddDoorAt(Facade side, float x, Material material)
    {
        (float width, float height, float offset) = FacadePlan.EntranceOf(_building);
        AddDoor(side, x, width, height, material, canopy: false, offset);
    }

    private void AddShopFront(Facade side)
    {
        float half = _width / 2 - 0.5f;
        const float door = 1.1f;
        foreach (float edge in new[] { -1f, 1f })
        {
            float center = edge * (door + half) / 2;
            float width = half - door;
            Box(side, CityMaterials.Anthracite, center, 1.45f, 0.04f, width, 2.4f, 0.08f);
            int panes = Mathf.Max(2, Mathf.RoundToInt(width / 1.9f));
            float pane = width / panes;
            for (int i = 0; i < panes; i++)
                AddPane(side, center + (i - (panes - 1) / 2f) * pane, 1.45f, new Vector2(pane - 0.14f, 2.2f), 0.09f, shop: true);
            if (_variant % 3 != 1)
                AddAwning(side, center, width);
        }

        AddSign(side, Shops[_variant % Shops.Length], 0, _plan.FloorHeight - 0.5f, 0.62f, SignLight, 0.10f);
    }

    private void AddAwning(Facade side, float x, float width)
    {
        Vector3 up = (Vector3.Up * 0.9f + side.Normal * -0.35f).Normalized();
        _surfaces.Box(CityMaterials.Awning(_variant), side.At(x, 2.85f, 0.65f), side.Right, up, new Vector3(width, 0.05f, 1.35f));
    }

    /// <summary>Gauben auf beiden Dachseiten.</summary>
    private void AddDormers(int count)
    {
        _surfaces = _roof;
        float rise = (float)_building.Height - _walls;
        float half = _depth / 2;
        foreach (Facade side in new[] { South, North })
        {
            for (int i = 0; i < count; i++)
            {
                float x = (i - (count - 1) / 2f) * _width / count;
                const float back = 2.6f;
                float y = _walls + 1.15f;
                Box(side, CityMaterials.Trim, x, y + 0.35f, -0.9f - back / 2, 1.7f, 1.7f, back);
                AddWindow(side, x, y + 0.45f, new Vector2(1.05f, 1.15f), CityMaterials.White, -0.9f, false);
                Box(side, _variant % 9 == 0 ? CityMaterials.Copper : CityMaterials.Zinc, x, y + 1.28f, -0.8f - back / 2, 2.0f, 0.16f, back + 0.3f);
            }
        }

        _surfaces = _shell;
    }

    /// <summary>Rathaus aus Sandstein mit Mittelrisalit, Freitreppe und Uhrturm.</summary>
    private void BuildTownHall()
    {
        AddWalls(CityMaterials.Sandstone);
        AddPlinth(0.8f);
        foreach (Facade side in new[] { South, North })
        {
            Box(side, CityMaterials.Trim, 0, _walls / 2, 0.2f, 9, _walls, 0.4f);
            foreach (float x in new[] { -4.3f, 4.3f })
                Box(side, CityMaterials.Sandstone, x, _walls / 2, 0.45f, 0.7f, _walls, 0.3f);
            for (int floor = 0; floor < _plan.Floors; floor++)
            {
                float y = (floor + FacadePlan.WindowShare) * _plan.FloorHeight;
                foreach (float x in _plan.LongSide(_width).Where(x => Mathf.Abs(x) > 5))
                {
                    AddWindow(side, x, y, _plan.WindowSize, CityMaterials.White, 0, true);
                    Box(side, CityMaterials.Trim, x, y + 1.35f, 0.08f, 1.9f, 0.18f, 0.18f);
                }

                foreach (float x in new[] { -2.4f, 0, 2.4f })
                {
                    if (floor > 0)
                        AddWindow(side, x, y, _plan.WindowSize, CityMaterials.White, 0.4f, true);
                }

                Box(side, CityMaterials.Trim, 0, (floor + 1) * _plan.FloorHeight - 0.15f, 0.1f, _width, 0.3f, 0.2f);
            }
        }

        AddGableWindows(CityMaterials.White);
        AddDoorAt(South, 0, CityMaterials.Door);
        AddDoorAt(North, 0, CityMaterials.Door);
        for (int step = 0; step < 3; step++)
            Box(South, CityMaterials.Curb, 0, 0.05f + step * 0.05f, 1.6f - step * 0.4f, 8 - step, 0.1f, 1.6f);
        AddPitchedRoof(CityMaterials.Sandstone, CityMaterials.Roof(1));
        AddDormers(5);

        // Uhrturm über dem Eingang
        var tower = new Vector3(0, 0, _depth / 2 - 3.2f);
        float height = (float)_building.Height + 6;
        _surfaces = _roof;
        _surfaces.Box(CityMaterials.Sandstone, tower + Vector3.Up * (height + _walls - 1) / 2, new Vector3(5, height - _walls + 1, 5));
        _surfaces.Box(CityMaterials.Trim, tower + Vector3.Up * height, new Vector3(5.6f, 0.4f, 5.6f));
        foreach (Facade side in Sides(tower, 5))
            AddClock(side, height - 2.2f, 1.35f);
        AddSpire(CityMaterials.Copper, tower + Vector3.Up * (height + 0.2f), 5.2f, 6);
        _surfaces = _shell;
        AddSign(South, _building.Sign, 0, _plan.FloorHeight + 0.2f, 0.9f, new Color(0.18f, 0.14f, 0.10f), 0.55f);
    }

    /// <summary>Kirche mit Längsschiff von Süd nach Nord und Turm über dem Südportal.</summary>
    private void BuildChurch()
    {
        AddWalls(CityMaterials.Sandstone);
        AddPlinth(0.8f);
        foreach (Facade side in new[] { East, West })
        {
            int bays = Mathf.Max(3, Mathf.RoundToInt(side.Width / 6));
            for (int i = 0; i < bays; i++)
            {
                float x = (i - (bays - 1) / 2f) * side.Width / bays;
                AddArchedWindow(side, x, _walls * 0.5f, 1.5f, _walls * 0.55f);
                Box(side, CityMaterials.Sandstone, x + side.Width / bays / 2, _walls * 0.4f, 0.35f, 0.8f, _walls * 0.8f, 0.7f);
            }

            Box(side, CityMaterials.Trim, 0, _walls - 0.15f, 0.1f, side.Width, 0.3f, 0.2f);
        }

        foreach (float x in new[] { -3.6f, 3.6f })
            AddArchedWindow(North, x, _walls * 0.5f, 1.4f, _walls * 0.5f);
        AddDoor(North, 0, 1.2f, 2.3f, CityMaterials.Door, canopy: false);

        _surfaces = _roof;
        float rise = (float)_building.Height - _walls;
        float half = _width / 2 + 0.4f;
        float drop = rise * 0.4f / (_width / 2);
        float end = _depth / 2 + 0.3f;
        foreach (float side in new[] { 1f, -1f })
        {
            var eaveNear = new Vector3(half * side, _walls - drop, end * side);
            var eaveFar = new Vector3(half * side, _walls - drop, -end * side);
            var ridgeFar = new Vector3(0, _walls + rise, -end * side);
            var ridgeNear = new Vector3(0, _walls + rise, end * side);
            _surfaces.Quad(CityMaterials.Roof(1), eaveNear, eaveFar, ridgeFar, ridgeNear);
            _surfaces.Quad(CityMaterials.White, ridgeNear, ridgeFar, eaveFar, eaveNear);
            float wall = _depth / 2 * side;
            var peak = new Vector3(0, _walls + rise, wall);
            _surfaces.Quad(CityMaterials.Sandstone, new Vector3(-_width / 2 * side, _walls, wall), new Vector3(_width / 2 * side, _walls, wall), peak, peak);
        }

        _surfaces = _shell;
        const float size = 6.4f;
        float top = (float)_building.Height + 7;
        var tower = new Vector3(0, 0, _depth / 2 - size / 2 + 0.6f);
        _surfaces.Box(CityMaterials.Sandstone, tower + Vector3.Up * top / 2, new Vector3(size, top, size));
        foreach (Facade side in Sides(tower, size))
        {
            foreach (float y in new[] { top * 0.45f, top * 0.7f })
                Box(side, CityMaterials.Trim, 0, y, 0.08f, size + 0.3f, 0.3f, 0.2f);
            AddClock(side, top * 0.78f, 1.2f);
            foreach (float x in new[] { -1.1f, 1.1f })
                AddArchedWindow(side, x, top * 0.9f, 1.0f, 2.2f);
        }

        AddArchedWindow(Sides(tower, size)[0], 0, top * 0.33f, 1.8f, 3.4f);
        AddDoor(Sides(tower, size)[0], 0, 2.2f, 3.0f, CityMaterials.Door, canopy: false);
        _surfaces.Box(CityMaterials.Trim, tower + Vector3.Up * top, new Vector3(size + 0.6f, 0.4f, size + 0.6f));
        AddSpire(CityMaterials.Copper, tower + Vector3.Up * (top + 0.2f), size + 0.2f, _depth * 0.36f);
    }

    /// <summary>Schulgebäude der Nachkriegszeit mit farbigen Brüstungen.</summary>
    private void BuildSchool()
    {
        AddWalls(CityMaterials.ClinicWall);
        AddPlinth(0.6f);
        AddFlatRoof(CityMaterials.Anthracite);
        foreach (Facade side in new[] { South, North })
        {
            for (int floor = 0; floor < _plan.Floors; floor++)
            {
                float y = (floor + FacadePlan.WindowShare) * _plan.FloorHeight;
                foreach (float x in _plan.LongSide(_width))
                {
                    if (floor == 0 && Mathf.Abs(x) < 3)
                        continue;
                    AddWindow(side, x, y, new Vector2(3.4f, 1.8f), CityMaterials.White, 0, true);
                    Box(side, CityMaterials.Awning(floor), x, y - 1.35f, 0.04f, 3.5f, 0.75f, 0.08f);
                }
            }
        }

        AddGableWindows(CityMaterials.White);
        AddDoorAt(South, 0, CityMaterials.Anthracite);
        AddDoorAt(North, 0, CityMaterials.Anthracite);
        Box(South, CityMaterials.Anthracite, 0, 3.1f, 1.5f, 9, 0.2f, 3);
        foreach (float x in new[] { -4.2f, 4.2f })
            Box(South, CityMaterials.Metal, x, 1.5f, 2.8f, 0.16f, 3, 0.16f);
        AddSign(South, _building.Sign ?? "SCHULE", 0, 3.65f, 1.0f, new Color(0.10f, 0.20f, 0.34f), 2.9f);
        AddVent(new Vector3(-_width * 0.25f, 0, 0), 2.4f);
        AddVent(new Vector3(_width * 0.2f, 0, -_depth * 0.15f), 1.8f);
        AddSkylights(3, 5);
    }

    /// <summary>Backsteinbahnhof mit hohem Mittelbau und Uhr.</summary>
    private void BuildRailwayStation()
    {
        AddWalls(CityMaterials.Brick);
        AddPlinth(0.7f);
        foreach (Facade side in new[] { South, North })
        {
            foreach (float x in _plan.LongSide(_width).Where(x => Mathf.Abs(x) > 8.5f))
            {
                AddArchedWindow(side, x, _plan.FloorHeight * 0.52f, 1.7f, 2.4f);
                AddWindow(side, x, _plan.FloorHeight * 1.55f, new Vector2(1.3f, 1.5f), CityMaterials.White, 0, true);
            }

            Box(side, CityMaterials.Sandstone, 0, _plan.FloorHeight, 0.08f, _width, 0.25f, 0.16f);
        }

        AddGableWindows(CityMaterials.White);
        AddPitchedRoof(CityMaterials.Brick, CityMaterials.Roof(1));
        foreach (float x in new[] { -_width * 0.36f, _width * 0.36f })
            AddChimney(x, 0.9f);

        // Mittelbau mit Halle
        float height = (float)_building.Height + 1.5f;
        float depth = _depth + 2;
        _surfaces.Box(CityMaterials.Brick, Vector3.Up * height / 2, new Vector3(15, height, depth));
        _surfaces.Box(CityMaterials.Sandstone, Vector3.Up * height, new Vector3(15.6f, 0.5f, depth + 0.6f));
        _surfaces.Box(CityMaterials.Gravel, Vector3.Up * (height + 0.26f), new Vector3(14.6f, 0.04f, depth - 0.4f));
        foreach (float turn in new[] { 0f, Mathf.Pi })
        {
            Vector3 right = Vector3.Right.Rotated(Vector3.Up, turn);
            var front = new Facade(right.Cross(Vector3.Up) * depth / 2, right, 15);
            foreach (float x in new[] { -4.8f, 0, 4.8f })
            {
                AddArchedWindow(front, x, 5.4f, 3.0f, 3.4f);
                AddDoor(front, x, 2.2f, 2.6f, CityMaterials.Anthracite, canopy: false);
            }

            Box(front, CityMaterials.Anthracite, 0, 3.15f, 1.3f, 14, 0.18f, 2.6f);
            AddClock(front, height - 2.0f, 1.1f);
            AddSign(front, _building.Sign ?? "BAHNHOF", 0, height - 0.55f, 0.85f, SignLight, 0.12f);
        }
    }

    /// <summary>Überdachte Tribüne mit Blick nach Süden auf das Spielfeld.</summary>
    private void BuildStand()
    {
        const int rows = 6;
        float step = (_depth - 1) / rows;
        for (int row = 0; row < rows; row++)
        {
            float height = 0.5f + row * 0.5f;
            float z = _depth / 2 - (row + 0.5f) * step;
            _surfaces.Box(CityMaterials.Curb, new Vector3(0, height / 2, z), new Vector3(_width, height, step));
            for (float x = -_width / 2 + 0.6f; x < _width / 2 - 0.3f; x += 0.75f)
            {
                if (Mathf.Abs(Mathf.PosMod(x + _width / 2, 10) - 5) < 0.6f)
                    continue;
                _surfaces.Box(row % 2 == 0 ? CityMaterials.PoliceBlue : CityMaterials.White, new Vector3(x, height + 0.2f, z - 0.15f), new Vector3(0.5f, 0.4f, 0.42f));
            }
        }

        AddWalls(CityMaterials.HallSheet, North);
        Vector3 up = new Vector3(0, 1, 0.12f).Normalized();
        _roof.Box(CityMaterials.Anthracite, new Vector3(0, _walls, 0.4f), Vector3.Right, up, new Vector3(_width + 1, 0.2f, _depth + 1.6f));
        for (float x = -_width / 2; x <= _width / 2 + 0.1f; x += _width / 4)
            _surfaces.Box(CityMaterials.Metal, new Vector3(x, _walls / 2, -_depth / 2 + 0.3f), new Vector3(0.25f, _walls, 0.25f));
    }

    private void AddArchedWindow(Facade side, float x, float y, float width, float height)
    {
        Box(side, CityMaterials.Trim, x, y, 0.03f, width + 0.4f, height + 0.3f, 0.06f);
        AddPane(side, x, y, new Vector2(width, height), 0.08f, shop: false);
        const int parts = 6;
        float top = y + height / 2;
        for (int i = 0; i < parts; i++)
        {
            // Halbrunder Abschluss aus schmalen Streifen
            float share = (i + 0.5f) / parts;
            float half = width / 2 * Mathf.Sqrt(1 - share * share);
            Box(side, CityMaterials.Trim, x, top + share * width / 2, 0.03f, half * 2 + 0.4f, width / 2 / parts + 0.01f, 0.06f);
            Box(side, CityMaterials.Dark, x, top + share * width / 2, 0.06f, half * 2, width / 2 / parts, 0.05f);
        }

        Box(side, CityMaterials.Trim, x, y, 0.10f, 0.08f, height, 0.05f);
        Box(side, CityMaterials.Trim, x, y, 0.10f, width, 0.08f, 0.05f);
    }

    private void AddClock(Facade side, float y, float radius)
    {
        Vector3 center = side.At(0, y, 0.02f);
        _surfaces.Lathe(CityMaterials.Anthracite, center, side.Normal, 24, false, new Vector2(radius, 0), new Vector2(radius, 0.12f), new Vector2(radius * 0.9f, 0.12f));
        _surfaces.Lathe(CityMaterials.White, center, side.Normal, 24, false, new Vector2(radius * 0.9f, 0.10f), new Vector2(0.001f, 0.10f));
        foreach ((float turn, float length) in new[] { (0.9f, 0.5f), (2.6f, 0.75f) })
        {
            Vector3 up = Vector3.Up.Rotated(side.Normal, turn);
            _surfaces.Box(CityMaterials.Dark, center + side.Normal * 0.14f + up * radius * length / 2, up.Cross(side.Normal), up, new Vector3(0.1f, radius * length, 0.03f));
        }
    }

    /// <summary>Spitzes Dach mit vier Seiten.</summary>
    private void AddSpire(Material material, Vector3 foot, float size, float height)
    {
        Vector3 peak = foot + Vector3.Up * height;
        foreach (Facade side in Sides(foot, size))
        {
            Vector3 half = side.Right * size / 2;
            _surfaces.Quad(material, side.Origin - half, side.Origin + half, peak + side.Right * 0.02f, peak - side.Right * 0.02f);
        }

        _surfaces.Box(CityMaterials.Metal, peak + Vector3.Up * 0.8f, new Vector3(0.1f, 1.8f, 0.1f));
        _surfaces.Box(CityMaterials.Metal, peak + Vector3.Up * 1.1f, new Vector3(0.8f, 0.1f, 0.1f));
    }
}
