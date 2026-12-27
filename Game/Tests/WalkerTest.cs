using System;
using System.Linq;
using System.Threading.Tasks;
using FireCommand.Application.Orders;
using FireCommand.Domain.World;
using FireCommand.Game.Navigation;
using FireCommand.Game.Presentation;
using Godot;

namespace FireCommand.Game.Tests;

/// <summary>
/// Integrationstest für Stadt und Personennavigation. Beendet Godot mit Code 0 bei Erfolg, sonst 1.
/// </summary>
public partial class WalkerTest : Node3D
{
    private int _failures;

    public override async void _Ready()
    {
        try
        {
            await Run();
        }
        catch (Exception exception)
        {
            Check(false, exception.ToString());
        }

        GD.Print(_failures == 0 ? "WalkerTest: bestanden" : $"WalkerTest: {_failures} Fehler");
        GetTree().Quit(_failures == 0 ? 0 : 1);
    }

    private async Task Run()
    {
        CityLayout layout = StarterDistrict.Create();
        Node3D city = GreyboxCityBuilder.Build(layout);
        AddChild(city);
        var walkable = new WalkableArea();
        AddChild(walkable);
        walkable.Build(city, layout.Area);
        var walker = new PersonWalker
        {
            Position = layout.Roads.PositionOf(layout.Stations[0].RoadNodeId).ToWorld(),
            MetersPerSecond = 40
        };
        AddChild(walker);
        await walkable.WaitUntilReady();

        Building station = layout.Buildings.Single(b => b.Id == layout.Stations[0].BuildingId);
        Vector3 behindStation = station.Center.ToWorld() + Vector3.Left * ((float)station.Width / 2 + 3);
        Check(walker.MoveTo(behindStation), "Ziel hinter der Wache ist erreichbar");

        bool enteredBuilding = false;
        for (int i = 0; i < 2000 && walker.State == MovementState.Moving; i++)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            Vector3 offset = walker.GlobalPosition - station.Center.ToWorld();
            enteredBuilding |= Math.Abs(offset.X) < station.Width / 2 && Math.Abs(offset.Z) < station.Depth / 2;
        }

        Check(walker.State == MovementState.Arrived, "Figur kommt an");
        Check(walker.GlobalPosition.DistanceTo(behindStation) < 1, "Figur steht am Ziel");
        Check(Math.Abs(walker.GlobalPosition.Y) < 0.15f, "Figur steht auf dem Boden");
        Check(!enteredBuilding, "Figur läuft nicht durch die Wache");

        Vector3 roof = station.Center.ToWorld((float)station.Height);
        Check(!walker.MoveTo(roof) && walker.State == MovementState.Blocked, "Dach wird als unerreichbar gemeldet");
        Check(!walker.MoveTo(new Vector3(1000, 0, 0)), "Ziel außerhalb der Karte wird als unerreichbar gemeldet");
    }

    private void Check(bool condition, string description)
    {
        GD.Print($"{(condition ? "ok    " : "FEHLER")} {description}");
        if (!condition)
            _failures++;
    }
}
