using System;
using System.Collections.Generic;
using System.Linq;
using FireCommand.Application;
using FireCommand.Application.Incidents;
using FireCommand.Application.Vehicles;
using FireCommand.Domain.Incidents;
using FireCommand.Domain.Units;
using FireCommand.Domain.Vehicles;
using FireCommand.Game.Incidents;

namespace FireCommand.Game.Presentation;

/// <summary>Ein Befehl für Leiste und Menü.</summary>
/// <param name="Obstacle">Warum er gerade nicht geht, null wenn er geht. Er bleibt dann sichtbar, aber grau.</param>
public readonly record struct CommandEntry(string Text, Action Run, RefusalReason? Obstacle = null)
{
    public bool IsPossible => Obstacle == null;
}

/// <summary>Mögliche Aufträge am Einsatzort für die aktuelle Auswahl. Gilt für Menü und Befehlsleiste.</summary>
public static class IncidentActions
{
    public static IReadOnlyList<CommandEntry> For(TacticalCommands commands)
    {
        IncidentScenario scenario = commands.Operations.Incident.Scenario;
        if (HasOnly(commands, unit => unit.IsMedical, type => type.IsMedical))
            return ForMedics(commands);
        if (HasOnly(commands, unit => unit.IsPolice, type => type.IsPolice))
            return ForPolice(commands);
        if (HasOnly(commands, unit => unit.IsLeader, type => type.IsCommand))
            return ForLeaders(commands);
        if (HasCrew(commands))
        {
            return scenario switch
            {
                { IsMedical: true } => Array.Empty<CommandEntry>(),
                { IsCasualtyTrapped: true } or { HasFuelLeak: true } => ForAccident(commands),
                { Works.Count: > 0 } when !commands.Operations.Incident.Fire.IsBurning && !commands.Operations.Incident.Fire.HasEmbers => ForWork(commands),
                { HasInterior: false } => ForOpenFire(commands),
                _ => ForBuildingFire(commands)
            };
        }

        var actions = new List<CommandEntry> { new("Zum Einsatzort fahren", commands.DriveToIncident, commands.ObstacleToDrive()) };
        if (scenario.HasInterior && commands.Operations.Incident.Phase == IncidentPhase.Active)
            actions.Add(new("Nah heranfahren", commands.DriveCloser, commands.ObstacleToDrive()));
        if (commands.Operations.Incident.Fire.IsBurning && !scenario.IsCrash)
            actions.Insert(0, new("Löschangriff aufbauen", commands.StartFireAttack, commands.ObstacleTo(SiteCommand.StartFireAttack)));
        if (commands.Operations.Incident.Fire.IsBurning && commands.Traffic.Vehicles.Any(vehicle => vehicle.Type.IsTanker && commands.Selection.Contains(vehicle.Id)))
        {
            actions.Add(new("Wasserwerfer an oder aus", commands.ToggleMonitor, commands.ObstacleToMonitor()));
            actions.Add(new("Wasser im Pendelverkehr holen", commands.FetchWater, commands.ObstacleToFetchWater()));
        }

        if (scenario.HasInterior && HasLadder(commands))
        {
            bool isAttacking = commands.Selection.UnitIds.Any(id => commands.Operations.LadderAttackOf(id) != null);
            actions.Insert(0, new(isAttacking ? "Löschangriff über Drehleiter beenden" : "Löschangriff über Drehleiter", commands.ToggleLadderAttack, commands.ObstacleToLadderAttack()));
            actions.Add(new("Drehleiter auf- oder abbauen", commands.ToggleLadder, commands.ObstacleToLadder()));
            actions.Add(new("Person über Drehleiter retten", commands.RescueWithLadder, commands.ObstacleToLadderRescue()));
        }

        return actions;
    }

    private static CommandEntry Entry(TacticalCommands commands, string text, SiteCommand command, Action run) => new(text, run, commands.ObstacleTo(command));

    private static IReadOnlyList<CommandEntry> ForAccident(TacticalCommands commands)
    {
        Incident incident = commands.Operations.Incident;
        var actions = new List<CommandEntry> { Entry(commands, "Lage erkunden", SiteCommand.Explore, commands.Explore) };
        if (incident.Scenario.HasFuelLeak)
            actions.Add(Entry(commands, "Brandschutz sicherstellen", SiteCommand.Secure, commands.Secure));
        if (incident.Scenario.IsCasualtyTrapped)
        {
            actions.Add(Entry(commands, "Person befreien (Rettungsgerät)", SiteCommand.FreeTrapped, commands.FreeTrapped));
            actions.Add(Entry(commands, "Sofortrettung (Lebensgefahr)", SiteCommand.FreeTrapped, commands.FreeAtOnce));
        }

        if (incident.OpenWork != null)
            actions.Add(Entry(commands, IncidentTexts.OrderOf(incident.OpenWork.Kind), SiteCommand.Work, commands.Work));
        if (incident.Scenario.HasFuelLeak)
            actions.Add(Entry(commands, "Feuer löschen", SiteCommand.AttackOutside, commands.AttackOutside));
        return actions;
    }

    /// <summary>Technische Hilfe: erkunden und dann Schritt für Schritt arbeiten.</summary>
    private static IReadOnlyList<CommandEntry> ForWork(TacticalCommands commands)
    {
        Incident incident = commands.Operations.Incident;
        var actions = new List<CommandEntry> { Entry(commands, "Lage erkunden", SiteCommand.Explore, commands.Explore) };
        if (incident.OpenWork != null)
            actions.Add(Entry(commands, IncidentTexts.OrderOf(incident.OpenWork.Kind), SiteCommand.Work, commands.Work));
        if (incident.Scenario.HasInterior && incident.Fire.MaxSmoke > 0.3)
            actions.Add(Entry(commands, "Lüfter aufstellen", SiteCommand.Ventilate, commands.Ventilate));
        return actions;
    }

