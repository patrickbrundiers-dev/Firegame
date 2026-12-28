using System.Linq;
using FireCommand.Game.Presentation;
using Godot;

namespace FireCommand.Game.City;

/// <summary>Neuere Bauten: Wohnhäuser mit Flachdach und Loggien, Baulücken in Altbauzeilen, Büro- und Kaufhäuser.</summary>
public sealed partial class BuildingBuilder
{
    /// <summary>Wohnblock mit Balkonen nach Süden und zurückgesetztem Dachgeschoss.</summary>
    private void BuildModernFlats()
    {
        Material wall = _variant % 2 == 0 ? CityMaterials.OfficeWall : CityMaterials.HouseWall(1);
        Material accent = _variant % 2 == 0 ? CityMaterials.LightBrick : CityMaterials.Timbering;
        AddWalls(wall);
        AddPlinth(0.4f);
        AddFlatRoof(CityMaterials.Anthracite);
        foreach (float x in new[] { -_width / 4, _width / 4 })
        {
            // Treppenhäuser mit durchgehendem Glasband auf der Straßenseite
            Box(North, accent, x, _walls / 2, 0.1f, 4.2f, _walls + 0.3f, 0.2f);
            for (int floor = 1; floor < _plan.Floors; floor++)
                AddWindow(North, x, (floor + 0.5f) * _plan.FloorHeight, new Vector2(1.6f, 2.3f), CityMaterials.Anthracite, 0.2f, false);
            AddDoor(North, x, 1.8f, 2.4f, CityMaterials.Anthracite, canopy: true, 0.2f);
        }

        for (int floor = 0; floor < _plan.Floors; floor++)
        {
            float y = (floor + FacadePlan.WindowShare) * _plan.FloorHeight;
            foreach (float x in _plan.LongSide(_width))
            {
                AddWindow(South, x, y - 0.25f, new Vector2(2.0f, 2.1f), CityMaterials.Anthracite, 0, false);
                if (Mathf.Abs(Mathf.Abs(x) - _width / 4) > 3.2f)
                    AddWindow(North, x, y, _plan.WindowSize, CityMaterials.Anthracite, 0, true);
            }

            foreach (Facade side in new[] { East, West })
                AddWindow(side, 2.6f, y, _plan.WindowSize, CityMaterials.Anthracite, 0, true);
            if (floor == 0)
                continue;

            for (int column = 0; column < _plan.Columns; column++)
                AddBalcony(South, (column + 0.5f) * _width / _plan.Columns - _width / 2, floor * _plan.FloorHeight, 6.6f, 1.8f);
        }

        AddSetBackFloor(wall, 2.2f);
    }

    /// <summary>Einfamilienhaus der letzten Jahre: Putz und Holz, Flachdach mit Solarzellen, große Fenster zum Garten, Carport.</summary>
    private void BuildCube()
    {
        Material wall = _variant % 3 == 2 ? CityMaterials.OfficeWall : CityMaterials.HouseWall(1);
        Material accent = _variant % 2 == 0 ? CityMaterials.Timbering : CityMaterials.Anthracite;
        Facade front = _facesNorth ? North : South;
        Facade garden = _facesNorth ? South : North;
        AddWalls(wall);
        AddPlinth(0.25f);
        AddFlatRoof(CityMaterials.Anthracite);
        Box(front, accent, -_width * 0.24f, _walls / 2, 0.04f, _width * 0.46f, _walls, 0.08f);
        AddDoor(front, 0.6f, 1.2f, 2.25f, CityMaterials.Anthracite, canopy: true, 0.02f);
        AddWindow(front, -_width * 0.26f, 1.7f, new Vector2(1.6f, 1.2f), CityMaterials.Anthracite, 0.08f, false);
        AddWindow(front, _width * 0.3f, 1.65f, new Vector2(1.9f, 1.3f), CityMaterials.Anthracite, 0, false);
        AddWindow(front, -_width * 0.26f, 4.7f, new Vector2(3.2f, 1.4f), CityMaterials.Anthracite, 0.08f, false);
        AddWindow(front, _width * 0.27f, 4.6f, new Vector2(1.5f, 1.9f), CityMaterials.Anthracite, 0, false);
        AddWindow(garden, -_width * 0.2f, 1.35f, new Vector2(5.2f, 2.3f), CityMaterials.Anthracite, 0, false);
        AddWindow(garden, _width * 0.3f, 1.5f, new Vector2(1.8f, 1.8f), CityMaterials.Anthracite, 0, false);
        foreach (float x in new[] { -_width * 0.3f, 0, _width * 0.3f })
            AddWindow(garden, x, 4.55f, new Vector2(1.9f, 2.1f), CityMaterials.Anthracite, 0, false);
        foreach (Facade side in new[] { East, West })
        {
            AddWindow(side, 1.8f, 1.8f, new Vector2(1.1f, 1.3f), CityMaterials.Anthracite, 0, false);
            AddWindow(side, -1.6f, 4.8f, new Vector2(1.4f, 1.3f), CityMaterials.Anthracite, 0, false);
        }

        _surfaces = _roof;
        for (int i = 0; i < 4; i++)
        {
            var place = new Vector3((i - 1.5f) * 2.3f, _walls + 0.5f, _depth * 0.1f);
            _surfaces.Box(CityMaterials.Solar, place, Vector3.Right, new Vector3(0, 0.3f, -1).Normalized(), new Vector3(2.0f, 3.2f, 0.06f));
        }

        _surfaces = _shell;
    }

