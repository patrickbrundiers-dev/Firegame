using FireCommand.Domain.World;
using Godot;

namespace FireCommand.Game.Presentation;

/// <summary>
/// Rechnet zwischen Karte und Godot um. Auf der Karte zeigt Z nach Norden, in Godot nach Süden.
/// Eine Godot-Einheit entspricht einem Meter.
/// </summary>
public static class MapCoordinates
{
    public static Vector3 ToWorld(this MapPoint point, float height = 0)
    {
        return new Vector3((float)point.X, height, -(float)point.Z);
    }

    public static MapPoint ToMap(this Vector3 position)
    {
        return new MapPoint(position.X, -position.Z);
    }
}
