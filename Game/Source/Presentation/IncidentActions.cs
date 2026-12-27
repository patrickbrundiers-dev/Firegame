using System;
using System.Collections.Generic;
using System.Linq;
using FireCommand.Application;
using FireCommand.Domain.Incidents;

namespace FireCommand.Game.Presentation;

/// <summary>Mögliche Aufträge am Einsatzort für die aktuelle Auswahl. Gilt für Menü und Befehlsleiste.</summary>
public static class IncidentActions
{
    public static IReadOnlyList<(string Text, Action Run)> For(TacticalCommands commands)
    {
        IncidentScenario scenario = commands.Operations.Incident.Scenario;
        if (HasCrew(commands))
        {
            return scenario switch
            {
                { Kind: IncidentKind.TrafficAccident } => new (string, Action)[]
                {
                    ("Lage erkunden", commands.Explore),
                    ("Brandschutz sicherstellen", commands.Secure),
                    ("Person befreien (Rettungsgerät)", commands.FreeTrapped),
                    ("Feuer löschen", commands.AttackOutside)
                },
                { HasInterior: false } => new (string, Action)[]
                {
                    ("Lage erkunden", commands.Explore),
                    ("Feuer löschen", commands.AttackOutside)
                },
                _ => new (string, Action)[]
                {
                    ("Lage erkunden", commands.Explore),
                    ("Person retten (Atemschutz)", commands.RescueInside),
                    ("Innenangriff (Atemschutz)", commands.AttackInside),
                    ("Außenangriff", commands.AttackOutside)
                }
            };
        }

        var actions = new List<(string, Action)> { ("Zum Einsatzort fahren", commands.DriveToIncident) };
        if (scenario.HasInterior && HasLadder(commands))
        {
            actions.Add(("Drehleiter auf- oder abbauen", commands.ToggleLadder));
            actions.Add(("Person über Drehleiter retten", commands.RescueWithLadder));
        }

        return actions;
    }

    public static bool HasCrew(TacticalCommands commands) =>
        commands.Selection.UnitIds.Any(id => commands.Operations.Units.Any(unit => unit.Id == id));

    public static bool HasLadder(TacticalCommands commands) =>
        commands.Traffic.Vehicles.Any(vehicle => vehicle.Type.HasLadder && commands.Selection.Contains(vehicle.Id));
}
