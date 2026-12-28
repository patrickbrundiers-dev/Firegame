using System;
using System.Linq;
using FireCommand.Domain.World;
using Godot;

namespace FireCommand.Game.City;

/// <summary>Gebäude im Dorf: Fachwerkhäuser, Scheunen und der Anbau des Gerätehauses.</summary>
public sealed partial class BuildingBuilder
{
    private const float BeamWidth = 0.2f;

    /// <summary>Unten Backstein, oben Fachwerk, darüber ein steiles Dach. Mit Aufschrift wird daraus ein Gasthaus oder Laden.</summary>
    private void BuildFarmhouse()
    {
        AddWalls(CityMaterials.TimberInfill);
        AddPlinth(0.4f);
        float ground = _plan.FloorHeight;
        bool isPublic = _building.Sign != null;
        foreach (Facade side in new[] { South, North, East, West })
        {
            bool isLong = side.Normal.X == 0;
            Box(side, CityMaterials.Brick, 0, ground / 2, 0.03f, side.Width + 0.06f, ground, 0.06f);
            float[] windows = (isLong ? _plan.LongSide(side.Width) : _plan.Gable()).ToArray();
            AddTimberFrame(side, windows, ground, _walls);
            for (int floor = 0; floor < _plan.Floors; floor++)
            {
                float y = (floor + FacadePlan.WindowShare) * ground;
                foreach (float x in windows)
                {
                    if (floor == 0 && isLong && Mathf.Abs(x) < 1.7f)
                        continue;
                    AddWindow(side, x, y, _plan.WindowSize, CityMaterials.White, 0.06f, true);
                    foreach (float edge in new[] { -1f, 1f })
                        Box(side, _variant % 2 == 0 ? CityMaterials.ShutterGreen : CityMaterials.Door, x + edge * (_plan.WindowSize.X / 2 + 0.24f), y, 0.12f, 0.36f, _plan.WindowSize.Y, 0.05f);
                }
            }
        }

        AddDoor(South, 0, 1.4f, 2.3f, CityMaterials.Door, canopy: isPublic, 0.06f);
        AddDoor(North, 0, 1.4f, 2.3f, CityMaterials.Door, canopy: isPublic, 0.06f);
        AddPitchedRoof(CityMaterials.TimberInfill, CityMaterials.Roof(0));
        AddGableTimber();
        AddChimney(_width * 0.22f, 0.8f);
        if (!isPublic)
            return;

        Facade front = _facesNorth ? North : South;
        Box(front, CityMaterials.Door, 0, ground + 0.32f, 0.2f, _building.Sign.Length * 0.62f, 0.85f, 0.12f);
        AddSign(front, _building.Sign, 0, ground + 0.32f, 0.75f, SignLight, 0.28f);
        AddRoofWindow(-_width * 0.2f);
        AddRoofWindow(_width * 0.05f);
    }

    /// <summary>Ständer, Riegel und Streben zwischen den Fenstern des Obergeschosses.</summary>
    private void AddTimberFrame(Facade side, float[] windows, float bottom, float top)
    {
        const float offset = 0.05f;
        foreach (float y in new[] { bottom + 0.1f, top - 0.1f })
            Box(side, CityMaterials.Timber, 0, y, offset, side.Width + 0.1f, BeamWidth, 0.12f);
        float[] posts = windows.SelectMany(x => new[] { x - _plan.WindowSize.X / 2 - 0.6f, x + _plan.WindowSize.X / 2 + 0.6f })
            .Append(-side.Width / 2 + 0.1f).Append(side.Width / 2 - 0.1f).OrderBy(x => x).ToArray();
        float height = top - bottom;
        float last = float.MinValue;
        foreach (float x in posts)
        {
            if (x - last < 0.5f || Mathf.Abs(x) > side.Width / 2)
                continue;
            last = x;
            Box(side, CityMaterials.Timber, x, bottom + height / 2, offset, BeamWidth, height, 0.12f);
        }

        foreach (float edge in new[] { -1f, 1f })
        {
            const float run = 1.0f;
            var up = (Vector3.Up * height + side.Right * run * edge).Normalized();
            float length = Mathf.Sqrt(height * height + run * run) - 0.1f;
            Vector3 center = side.At(edge * (side.Width / 2 - run / 2 - 0.15f), bottom + height / 2, offset);
            _surfaces.Box(CityMaterials.Timber, center, up.Cross(side.Normal), up, new Vector3(BeamWidth * 0.8f, length, 0.1f));
        }
    }

    private void AddGableTimber()
    {
        _surfaces = _roof;
        float rise = (float)_building.Height - _walls;
        foreach (Facade side in new[] { East, West })
        {
            Box(side, CityMaterials.Timber, 0, _walls + rise / 2 - 0.1f, 0.05f, BeamWidth, rise - 0.3f, 0.12f);
            Box(side, CityMaterials.Timber, 0, _walls + rise * 0.45f, 0.05f, side.Width * 0.53f, BeamWidth, 0.12f);
            foreach (float edge in new[] { -1f, 1f })
                Box(side, CityMaterials.Timber, edge * side.Width * 0.2f, _walls + rise * 0.24f, 0.05f, BeamWidth, rise * 0.42f, 0.12f);
        }

        _surfaces = _shell;
    }

