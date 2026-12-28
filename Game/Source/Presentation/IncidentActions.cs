using System;
using System.Collections.Generic;
using System.Linq;
using FireCommand.Application;
using FireCommand.Application.Incidents;
using FireCommand.Domain.Incidents;
using FireCommand.Domain.Units;
using FireCommand.Domain.Vehicles;
using FireCommand.Game.Incidents;

namespace FireCommand.Game.Presentation;

/// <summary>Mögliche Aufträge am Einsatzort für die aktuelle Auswahl. Gilt für Menü und Befehlsleiste.</summary>
public static class IncidentActions
{
    public static IReadOnlyList<(string Text, Action Run)> For(TacticalCommands commands)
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
                { IsMedical: true } => Array.Empty<(string, Action)>(),
                { IsCasualtyTrapped: true } or { HasFuelLeak: true } => ForAccident(commands),
                { Works.Count: > 0 } when !commands.Operations.Incident.Fire.IsBurning && !commands.Operations.Incident.Fire.HasEmbers => ForWork(commands),
                { HasInterior: false } => ForOpenFire(commands),
                _ when commands.Operations.SquadInTrouble != null => ForBuildingFire(commands).Prepend(("Trupp in Not helfen", commands.HelpSquad)).ToList(),
                _ when !commands.Operations.Incident.Fire.IsBurning && commands.Operations.Incident.Fire.HasEmbers => new (string, Action)[]
                {
                    ("Glutnester ablöschen", commands.MopUp),
                    ("Lüfter aufstellen", commands.Ventilate),
                    ("Lage erkunden", commands.Explore),
                    ("Person retten (Atemschutz)", commands.RescueInside)
                },
                _ => ForBuildingFire(commands)
            };
        }

        var actions = new List<(string, Action)> { ("Zum Einsatzort fahren", commands.DriveToIncident) };
        if (scenario.HasInterior && commands.Operations.Incident.Phase == IncidentPhase.Active)
            actions.Add(("Nah heranfahren", commands.DriveCloser));
        if (commands.Operations.Incident.Fire.IsBurning && !scenario.IsCrash && commands.Operations.CanReachFire)
            actions.Insert(0, ("Löschangriff aufbauen", commands.StartFireAttack));
        if (commands.Operations.Incident.Fire.IsBurning && commands.Traffic.Vehicles.Any(vehicle => vehicle.Type.IsTanker && commands.Selection.Contains(vehicle.Id)))
        {
            actions.Add(("Wasserwerfer an oder aus", commands.ToggleMonitor));
            actions.Add(("Wasser im Pendelverkehr holen", commands.FetchWater));
        }

        if (scenario.HasInterior && HasLadder(commands))
        {
            bool isAttacking = commands.Selection.UnitIds.Any(id => commands.Operations.LadderAttackOf(id) != null);
            if (isAttacking || (commands.Operations.Incident.Phase == IncidentPhase.Active && commands.Operations.Incident.Fire.IsBurning))
                actions.Insert(0, (isAttacking ? "Löschangriff über Drehleiter beenden" : "Löschangriff über Drehleiter", commands.ToggleLadderAttack));
            actions.Add(("Drehleiter auf- oder abbauen", commands.ToggleLadder));
            actions.Add(("Person über Drehleiter retten", commands.RescueWithLadder));
        }

        return actions;
    }

    private static IReadOnlyList<(string Text, Action Run)> ForAccident(TacticalCommands commands)
    {
        Incident incident = commands.Operations.Incident;
        var actions = new List<(string, Action)> { ("Lage erkunden", commands.Explore) };
        if (incident.Scenario.HasFuelLeak)
            actions.Add(("Brandschutz sicherstellen", commands.Secure));
        if (incident.Scenario.IsCasualtyTrapped)
        {
            actions.Add(("Person befreien (Rettungsgerät)", commands.FreeTrapped));
            actions.Add(("Sofortrettung (Lebensgefahr)", commands.FreeAtOnce));
        }


        if (incident.OpenWork != null)
            actions.Add((IncidentTexts.OrderOf(incident.OpenWork.Kind), commands.Work));
        if (incident.Scenario.HasFuelLeak)
            actions.Add(("Feuer löschen", commands.AttackOutside));
        return actions;
    }

    /// <summary>Technische Hilfe: erkunden und dann Schritt für Schritt arbeiten.</summary>
    private static IReadOnlyList<(string Text, Action Run)> ForWork(TacticalCommands commands)
    {
        Incident incident = commands.Operations.Incident;
        var actions = new List<(string, Action)>();
        if (!incident.IsExplored)
            actions.Add(("Lage erkunden", commands.Explore));
        if (incident.OpenWork != null)
            actions.Add((IncidentTexts.OrderOf(incident.OpenWork.Kind), commands.Work));
        if (incident.Scenario.HasInterior && incident.Fire.MaxSmoke > 0.3)
            actions.Add(("Lüfter aufstellen", commands.Ventilate));
        return actions;
    }

    private static IReadOnlyList<(string Text, Action Run)> ForOpenFire(TacticalCommands commands)
    {
        var actions = new List<(string, Action)>
        {
            ("Löschangriff aufbauen", commands.StartFireAttack),
            ("Lage erkunden", commands.Explore),
            ("Feuer löschen", commands.AttackOutside)
        };
        if (commands.Operations.GateToOpen != null)
            actions.Add(("Tor öffnen (Trennschleifer)", commands.OpenGate));
        else if (!commands.Operations.Incident.Fire.IsBurning && commands.Operations.Incident.Fire.HasEmbers)
            actions.Add(("Glutnester ablöschen", commands.MopUp));
        if (commands.Operations.CanShield)
            actions.Add(("Riegelstellung (Nachbarn kühlen)", commands.Shield));
        return actions;
    }

    /// <summary>Nur was in dieser Lage möglich ist, damit die Leiste trotz vieler Taktiken übersichtlich bleibt.</summary>
    private static IReadOnlyList<(string Text, Action Run)> ForBuildingFire(TacticalCommands commands)
    {
        IncidentOperations operations = commands.Operations;
        bool mayEnter = !operations.IsDefensive;
        var actions = new List<(string, Action)> { ("Löschangriff aufbauen", commands.StartFireAttack) };
        if (mayEnter)
            actions.Add(("Schnellangriff", commands.QuickAttack));
        if (!operations.Incident.IsExplored)
            actions.Add(("Lage erkunden", commands.Explore));
        if (mayEnter)
            actions.Add(("Person retten (Atemschutz)", commands.RescueInside));
        if (operations.CanRescueByWindow)
        {
            if (operations.Incident.Casualty.Cell.Floor <= IncidentOperations.HighestFloorForLadder)
                actions.Add(("Person über Steckleiter retten", commands.RescueByLadder));
            actions.Add(("Sprungpolster (letztes Mittel)", commands.RescueByCushion));
        }

        if (mayEnter)
            actions.Add(("Innenangriff (Atemschutz)", commands.AttackInside));
        actions.Add(("Außenangriff", commands.AttackOutside));
        if (operations.CanShield)
            actions.Add(("Riegelstellung (Nachbarn kühlen)", commands.Shield));
        if (mayEnter)
            actions.Add(("Sicherheitstrupp stellen", commands.StandBy));
        actions.Add(("Lüfter aufstellen", commands.Ventilate));
        return actions;
    }

    private static IReadOnlyList<(string Text, Action Run)> ForMedics(TacticalCommands commands)
    {
        var actions = new List<(string, Action)>();
        IncidentOperations operations = commands.Operations;
        if (operations.IsPatientHere)
        {
            if (operations.NeedsTriage)
                actions.Add(("Verletzte sichten", commands.Triage));
            actions.Add(("Patient versorgen", commands.Treat));
            actions.Add(("In den Rettungswagen bringen", commands.LoadPatient));
        }

        if (!HasCrew(commands))
            actions.Add(("Zum Einsatzort fahren", commands.DriveToIncident));
        return actions;
    }

    private static IReadOnlyList<(string Text, Action Run)> ForPolice(TacticalCommands commands)
    {
        var actions = new List<(string, Action)>();
        if (!commands.Operations.Incident.IsCordoned)
            actions.Add(("Einsatzstelle absperren", commands.CordonOff));
        if (!HasCrew(commands))
            actions.Add(("Zum Einsatzort fahren", commands.DriveToIncident));
        return actions;
    }

    private static IReadOnlyList<(string Text, Action Run)> ForLeaders(TacticalCommands commands)
    {
        var actions = new List<(string, Action)>();
        if (HasCrew(commands) && !commands.Operations.Incident.IsExplored)
            actions.Add(("Lage erkunden", commands.Explore));
        actions.Add(("Einsatz führen", commands.Lead));
        if (!HasCrew(commands))
            actions.Add(("Zum Einsatzort fahren", commands.DriveToIncident));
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
