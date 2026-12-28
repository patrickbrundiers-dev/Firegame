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
        Node3D city = CityBuilder.Build(layout);
        AddChild(city);
        Building station = layout.Buildings.Single(b => b.Id == layout.Stations[0].BuildingId);
        Vector3 behindStation = station.Center.ToWorld() + Vector3.Left * ((float)station.Width / 2 + 3);
        Vector3 shelter = behindStation + new Vector3(-6, 0, 16);
        var roofed = new StaticBody3D { Position = shelter };
        roofed.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(5, 1.8f, 4) }, Position = Vector3.Up * 0.9f });
        city.AddChild(roofed);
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

        await PeoplePassEachOther(behindStation);

        var beside = new PersonWalker { Position = shelter, MetersPerSecond = 40 };
        AddChild(beside);
        Check(beside.MoveTo(behindStation), "Wer an einem Wartehaus aussteigt, findet vom Boden aus weiter");

        Vector3 roof = station.Center.ToWorld((float)station.Height);
        Check(!walker.MoveTo(roof) && walker.State == MovementState.Blocked, "Dach wird als unerreichbar gemeldet");
        Check(!walker.MoveTo(new Vector3(1000, 0, 0)), "Ziel außerhalb der Karte wird als unerreichbar gemeldet");
    }

    /// <summary>Zwei gehen aufeinander zu, eine dritte Person steht dazwischen im Weg.</summary>
    private async Task PeoplePassEachOther(Vector3 place)
    {
        Vector3 west = place + Vector3.Left * 3;
        Vector3 south = west + Vector3.Back * 10;
        PersonWalker[] people = new[] { west, south, (west + south) / 2 }.Select(start => new PersonWalker { Position = start, MetersPerSecond = 3 }).ToArray();
        foreach (PersonWalker person in people)
            AddChild(person);
        Check(people[0].MoveTo(south) & people[1].MoveTo(west), "Beide finden einen Weg");
        float nearest = float.MaxValue;
        for (int i = 0; i < 2000 && people.Any(person => person.State == MovementState.Moving); i++)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            nearest = Math.Min(nearest, Math.Min(people[0].GlobalPosition.DistanceTo(people[1].GlobalPosition),
                Math.Min(people[0].GlobalPosition.DistanceTo(people[2].GlobalPosition), people[1].GlobalPosition.DistanceTo(people[2].GlobalPosition))));
        }

        Check(nearest > 0.45f, $"Entgegenkommende und Stehende werden umgangen, Abstand {nearest:0.00} m");
        Check(people[0].GlobalPosition.DistanceTo(south) < 0.1f && people[1].GlobalPosition.DistanceTo(west) < 0.1f, "Beide kommen trotzdem genau an");
        foreach (PersonWalker person in people)
            person.QueueFree();
    }

    private void Check(bool condition, string description)
    {
        GD.Print($"{(condition ? "ok    " : "FEHLER")} {description}");
        if (!condition)
            _failures++;
    }
}
