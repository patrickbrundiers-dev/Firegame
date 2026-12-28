using System.Collections.Generic;
using System.Linq;
using FireCommand.Domain.Fire;
using FireCommand.Game.City;
using Godot;

namespace FireCommand.Game.Incidents;

/// <summary>
/// Grundriss eines Einsatzgebäudes und die Wege darin. Der Ursprung liegt mittig auf dem Boden, Süden mit dem
/// Eingang ist +Z. Mehrgeschossige Häuser haben ein Treppenhaus im Süden und einen Flur, Hallen sind ein einziger Raum.
/// </summary>
public sealed class InteriorPlan
{
    public const float CorridorHalf = 1.1f;
    public const float StairHalf = 1.7f;
    public const float DoorWidth = 1.0f;
    private const float StairLane = 0.85f;
    private const float WallGap = 0.9f;
    private const float DoorGap = 0.3f;
    private const float StepEdge = 0.19f;

    /// <summary>Stufe vor der Haustür.</summary>
    public const float StepHeight = 0.1f;

    public InteriorPlan(float width, float depth, FacadePlan facade)
    {
        Width = width;
        Depth = depth;
        Floors = facade.Floors;
        Columns = facade.Columns;
        FloorHeight = facade.FloorHeight;
    }

    public float Width { get; }
    public float Depth { get; }
    public int Floors { get; }
    public int Columns { get; }
    public float FloorHeight { get; }

    /// <summary>Eine Halle hat keine Wohnungen und keinen Flur.</summary>
    public bool IsHall => Floors == 1;

    /// <summary>Hier beginnt die Treppe nach oben, zugleich endet sie eine Etage höher daneben.</summary>
    public float StairStart => CorridorHalf + 0.4f;

    public float HalfLanding => Depth / 2 - 1.0f;

    public float HeightOf(int floor) => floor * FloorHeight;

    public int FloorAt(float height) => Mathf.Clamp(Mathf.RoundToInt(height / FloorHeight - 0.01f), 0, Floors - 1);

    /// <summary>Westliche und östliche Grenze der Räume einer Einheit auf einer Seite des Flurs.</summary>
    public (float West, float East) RoomOf(int column, bool south)
    {
        float unit = Width / Columns;
        float west = -Width / 2 + column * unit;
        float east = west + unit;
        if (south && !IsHall && west < StairHalf && east > -StairHalf)
            (west, east) = west + east < 0 ? (west, -StairHalf) : (StairHalf, east);
        return (west, east);
    }

    /// <summary>Türen liegen auf der Seite zum Treppenhaus.</summary>
    public float DoorOf(int column, bool south)
    {
        (float west, float east) = RoomOf(column, south);
        return west + east < 0 ? east - 1.1f : west + 1.1f;
    }

    /// <summary>Brandherd einer Einheit am Boden.</summary>
    public Vector3 SeatOf(FireCell cell)
    {
        (float west, float east) = RoomOf(cell.Column, south: true);
        float middle = (west + east) / 2;
        float away = west + east < 0 ? -1 : 1;
        return IsHall
            ? new Vector3(middle, 0, -Depth * 0.12f)
            : new Vector3(middle + away * (east - west) * 0.14f, HeightOf(cell.Floor), Depth / 2 - 1.5f);
    }

    /// <summary>Platz, an dem der vermisste Mensch liegt.</summary>
    public Vector3 CasualtyPlaceOf(FireCell cell)
    {
        (float west, float east) = RoomOf(cell.Column, south: true);
        return IsHall
            ? new Vector3((west + east) / 2 + 1.5f, 0, Depth * 0.12f)
            : new Vector3((west + east) / 2, HeightOf(cell.Floor), Depth * 0.29f);
    }

    /// <summary>Weg zum Arbeitsplatz in einer Einheit.</summary>
    /// <param name="from">Vorherige Einheit, null von draußen.</param>
    /// <param name="to">Ziel, null nach draußen.</param>
    /// <param name="lane">Seitlicher Versatz, damit zwei Trupps nicht ineinander stehen.</param>
    public List<Vector3> Route(FireCell from, FireCell to, float lane)
    {
        List<Vector3> way = from == null ? new List<Vector3> { Outside } : FromStairs(from, lane).AsEnumerable().Reverse().ToList();
        if (!IsHall)
            AddStairs(way, from?.Floor ?? 0, to?.Floor ?? 0, from == null, to == null);
        if (to == null)
            way.Add(Outside);
        else
            way.AddRange(FromStairs(to, lane));
        return way;
    }

