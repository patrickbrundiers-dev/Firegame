using System.Collections.Generic;
using System.Linq;
using FireCommand.Domain.World;
using FireCommand.Game.Presentation;
using Godot;

namespace FireCommand.Game.City;

/// <summary>Richtet den Korb einer Drehleiter auf das nächste gebaute Fenster statt auf die Wand daneben.</summary>
public static class LadderAim
{
    /// <summary>Abstand des Korbbodens von der Fenstermitte nach unten, damit man über die Brüstung einsteigen kann.</summary>
    private const float BelowMiddle = 0.4f;
    private const float UsualHeight = 10;
    private const double Tolerance = 0.05;

    /// <param name="facade">Punkt an der Außenwand eines Gebäudes.</param>
    /// <param name="floor">Gewünschtes Geschoss, null für das nächste zur üblichen Höhe.</param>
    public static Vector3 At(CityLayout layout, MapPoint facade, int? floor)
    {
        Building building = layout.Buildings.FirstOrDefault(b => IsOn(b, facade));
        if (building == null)
            return facade.ToWorld(UsualHeight);

        FacadePlan plan = FacadePlan.Of(layout, building);
        float HeightOf(int level) => (level + FacadePlan.WindowShare) * plan.FloorHeight - BelowMiddle;
        int chosen = floor ?? Enumerable.Range(0, plan.Floors).MinBy(level => Mathf.Abs(HeightOf(level) - UsualHeight));
        bool isGable = System.Math.Abs(System.Math.Abs(facade.X - building.Center.X) - building.Width / 2) < Tolerance;
        IEnumerable<float> windows = isGable ? plan.Gable() : plan.LongSide((float)building.Width);
        double middle = isGable ? building.Center.Z : building.Center.X;
        double along = middle + windows.MinBy(window => System.Math.Abs(middle + window - (isGable ? facade.Z : facade.X)));
        return (isGable ? new MapPoint(facade.X, along) : new MapPoint(along, facade.Z)).ToWorld(HeightOf(chosen));
    }

    private static bool IsOn(Building building, MapPoint point) =>
        System.Math.Abs(point.X - building.Center.X) <= building.Width / 2 + Tolerance
        && System.Math.Abs(point.Z - building.Center.Z) <= building.Depth / 2 + Tolerance;
}