    /// <summary>Scheune aus Holz auf gemauertem Sockel mit großen Toren auf beiden Längsseiten.</summary>
    private void BuildBarn()
    {
        AddWalls(CityMaterials.BarnWood);
        AddPlinth(0.9f);
        AddWindowGrid(South, _width, CityMaterials.Timber, false);
        AddWindowGrid(North, _width, CityMaterials.Timber, false);
        AddGableWindows(CityMaterials.Timber);
        AddDoorAt(South, 0, CityMaterials.Timber);
        AddDoorAt(North, 0, CityMaterials.Timber);
        foreach (Facade side in new[] { South, North })
        {
            foreach (float x in new[] { -_width * 0.27f, _width * 0.27f })
            {
                const float width = 4.2f;
                const float height = 2.9f;
                Box(side, CityMaterials.White, x, height / 2, 0.05f, width + 0.3f, height + 0.15f, 0.1f);
                foreach (float leaf in new[] { -1f, 1f })
                {
                    float middle = x + leaf * width / 4;
                    Box(side, CityMaterials.ShutterGreen, middle, height / 2, 0.1f, width / 2 - 0.05f, height, 0.1f);
                    Vector3 up = (Vector3.Up * height + side.Right * leaf * width / 2).Normalized();
                    _surfaces.Box(CityMaterials.White, side.At(middle, height / 2, 0.17f), up.Cross(side.Normal), up, new Vector3(0.14f, 3.4f, 0.04f));
                }
            }
        }

        AddPitchedRoof(CityMaterials.BarnWood, CityMaterials.Roof(2));
    }

    /// <summary>
    /// Roter Anbau des Gerätehauses: zwei Geschosse mit Fensterbändern über einem hellen Klinkersockel,
    /// zur Halle hin ein dunkles Verbindungsstück.
    /// </summary>
    private void BuildVolunteerStation()
    {
        const float base_ = 1.0f;
        const float link = 2.2f;
        AddWalls(CityMaterials.StationRed);
        AddFlatRoof(CityMaterials.Anthracite);
        foreach (Facade side in new[] { South, North, East, West })
            Box(side, CityMaterials.LightBrick, 0, base_ / 2, 0.04f, side.Width + 0.16f, base_, 0.08f);
        foreach ((Facade side, float towardsHall) in new[] { (South, 1f), (North, -1f), (West, 0f) })
        {
            float free = side.Width - (towardsHall == 0 ? 0 : link);
            float center = -towardsHall * link / 2;
            if (towardsHall != 0)
                Box(side, CityMaterials.Anthracite, towardsHall * (side.Width - link) / 2, _walls / 2, 0.06f, link, _walls, 0.12f);
            for (int floor = 0; floor < 2; floor++)
            {
                float y = (floor + 0.58f) * _walls / 2;
                float width = free - 2.4f;
                // Neben den Türen beginnt das Fensterband erst weiter außen.
                Box(side, CityMaterials.Anthracite, center, y, 0.05f, width + 0.2f, 1.6f, 0.1f);
                int panes = Mathf.RoundToInt(width / 1.6f);
                for (int i = 0; i < panes; i++)
                    AddPane(side, center + (i - (panes - 1) / 2f) * width / panes, y, new Vector2(width / panes - 0.1f, 1.45f), 0.11f, shop: false);
            }
        }

        // Alarmeingang vom Parkplatz und Haupteingang zur Straße
        foreach (Facade side in new[] { West, North })
        {
            float x = side.Normal.X == 0 ? 0.8f : 0;
            Box(side, CityMaterials.StationRed, x, 1.9f, 0.08f, 2.6f, 3.4f, 0.12f);
            AddDoor(side, x, 1.6f, 2.4f, CityMaterials.Anthracite, canopy: true, 0.14f);
        }

        AddVent(new Vector3(-_width * 0.2f, 0, _depth * 0.2f), 1.8f);
        AddVent(new Vector3(_width * 0.15f, 0, -_depth * 0.2f), 1.4f);
    }

    /// <summary>Graue Buchstaben und rundes Wappen über den Toren des Gerätehauses.</summary>
    private void AddVolunteerSign(Facade front, float center)
    {
        var gray = new Color(0.74f, 0.76f, 0.78f);
        float y = (StationGates.Height + 0.4f + _walls) / 2;
        AddSign(front, "FREIWILLIGE FEUERWEHR", center - 4.4f, y, 0.85f, gray, 0.08f);
        AddSign(front, _building.Sign, center + 9.2f, y, 0.85f, gray, 0.08f);

        // Erfundenes Wappen: Wellen und Brücke auf Rot
        Vector3 place = front.At(center + 3.9f, y, 0.03f);
        _surfaces.Lathe(CityMaterials.White, place, front.Normal, 24, false, new Vector2(0.62f, 0), new Vector2(0.62f, 0.08f), new Vector2(0.001f, 0.08f));
        _surfaces.Lathe(CityMaterials.Red, place, front.Normal, 24, false, new Vector2(0.52f, 0), new Vector2(0.52f, 0.1f), new Vector2(0.001f, 0.1f));
        Box(front, CityMaterials.White, center + 3.9f, y + 0.08f, 0.14f, 0.7f, 0.12f, 0.03f);
        foreach (float x in new[] { -0.25f, 0, 0.25f })
            Box(front, CityMaterials.White, center + 3.9f + x, y - 0.06f, 0.14f, 0.08f, 0.2f, 0.03f);
        Box(front, CityMaterials.PoliceBlue, center + 3.9f, y - 0.26f, 0.14f, 0.7f, 0.12f, 0.03f);
    }
}