    /// <summary>Balkon mit Glasbrüstung und schmalen Stützen.</summary>
    private void AddBalcony(Facade side, float x, float y, float width, float depth)
    {
        Box(side, CityMaterials.Curb, x, y + 0.02f, depth / 2, width, 0.18f, depth);
        Box(side, CityMaterials.Metal, x, y + 1.12f, depth - 0.05f, width, 0.05f, 0.06f);
        AddPane(side, x, y + 0.62f, new Vector2(width - 0.1f, 0.9f), depth - 0.05f, shop: false);
        foreach (float edge in new[] { -1f, 1f })
        {
            Box(side, CityMaterials.Anthracite, x + edge * (width / 2 - 0.04f), y + 0.62f, depth / 2, 0.06f, 0.95f, depth);
            Box(side, CityMaterials.Anthracite, x + edge * (width / 2 - 0.1f), y - _plan.FloorHeight / 2, depth - 0.12f, 0.1f, _plan.FloorHeight, 0.1f);
        }
    }

    /// <summary>Zurückgesetztes Dachgeschoss mit Terrasse und Solarzellen.</summary>
    private void AddSetBackFloor(Material wall, float inset)
    {
        _surfaces = _roof;
        const float height = 2.9f;
        float gapEast = _isAttachedEast ? 0 : inset;
        float gapWest = _isAttachedWest ? 0 : inset;
        float width = _width - gapEast - gapWest;
        var center = new Vector3((gapWest - gapEast) / 2, _walls + height / 2, 0);
        _surfaces.Box(wall, center, new Vector3(width, height, _depth - inset * 2));
        _surfaces.Box(CityMaterials.Anthracite, center + Vector3.Up * (height / 2 + 0.1f), new Vector3(width + 0.9f, 0.22f, _depth - inset * 2 + 0.9f));
        int panes = Mathf.Max(3, Mathf.RoundToInt(width / 3.2f));
        foreach (float side in new[] { 1f, -1f })
        {
            var facade = new Facade(new Vector3(center.X, _walls, side * (_depth / 2 - inset)), Vector3.Right * side, width);
            for (int i = 0; i < panes; i++)
                AddWindow(facade, (i - (panes - 1) / 2f) * width / panes, 1.35f, new Vector2(2.0f, 2.1f), CityMaterials.Anthracite, 0, false);
        }

        for (int i = 0; i < Mathf.FloorToInt(width / 2.4f); i++)
        {
            var place = new Vector3(center.X - width / 2 + 1.4f + i * 2.4f, _walls + height + 0.55f, 0);
            _surfaces.Box(CityMaterials.Solar, place, Vector3.Right, new Vector3(0, 0.35f, -1).Normalized(), new Vector3(2.1f, 3.4f, 0.06f));
        }

        _surfaces = _shell;
    }

    /// <summary>Neubau in einer Altbauzeile: glatte Front, bodentiefe Fenster, Laden im Erdgeschoss.</summary>
    private void BuildInfill()
    {
        Material wall = _variant % 2 == 0 ? CityMaterials.HouseWall(1) : CityMaterials.LightBrick;
        Facade front = _facesNorth ? North : South;
        Facade[] open = new[] { South, North }.Concat(FreeGables()).ToArray();
        AddWalls(wall, open);
        AddPlinth(0.3f, open);
        AddFlatRoof(CityMaterials.Anthracite);
        foreach (Facade side in open)
        {
            bool isFront = side.Normal == front.Normal;
            int columns = Mathf.RoundToInt(side.Width / 3.6f);
            for (int floor = isFront ? 1 : 0; floor < _plan.Floors; floor++)
            {
                for (int column = 0; column < columns; column++)
                {
                    float x = (column - (columns - 1) / 2f) * side.Width / columns;
                    if (floor == 0 && Mathf.Abs(x) < 1.6f)
                        continue;

                    float y = (floor + 0.5f) * _plan.FloorHeight;
                    AddWindow(side, x, y, new Vector2(1.9f, 2.4f), CityMaterials.Anthracite, 0, false);
                    if (floor > 0)
                        Box(side, CityMaterials.Metal, x, y - 0.75f, 0.14f, 2.1f, 0.9f, 0.04f);
                }
            }
        }

        Box(front, CityMaterials.Anthracite, 0, _plan.FloorHeight - 0.35f, 0.06f, _width, 0.7f, 0.12f);
        AddShopFront(front);
        AddDoorAt(front, 0, CityMaterials.Anthracite);
        AddDoorAt(_facesNorth ? South : North, 0, CityMaterials.Anthracite);
        AddSetBackFloor(wall, 1.8f);
    }

