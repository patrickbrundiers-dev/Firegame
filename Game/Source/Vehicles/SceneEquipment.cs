using System.Collections.Generic;
using System.Linq;
using FireCommand.Application;
using FireCommand.Application.Dispatch;
using FireCommand.Application.Incidents;
using FireCommand.Domain.Incidents;
using FireCommand.Domain.Vehicles;
using Godot;

namespace FireCommand.Game.Vehicles;

/// <summary>
/// Was Löschfahrzeuge an der Einsatzstelle von selbst einschalten: das Warnlicht am Heck und im Dunkeln je Einsatz einen Lichtmast.
/// </summary>
public sealed class SceneEquipment
{
    /// <summary>Weiter weg würde der Mast nur die Straße beleuchten.</summary>
    private const double MaxDistance = 45;

    private const float UpperPart = 0.8f;
    private const float RearDepth = 0.25f;
    private const float BelowEdge = 0.16f;

    private readonly Dictionary<string, LightMast> _masts = new();
    private readonly Dictionary<string, RearWarning> _warnings = new();
    private readonly Dictionary<IncidentOperations, string> _chosen = new();
    private readonly TacticalCommands _commands;

    public SceneEquipment(TacticalCommands commands, IReadOnlyDictionary<string, VehicleNode> vehicles)
    {
        _commands = commands;
        foreach ((string id, VehicleNode node) in vehicles)
        {
            VehicleType type = node.Vehicle.Type;
            if (!LightMast.Fits(type))
                continue;

            // Das Dach liegt je nach Modell verschieden hoch.
            var body = node.Body.GetNode<MeshInstance3D>("Aufbau");
            Aabb bounds = body.Transform * body.GetAabb();
            var mast = LightMast.Create(new Vector3(0, bounds.End.Y - 0.12f, bounds.Position.Z + bounds.Size.Z * 0.36f));
            node.Body.AddChild(mast);
            _masts.Add(id, mast);
            var warning = RearWarning.Create(RearEdgeOf(body, bounds.End.Y));
            node.Body.AddChild(warning);
            _warnings.Add(id, warning);
        }
    }

    public IReadOnlyDictionary<string, LightMast> Masts => _masts;

    /// <summary>Mast, der einen Einsatzort beleuchtet, null solange keiner steht.</summary>
    public LightMast MastAt(IncidentOperations operations) =>
        _chosen.TryGetValue(operations, out string id) && _masts[id].Light > 0 ? _masts[id] : null;

    public void Show(bool isDark, double seconds, float delta)
    {
        ControlCenter center = _commands.Center;
        foreach (IncidentOperations operations in center.All)
        {
            if (!isDark || operations.Incident.Phase != IncidentPhase.Active)
                _chosen.Remove(operations);
            else if (!_chosen.TryGetValue(operations, out string id) || !Stands(id, operations))
                Choose(operations);
        }

        foreach ((string id, LightMast mast) in _masts)
            mast.Show(_chosen.ContainsValue(id), _commands.Traffic.IsMoving(id), delta);
        foreach ((string id, RearWarning warning) in _warnings)
            warning.Show(center.AssignmentOf(id) is { } operations && Stands(id, operations), seconds);
    }

    /// <summary>Oberkante der Rückwand. Haspeln und Anbauten weiter unten stehen bei manchen Modellen über das Heck hinaus.</summary>
    private static Vector3 RearEdgeOf(MeshInstance3D body, float roof)
    {
        List<Vector3> upper = body.Mesh.GetFaces().Select(point => body.Transform * point).Where(point => point.Y > roof - UpperPart).ToList();
        float rear = upper.Max(point => point.Z);
        float edge = upper.Where(point => point.Z > rear - RearDepth).Max(point => point.Y);
        return new Vector3(0, edge - BelowEdge, rear + 0.03f);
    }

    private void Choose(IncidentOperations operations)
    {
        string nearest = _masts.Keys.Where(id => Stands(id, operations))
            .OrderBy(id => DistanceTo(id, operations)).FirstOrDefault();
        if (nearest == null)
            _chosen.Remove(operations);
        else
            _chosen[operations] = nearest;
    }

    private bool Stands(string id, IncidentOperations operations) =>
        _commands.Center.AssignmentOf(id) == operations && operations.Incident.Phase == IncidentPhase.Active
        && !_commands.Traffic.IsMoving(id) && !_commands.Traffic.IsAtStation(id) && DistanceTo(id, operations) < MaxDistance;

    private double DistanceTo(string id, IncidentOperations operations) =>
        _commands.Traffic.PoseOf(id).Position.DistanceTo(operations.Incident.Entrance);
}