    /// <summary>Weg der Schlauchleitung auf dem Geschoss bis zum Strahlrohr.</summary>
    /// <param name="reserve">Wie weit die Schlauchreserve schon ausgelegt ist, 0 bis 1.</param>
    public List<Vector3> HoseWay(int floor, Vector3 to, int column, float reserve)
    {
        if (IsHall)
            return new List<Vector3> { Threshold, to };
        float y = HeightOf(floor);
        var way = new List<Vector3> { Threshold };
        if (floor > 0)
        {
            // Der Schlauch liegt auf den Stufenkanten, der Weg dazwischen.
            var stairs = new List<Vector3>();
            AddStairs(stairs, 0, floor, fromOutside: true, toOutside: false);
            way.AddRange(stairs.Select(point => point + Vector3.Up * StepEdge));
        }
        else
        {
            way.Add(new Vector3(StairLane * 0.6f, 0, HalfLanding - 1));
        }

        int corridor = way.Count;
        way.Add(new Vector3(StairLane * 0.5f, y, 0));
        bool isInRoom = to.Z > CorridorHalf - DoorGap * 1.5f;
        if (isInRoom && Mathf.Abs(to.X) > StairHalf)
        {
            float door = DoorOf(column, south: true);
            AddReserve(way, y, door, reserve);
            way.Add(new Vector3(door, y, 0));
            if (to.Z > CorridorHalf + 0.6f)
                way.Add(new Vector3(door, y, CorridorHalf + 0.5f));
        }
        else if (isInRoom)
        {
            way.RemoveAt(corridor);
        }

        if (to.Z < -CorridorHalf)
        {
            float door = DoorOf(column, south: false);
            way.Add(new Vector3(door, y, 0));
            way.Add(new Vector3(door, y, -CorridorHalf - 0.5f));
        }

        way.Add(to);
        return way;
    }

    /// <summary>Schlauchreserve in Buchten auf dem Flur, damit der Trupp in der Wohnung ungehindert vorgehen kann.</summary>
    private static void AddReserve(List<Vector3> way, float height, float door, float share)
    {
        const float room = 6;
        const float side = 0.62f;
        if (Mathf.Abs(door) < room || share < 0.05f)
            return;

        float away = Mathf.Sign(door);
        float middle = door * 0.55f;
        foreach ((float x, float z) in new[] { (-1.3f, -side), (1.1f, -side), (1.1f, 0f), (-0.9f, 0f), (-0.9f, side), (1.6f, side) })
            way.Add(new Vector3(middle + away * x * share, height, z * share));
    }

    /// <summary>Hier geht die Leitung von draußen in die Leitung im Haus über, knapp hinter der Haustür.</summary>
    public Vector3 Threshold => new(0, StepHeight, Depth / 2 - 0.15f);

    private Vector3 Outside => new(0, 0, Depth / 2 + 0.6f);

    private List<Vector3> FromStairs(FireCell cell, float lane)
    {
        Vector3 seat = SeatOf(cell);
        if (IsHall)
            return new List<Vector3> { new(seat.X * 0.3f, 0, Depth * 0.42f), new(seat.X * 0.6f + lane * 0.8f, 0, Depth * 0.34f) };

        float y = HeightOf(cell.Floor);
        float door = DoorOf(cell.Column, south: true);
        return new List<Vector3> { new(0, y, 0), new(door, y, 0), DoorwayOf(cell, lane) };
    }

    /// <summary>Auf dem Flur in der offenen Zimmertür. Von hier kühlt und löscht ein Trupp, bis er hineinkann.</summary>
    private Vector3 DoorwayOf(FireCell cell, float lane) =>
        new(DoorOf(cell.Column, south: true) - lane * 0.35f, HeightOf(cell.Floor), CorridorHalf - DoorGap);

    /// <summary>Gleich hinter der Zimmertür.</summary>
    private Vector3 BehindDoor(FireCell cell) => new(DoorOf(cell.Column, south: true), HeightOf(cell.Floor), CorridorHalf + WallGap);

    /// <summary>Weg im Raum bis vor eine Brandstelle oder zu einer Person, auch in das Zimmer auf der anderen Seite des Flurs.</summary>
    /// <param name="from">Platz, an dem der Trupp jetzt steht.</param>
    /// <param name="target">Ziel, bezogen auf die Mitte des Gebäudes.</param>
    /// <param name="distance">Abstand, den der Trupp zum Ziel hält.</param>
    public List<Vector3> InRoom(FireCell cell, Vector3 from, Vector3 target, float distance, float lane)
    {
        target.Y = HeightOf(cell.Floor);
        var way = new List<Vector3>();
        if (!IsHall && from.Z < -CorridorHalf != target.Z < -CorridorHalf)
            way.AddRange(AcrossCorridor(cell, from.Z > 0));
        else if (!IsHall && Mathf.Abs(from.Z) < CorridorHalf)
            way.Add(BehindDoor(cell));
        Vector3 last = way.Count > 0 ? way[^1] : from;
        Vector3 rest = target - last;
        if (rest.Length() > distance)
        {
            Vector3 forward = rest.Normalized();
            way.Add(target - forward * distance + forward.Cross(Vector3.Up) * lane * 0.7f);
        }

        return way;
    }