    /// <summary>Mehrgeschossiger Gewerbebau. Glasfassade, Kaufhaus mit Pfeilern oder Hotel mit Lochfassade.</summary>
    private void BuildOffice()
    {
        bool isStore = _building.Sign == "KAUFHAUS";
        bool isHotel = _building.Sign == "HOTEL";
        AddWalls(isStore ? CityMaterials.Sandstone : isHotel ? CityMaterials.TownWall(3) : CityMaterials.Anthracite);
        AddPlinth(0.5f);
        AddFlatRoof(CityMaterials.Anthracite);
        foreach (Facade side in new[] { South, North, East, West })
        {
            if (isStore)
                AddPillarFront(side);
            else if (isHotel)
                AddHotelFront(side);
            else
                AddCurtainWall(side);
        }

        AddDoor(South, 0, 2.0f, 2.5f, CityMaterials.Anthracite, canopy: true, 0.1f);
        AddDoor(North, 0, 2.0f, 2.5f, CityMaterials.Anthracite, canopy: true, 0.1f);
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

    /// <summary>Glasfassade mit senkrechten Lisenen und schmalen Brüstungsbändern.</summary>
    private void AddCurtainWall(Facade side)
    {
        int panes = Mathf.RoundToInt(side.Width / 1.8f);
        float pane = side.Width / panes;
        for (int floor = 0; floor < _plan.Floors; floor++)
        {
            float y = (floor + 0.5f) * _plan.FloorHeight + 0.15f;
            for (int i = 0; i < panes; i++)
                AddPane(side, (i - (panes - 1) / 2f) * pane, y, new Vector2(pane - 0.08f, _plan.FloorHeight - 0.55f), 0.05f, shop: floor == 0);
            Box(side, CityMaterials.Zinc, 0, floor * _plan.FloorHeight + 0.12f, 0.06f, side.Width, 0.34f, 0.12f);
        }

        for (int i = 0; i <= panes; i += 2)
            Box(side, CityMaterials.Metal, (i - panes / 2f) * pane, _walls / 2, 0.16f, 0.09f, _walls, 0.24f);
    }

    /// <summary>Pfeiler aus Naturstein, dazwischen große Fenster und unten Schaufenster.</summary>
    private void AddPillarFront(Facade side)
    {
        int bays = Mathf.RoundToInt(side.Width / 5);
        float bay = side.Width / bays;
        for (int i = 0; i < bays; i++)
        {
            float x = (i - (bays - 1) / 2f) * bay;
            for (int floor = 0; floor < _plan.Floors; floor++)
            {
                float y = (floor + 0.5f) * _plan.FloorHeight;
                Box(side, CityMaterials.Anthracite, x, y, 0.03f, bay - 0.9f, _plan.FloorHeight - 0.5f, 0.06f);
                foreach (float pane in new[] { -1f, 0, 1f })
                    AddPane(side, x + pane * (bay - 1.1f) / 3, y, new Vector2((bay - 1.1f) / 3 - 0.08f, _plan.FloorHeight - 0.7f), 0.07f, shop: floor == 0);
            }
        }

        for (int i = 0; i <= bays; i++)
            Box(side, CityMaterials.Sandstone, (i - bays / 2f) * bay, _walls / 2, 0.18f, 0.8f, _walls, 0.36f);
        Box(side, CityMaterials.Anthracite, 0, _plan.FloorHeight, 0.7f, side.Width - 1, 0.18f, 1.6f);
    }

    private void AddHotelFront(Facade side)
    {
        int columns = Mathf.RoundToInt(side.Width / 3.3f);
        for (int floor = 0; floor < _plan.Floors; floor++)
        {
            float y = (floor + FacadePlan.WindowShare) * _plan.FloorHeight;
            for (int i = 0; i < columns; i++)
            {
                float x = (i - (columns - 1) / 2f) * side.Width / columns;
                if (floor == 0 && Mathf.Abs(x) < 1.8f)
                    continue;
                AddWindow(side, x, y, floor == 0 ? new Vector2(2.6f, 2.4f) : new Vector2(1.6f, 2.0f), CityMaterials.Anthracite, 0, floor > 0);
                if (floor > 0)
                    Box(side, CityMaterials.Terracotta, x + 1.15f, y, 0.03f, 0.55f, 2.1f, 0.06f);
            }
        }

        Box(side, CityMaterials.Terracotta, 0, _plan.FloorHeight + 0.15f, 0.06f, side.Width, 0.3f, 0.12f);
    }
}