    private static IReadOnlyList<CommandEntry> ForOpenFire(TacticalCommands commands)
    {
        var actions = new List<CommandEntry>
        {
            FirstForFire(commands),
            Entry(commands, "Lage erkunden", SiteCommand.Explore, commands.Explore),
            Entry(commands, "Feuer löschen", SiteCommand.AttackOutside, commands.AttackOutside),
            Entry(commands, "Riegelstellung (Nachbarn kühlen)", SiteCommand.Shield, commands.Shield)
        };
        if (commands.Operations.Incident.Scenario.HasGates)
            actions.Add(Entry(commands, "Tor öffnen (Trennschleifer)", SiteCommand.OpenGate, commands.OpenGate));
        return actions;
    }

    /// <summary>Immer dieselben Befehle an derselben Stelle. Was die Lage nicht zulässt, wird grau.</summary>
    private static IReadOnlyList<CommandEntry> ForBuildingFire(TacticalCommands commands)
    {
        var actions = new List<CommandEntry>
        {
            FirstForFire(commands),
            Entry(commands, "Schnellangriff", SiteCommand.QuickAttack, commands.QuickAttack),
            Entry(commands, "Lage erkunden", SiteCommand.Explore, commands.Explore),
            Entry(commands, "Person retten (Atemschutz)", SiteCommand.RescueInside, commands.RescueInside),
            Entry(commands, "Person über Steckleiter retten", SiteCommand.RescueByLadder, commands.RescueByLadder),
            Entry(commands, "Sprungpolster (letztes Mittel)", SiteCommand.RescueByCushion, commands.RescueByCushion),
            Entry(commands, "Innenangriff (Atemschutz)", SiteCommand.AttackInside, commands.AttackInside),
            Entry(commands, "Außenangriff", SiteCommand.AttackOutside, commands.AttackOutside),
            Entry(commands, "Riegelstellung (Nachbarn kühlen)", SiteCommand.Shield, commands.Shield),
            Entry(commands, "Sicherheitstrupp stellen", SiteCommand.StandBy, commands.StandBy),
            Entry(commands, "Lüfter aufstellen", SiteCommand.Ventilate, commands.Ventilate)
        };
        if (commands.Operations.SquadInTrouble != null)
            actions.Insert(0, Entry(commands, "Trupp in Not helfen", SiteCommand.HelpSquad, commands.HelpSquad));
        return actions;
    }

    /// <summary>Nach dem Feuer tritt an die Stelle des Löschangriffs das Ablöschen der Glutnester.</summary>
    private static CommandEntry FirstForFire(TacticalCommands commands) =>
        !commands.Operations.Incident.Fire.IsBurning && commands.Operations.Incident.Fire.HasEmbers
            ? Entry(commands, "Glutnester ablöschen", SiteCommand.MopUp, commands.MopUp)
            : Entry(commands, "Löschangriff aufbauen", SiteCommand.StartFireAttack, commands.StartFireAttack);

    private static IReadOnlyList<CommandEntry> ForMedics(TacticalCommands commands)
    {
        var actions = new List<CommandEntry>();
        IncidentOperations operations = commands.Operations;
        if (operations.IsPatientHere)
        {
            if (operations.NeedsTriage)
                actions.Add(Entry(commands, "Verletzte sichten", SiteCommand.Triage, commands.Triage));
            actions.Add(Entry(commands, "Patient versorgen", SiteCommand.Treat, commands.Treat));
            actions.Add(Entry(commands, "In den Rettungswagen bringen", SiteCommand.LoadPatient, commands.LoadPatient));
        }

        if (!HasCrew(commands))
            actions.Add(new("Zum Einsatzort fahren", commands.DriveToIncident, commands.ObstacleToDrive()));
        return actions;
    }

    private static IReadOnlyList<CommandEntry> ForPolice(TacticalCommands commands)
    {
        var actions = new List<CommandEntry>();
        actions.Add(Entry(commands, "Einsatzstelle absperren", SiteCommand.CordonOff, commands.CordonOff));
        if (!HasCrew(commands))
            actions.Add(new("Zum Einsatzort fahren", commands.DriveToIncident, commands.ObstacleToDrive()));
        return actions;
    }

    private static IReadOnlyList<CommandEntry> ForLeaders(TacticalCommands commands)
    {
        var actions = new List<CommandEntry>();
        if (HasCrew(commands))
            actions.Add(Entry(commands, "Lage erkunden", SiteCommand.Explore, commands.Explore));
        actions.Add(new("Einsatz führen", commands.Lead));
        if (!HasCrew(commands))
            actions.Add(new("Zum Einsatzort fahren", commands.DriveToIncident, commands.ObstacleToDrive()));
        return actions;
    }

    /// <summary>Gehören alle ausgewählten Kräfte und Fahrzeuge zu einem Dienst?</summary>
    private static bool HasOnly(TacticalCommands commands, Func<Firefighter, bool> isUnit, Func<VehicleType, bool> isVehicle) =>
        commands.Selection.UnitIds.Count > 0 && commands.Selection.UnitIds.All(id =>
            commands.Operations.Units.Any(unit => unit.Id == id && isUnit(unit))
            || commands.Traffic.Vehicles.Any(vehicle => vehicle.Id == id && isVehicle(vehicle.Type)));

    public static bool HasCrew(TacticalCommands commands) =>
        commands.Selection.UnitIds.Any(id => commands.Operations.Units.Any(unit => unit.Id == id));

    public static bool HasLadder(TacticalCommands commands) =>
        commands.Traffic.Vehicles.Any(vehicle => vehicle.Type.HasLadder && commands.Selection.Contains(vehicle.Id));
}
