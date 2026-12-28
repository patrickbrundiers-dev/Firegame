using System.Collections.Generic;
using System.Linq;
using Godot;

namespace FireCommand.Game.Incidents;

/// <summary>Formt aus einem Weg den Verlauf eines Schlauchs: runde Ecken, leichte Schlangenlinien, sanfte Bögen an den Anschlüssen.</summary>
public static class HosePath
{
    private const float Step = 0.25f;
    private const float Bow = 1.6f;
    private const float Sway = 0.34f;

    /// <param name="start">Hier ist der Schlauch angekuppelt, die Schlangenlinien bleiben von dort aus gesehen liegen.</param>
    /// <param name="way">Weg am Boden vom Anfang zum Ende.</param>
    /// <param name="end">Anschluss am Ende. Ohne ihn läuft der Schlauch am Boden aus.</param>
    /// <param name="ground">Höhe der Schlauchmitte über dem Boden.</param>
    /// <param name="climbs">Der Weg führt über Treppen. Seine Höhen gelten dann, sonst liegt alles auf einer Ebene.</param>
    public static List<Vector3> Create(HosePort start, IReadOnlyList<Vector3> way, HosePort? end, float ground, float phase, bool climbs = false)
    {
        List<Vector3> flat = Resample(Rounded(way.Select(point => point with { Y = climbs ? point.Y + ground : ground }).ToList()));
        float length = (flat.Count - 1) * Step;
        float bow = Mathf.Min(Bow, length * 0.45f);
        int first = Mathf.RoundToInt(bow / Step);
        int last = end == null ? flat.Count - 1 : flat.Count - 1 - first;
        if (last - first < 2)
            return Curve(start.Position, start.Direction, end?.Position ?? flat[^1], -(end?.Direction ?? start.Position - flat[^1]));

        var lying = new List<Vector3>();
        for (int i = first; i <= last; i++)
        {
            Vector3 along = (flat[Mathf.Min(i + 1, flat.Count - 1)] - flat[Mathf.Max(i - 1, 0)]).Normalized();
            float s = i * Step;
            float calm = Mathf.Min(1, Mathf.Min(s, length - s) / 5);
            float sway = (Mathf.Sin(s * 0.62f + phase) + 0.45f * Mathf.Sin(s * 1.37f + phase * 2.3f)) * Sway * calm;
            lying.Add(flat[i] + along.Cross(Vector3.Up) * sway);
        }

        List<Vector3> hose = Curve(start.Position, start.Direction, lying[0], lying[1] - lying[0]);
        hose.AddRange(lying.Skip(1));
        if (end is { } port)
            hose.AddRange(Curve(lying[^1], lying[^1] - lying[^2], port.Position, -port.Direction).Skip(1)
                .Select(point => point with { Y = Mathf.Max(point.Y, lying[^1].Y) }));
        for (int i = 0; !climbs && i < hose.Count; i++)
            hose[i] = hose[i] with { Y = Mathf.Max(hose[i].Y, ground) };
        return hose;
    }

    /// <summary>Führt einen Schlauch, der in einer Hand endet, weiter bis zum nächsten Anschluss.</summary>
    public static void Extend(List<Vector3> hose, HosePort grip, HosePort end) =>
        hose.AddRange(Curve(grip.Position, end.Position - grip.Position, end.Position, -end.Direction).Skip(1));

    /// <summary>Führt einen Schlauch gerade weiter, zum Beispiel über eine Stufe durch die Haustür.</summary>
    public static void Extend(List<Vector3> hose, params Vector3[] way) => hose.AddRange(Resample(way.Prepend(hose[^1]).ToList()).Skip(1).Append(way[^1]));

    private static List<Vector3> Curve(Vector3 from, Vector3 fromDirection, Vector3 to, Vector3 toDirection)
    {
        float reach = Mathf.Max(0.12f, from.DistanceTo(to) * 0.42f);
        Vector3 a = from + fromDirection.Normalized() * reach;
        Vector3 b = to - toDirection.Normalized() * reach;
        const int parts = 14;
        return Enumerable.Range(0, parts + 1).Select(i => from.BezierInterpolate(a, b, to, (float)i / parts)).ToList();
    }

    private static List<Vector3> Rounded(List<Vector3> points)
    {
        for (int pass = 0; pass < 3 && points.Count > 2; pass++)
        {
            var result = new List<Vector3> { points[0] };
            for (int i = 1; i + 1 < points.Count; i++)
            {
                // Nur die Ecken werden rund, lange gerade Stücke bleiben liegen.
                foreach (Vector3 neighbour in new[] { points[i - 1], points[i + 1] })
                {
                    float cut = Mathf.Min(0.25f, 1.2f / Mathf.Max(0.01f, points[i].DistanceTo(neighbour)));
                    result.Add(points[i].Lerp(neighbour, cut));
                }
            }

            result.Add(points[^1]);
            points = result;
        }

        return points;
    }

    private static List<Vector3> Resample(List<Vector3> points)
    {
        var result = new List<Vector3> { points[0] };
        float rest = Step;
        for (int i = 1; i < points.Count; i++)
        {
            float length = points[i].DistanceTo(points[i - 1]);
            for (; rest <= length; rest += Step)
                result.Add(points[i - 1].Lerp(points[i], rest / length));
            rest -= length;
        }

        return result;
    }
}
