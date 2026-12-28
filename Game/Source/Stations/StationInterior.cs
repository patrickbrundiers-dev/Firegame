using System.Linq;
using FireCommand.Application.CameraControl;
using FireCommand.Domain.World;
using FireCommand.Game.City;
using FireCommand.Game.Navigation;
using FireCommand.Game.Presentation;
using Godot;

namespace FireCommand.Game.Stations;

/// <summary>Öffnet eine Wache im Schnitt, sobald die Kamera nah genug darüber steht.</summary>
public partial class StationInterior : Node3D
{
    private const double OpenDistance = 62;
    private const double CloseDistance = 68;
    private const double PrepareDistance = 95;
    private const double Border = 9;

    private MapArea _around;
    private Building _building;
    private Node3D _shell;
    private StationGates _gates;
    private Node3D _cut;
    private Node3D _rooms;

    public string BuildingId => _building.Id;

    public bool IsOpen { get; private set; }

    public static StationInterior Create(Building building, Node3D city, StationGates gates)
    {
        return new StationInterior
        {
            Name = "Innenleben",
            Position = building.Center.ToWorld(),
            _building = building,
            _around = new MapArea(building.Center, building.Width + 2 * Border, building.Depth + 2 * Border),
            _shell = city.GetNode<Node3D>($"{building.Id.Replace('.', '_')}/Huelle"),
            _gates = gates
        };
    }

    /// <param name="isEnabled">Einstellung des Spielers.</param>
    public void Follow(StrategyCamera camera, bool isEnabled)
    {
        bool isNear = isEnabled && IsAround(camera.Focus);
        if (isNear && camera.Distance < PrepareDistance)
            Prepare();
        bool open = isNear && _cut != null && camera.Distance < (IsOpen ? CloseDistance : OpenDistance);
        if (open == IsOpen)
            return;

        IsOpen = open;
        _shell.Visible = !open;
        _cut.Visible = open;
        _rooms.Visible = open;
        if (_gates != null)
            _gates.IsCut = open;
    }

    private bool IsAround(MapPoint point) =>
        point.X > _around.West && point.X < _around.East && point.Z > _around.South && point.Z < _around.North;

    /// <summary>Baut in jedem Bild höchstens einen Teil, damit beim Heranfahren nichts stockt.</summary>
    private void Prepare()
    {
        if (_rooms == null)
        {
            _rooms = StationRooms.Build(_building);
            _rooms.Visible = false;
            AddChild(_rooms);
        }
        else if (_cut == null)
        {
            // Bewegliche Teile und Spinde schneidet niemand durch.
            Node3D[] whole = _shell.GetChildren().OfType<Node3D>().Where(part => part.Name == BuildingBuilder.LockerNode || part.Name == BuildingBuilder.DoorNode).ToArray();
            foreach (Node3D part in whole)
                part.Visible = false;
            _cut = ShellCut.Below(_shell, StationRooms.CutHeight);
            foreach (Node3D part in whole)
            {
                part.Visible = true;
                if (part.Name != BuildingBuilder.LockerNode)
                    continue;
                var lockers = (Node3D)part.Duplicate();
                _cut.AddChild(lockers);
                lockers.Position = part.GlobalPosition;
            }

            _cut.Visible = false;
            AddChild(_cut);
        }
    }
}
