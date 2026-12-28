using System.Collections.Generic;
using System.Linq;
using FireCommand.Domain.Incidents;
using FireCommand.Domain.World;
using Godot;

namespace FireCommand.Game.City;

/// <summary>
/// Verteilung der Fenster eines Gebäudes. Gebäude und Brandeffekte nutzen denselben Plan, damit Flammen
/// genau aus den gebauten Fenstern schlagen.
/// </summary>
public sealed class FacadePlan
{
    /// <summary>Höhe der Fenstermitte als Anteil am Geschoss.</summary>
    public const float WindowShare = 0.55f;

    private const float MaxSpacing = 4.5f;

    private FacadePlan(int floors, int columns, float floorHeight, float spacing, Vector2 windowSize)
    {
        Floors = floors;
        Columns = columns;
        FloorHeight = floorHeight;
        Spacing = spacing;
        WindowSize = windowSize;
    }

    public int Floors { get; }
    public int Columns { get; }
    public float FloorHeight { get; }

    /// <summary>Abstand der beiden Fenster einer Einheit.</summary>
    public float Spacing { get; }

    public Vector2 WindowSize { get; }

    public static FacadePlan Of(CityLayout layout, Building building)
    {
        MapLocation site = layout.IncidentSites.FirstOrDefault(s => s.BuildingId == building.Id);
        IncidentScenario scenario = site == null ? null : IncidentCatalog.All.FirstOrDefault(s => s.SiteId == site.Id);
        (int floors, int columns) = scenario != null ? (scenario.Floors, scenario.Columns) : DefaultGrid(building);
        float spacing = Mathf.Min(MaxSpacing, (float)(building.IsTurned ? building.Depth : building.Width) / columns / 2);
        Vector2 size = building.Kind switch
        {
            BuildingKind.House => new Vector2(1.25f, 1.30f),
            BuildingKind.ApartmentBlock => new Vector2(1.60f, 1.65f),
            BuildingKind.Townhouse when IsTerrace(building) => new Vector2(1.35f, 1.35f),
            BuildingKind.Townhouse => new Vector2(1.25f, 1.85f),
            BuildingKind.TownHall => new Vector2(1.45f, 2.30f),
            BuildingKind.Farmhouse => new Vector2(1.10f, 1.25f),
            BuildingKind.Barn => new Vector2(1.50f, 1.00f),
            _ => new Vector2(2.20f, 1.60f)
        };
        if (building.Kind == BuildingKind.ApartmentBlock && scenario == null)
            size = new Vector2(1.5f, 1.55f);
        return new FacadePlan(floors, columns, WallHeightOf(building) / floors, spacing, size);
    }

    /// <summary>Breite, Höhe und Abstand der Haustür in der Mitte der Südseite von der Wand.</summary>
    public static (float Width, float Height, float Offset) EntranceOf(Building building) => building.Kind switch
    {
        BuildingKind.House => (1.1f, 2.15f, 0),
        BuildingKind.ApartmentBlock => (1.9f, 2.4f, 0.12f),
        BuildingKind.Industrial => (1.2f, 2.2f, 0),
        BuildingKind.Townhouse => (1.4f, 2.5f, 0),
        BuildingKind.TownHall => (2.4f, 3.0f, 0.4f),
        _ => (2.2f, 2.4f, 0)
    };

    /// <summary>Höhe der Außenwände ohne Dach.</summary>
    public static float WallHeightOf(Building building)
    {
        var height = (float)building.Height;
        return height - building.Kind switch
        {
            BuildingKind.House when IsCube(building) => 0,
            BuildingKind.House or BuildingKind.ApartmentBlock or BuildingKind.RailwayStation => Mathf.Min(3f, height * 0.35f),
            BuildingKind.Townhouse => IsTerrace(building) ? 3.6f : 3.9f,
            BuildingKind.TownHall => 5f,
            BuildingKind.Farmhouse => height * 0.45f,
            BuildingKind.Barn => height * 0.42f,
            BuildingKind.Church => 8f,
            _ => 0
        };
    }

    /// <summary>Waagerechte Lage aller Fenster eines Geschosses auf einer Längsseite, gemessen ab der Mitte.</summary>
    public IEnumerable<float> LongSide(float width)
    {
        for (int column = 0; column < Columns; column++)
        {
            float center = (column + 0.5f) * width / Columns - width / 2;
            yield return center - Spacing / 2;
            yield return center + Spacing / 2;
        }
    }

    public IEnumerable<float> Gable() => new[] { -Spacing / 2, Spacing / 2 };

    /// <summary>Reihenhaus mit zwei Geschossen statt eines Altbaus der Innenstadt.</summary>
    public static bool IsTerrace(Building building) => building.Kind == BuildingKind.Townhouse && building.Height < 12;

    public static bool IsBungalow(Building building) => building.Kind == BuildingKind.House && building.Height < 6;

    /// <summary>Neubau mit Flachdach.</summary>
    public static bool IsCube(Building building) => building.Kind == BuildingKind.House && building.Height is > 6 and < 7;

    public static bool IsVilla(Building building) => building.Kind == BuildingKind.House && building.Height > 10;

    private static (int Floors, int Columns) DefaultGrid(Building building) => building.Kind switch
    {
        BuildingKind.House when IsBungalow(building) => (1, 3),
        BuildingKind.House when IsVilla(building) => (2, 3),
        BuildingKind.House => (2, 2),
        BuildingKind.ApartmentBlock => (4, 4),
        BuildingKind.Commercial when building.Height > 12 => (5, 5),
        BuildingKind.FireStation => (2, 6),
        BuildingKind.Clinic => (3, 6),
        BuildingKind.Police => (2, 6),
        BuildingKind.Townhouse when IsTerrace(building) => (2, 1),
        BuildingKind.Townhouse => (4, 2),
        BuildingKind.TownHall => (3, 5),
        BuildingKind.Farmhouse => (2, 3),
        BuildingKind.Barn => (1, 4),
        BuildingKind.School => (3, 7),
        BuildingKind.RailwayStation => (2, 6),
        _ => (1, 5)
    };
}
