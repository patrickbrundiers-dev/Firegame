using System.Collections.Generic;
using FireCommand.Application.Orders;
using FireCommand.Application.Vehicles;
using FireCommand.Domain.World;
using FireCommand.Game.Presentation;

namespace FireCommand.Game.Units;

/// <summary>Verbindet die Auftrags- und Besatzungslogik mit den Figuren in der Szene.</summary>
public sealed class CrewWorld : IUnitNavigator, ICrewPlacement
{
    private readonly IReadOnlyDictionary<string, FirefighterNode> _units;

    public CrewWorld(IReadOnlyDictionary<string, FirefighterNode> units)
    {
        _units = units;
    }

    public bool TryMove(string unitId, MapPoint target) => _units[unitId].MoveTo(target.ToWorld());

    public MovementState StateOf(string unitId) => _units[unitId].State;

    public void Stop(string unitId) => _units[unitId].Stop();

    public void Hide(string unitId)
    {
        _units[unitId].Stop();
        _units[unitId].Visible = false;
    }

    public void Show(string unitId, MapPoint position)
    {
        _units[unitId].GlobalPosition = position.ToWorld();
        _units[unitId].Visible = true;
    }
}
