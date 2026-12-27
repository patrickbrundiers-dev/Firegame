using System.Collections.Generic;
using FireCommand.Application.Orders;
using FireCommand.Domain.World;
using FireCommand.Game.Presentation;

namespace FireCommand.Game.Units;

/// <summary>Verbindet die Auftragslogik mit den Figuren in der Szene.</summary>
public sealed class UnitNavigator : IUnitNavigator
{
    private readonly IReadOnlyDictionary<string, FirefighterNode> _units;

    public UnitNavigator(IReadOnlyDictionary<string, FirefighterNode> units)
    {
        _units = units;
    }

    public bool TryMove(string unitId, MapPoint target) => _units[unitId].MoveTo(target.ToWorld());

    public MovementState StateOf(string unitId) => _units[unitId].State;

    public void Stop(string unitId) => _units[unitId].Stop();
}