    /// <summary>Weg aus dem Raum zurück an die Tür.</summary>
    public List<Vector3> ToDoor(FireCell cell, Vector3 from, float lane)
    {
        Vector3 door = FromStairs(cell, lane)[^1];
        var way = new List<Vector3>();
        if (!IsHall && from.Z < -CorridorHalf)
            way.AddRange(AcrossCorridor(cell, toNorth: false).SkipLast(1));
        else if (!IsHall && from.Z > CorridorHalf)
            way.Add(BehindDoor(cell));
        way.Add(door);
        return way;
    }

    private IEnumerable<Vector3> AcrossCorridor(FireCell cell, bool toNorth)
    {
        float y = HeightOf(cell.Floor);
        float south = DoorOf(cell.Column, south: true);
        float north = DoorOf(cell.Column, south: false);
        Vector3[] way = { new(south, y, CorridorHalf + WallGap), new(south, y, 0), new(north, y, 0), new(north, y, -CorridorHalf - WallGap) };
        return toNorth ? way : way.Reverse();
    }

    private void AddStairs(List<Vector3> way, int from, int to, bool fromOutside, bool toOutside)
    {
        Vector3 At(float x, float y, float z) => new(x, y, z);
        if (fromOutside)
            way.AddRange(new[] { At(StairLane, 0, HalfLanding), At(StairLane, 0, StairStart) });
        for (int floor = from; floor < to; floor++)
        {
            float half = HeightOf(floor) + FloorHeight / 2;
            way.AddRange(new[] { At(-StairLane, HeightOf(floor), StairStart), At(-StairLane, half, HalfLanding), At(StairLane, half, HalfLanding), At(StairLane, HeightOf(floor + 1), StairStart) });
        }

        for (int floor = from; floor > to; floor--)
        {
            float half = HeightOf(floor) - FloorHeight / 2;
            way.AddRange(new[] { At(StairLane, HeightOf(floor), StairStart), At(StairLane, half, HalfLanding), At(-StairLane, half, HalfLanding), At(-StairLane, HeightOf(floor - 1), StairStart) });
        }

        if (toOutside)
            way.AddRange(new[] { At(StairLane, 0, StairStart), At(StairLane, 0, HalfLanding) });
    }

    /// <summary>Punkt in einer Entfernung vom Anfang eines Wegs.</summary>
    public static Vector3 Along(IReadOnlyList<Vector3> way, float distance)
    {
        for (int i = 1; i < way.Count; i++)
        {
            float part = way[i].DistanceTo(way[i - 1]);
            if (distance <= part && part > 0)
                return way[i - 1].Lerp(way[i], Mathf.Max(0, distance) / part);
            distance -= part;
        }

        return way[^1];
    }

    /// <summary>Anfang eines Wegs bis zu einer Entfernung.</summary>
    public static List<Vector3> Until(IReadOnlyList<Vector3> way, float distance)
    {
        var start = new List<Vector3> { way[0] };
        for (int i = 1; i < way.Count; i++)
        {
            float part = way[i].DistanceTo(way[i - 1]);
            if (distance <= part)
            {
                start.Add(way[i - 1].Lerp(way[i], part > 0 ? Mathf.Max(0, distance) / part : 1));
                break;
            }

            start.Add(way[i]);
            distance -= part;
        }

        return start;
    }

    /// <summary>Entfernung vom Anfang eines Wegs zu seiner Stelle, die einem Punkt am nächsten liegt.</summary>
    public static float NearestOn(IReadOnlyList<Vector3> way, Vector3 point)
    {
        float best = float.MaxValue;
        float place = 0;
        float passed = 0;
        for (int i = 1; i < way.Count; i++)
        {
            Vector3 near = Geometry3D.GetClosestPointToSegment(point, way[i - 1], way[i]);
            if (near.DistanceSquaredTo(point) < best)
            {
                best = near.DistanceSquaredTo(point);
                place = passed + near.DistanceTo(way[i - 1]);
            }

            passed += way[i].DistanceTo(way[i - 1]);
        }

        return place;
    }

    public static float LengthOf(IReadOnlyList<Vector3> way) => way.Zip(way.Skip(1)).Sum(pair => pair.First.DistanceTo(pair.Second));
}
