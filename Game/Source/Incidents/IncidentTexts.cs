using System;
using FireCommand.Domain.Fire;
using FireCommand.Domain.Incidents;

namespace FireCommand.Game.Incidents;

/// <summary>Deutsche Bezeichnungen der Einsatzarten für Lagetafel und Meldungen.</summary>
public static class IncidentTexts
{
    public static string NameOf(IncidentKind kind) => kind switch
    {
        IncidentKind.ApartmentFire => "Wohnungsbrand",
        IncidentKind.HouseFire => "Hausbrand",
        IncidentKind.CommercialFire => "Gewerbebrand",
        IncidentKind.VehicleFire => "Fahrzeugbrand",
        IncidentKind.TrafficAccident => "Verkehrsunfall",
        _ => throw new ArgumentOutOfRangeException(nameof(kind))
    };

    public static string AlarmOf(IncidentScenario scenario)
    {
        string danger = scenario switch
        {
            { IsCasualtyTrapped: true } => "eine Person ist eingeklemmt",
            { CasualtyAt: not null } => "eine Person wird vermisst",
            _ => "keine Person gemeldet"
        };
        return $"! ALARM: {NameOf(scenario.Kind)}, {scenario.Place}, {danger}";
    }

    /// <summary>Lage einer Einheit im Gebäude, etwa "2. OG, Westseite".</summary>
    public static string PlaceOf(FireCell cell, Incident incident)
    {
        if (!incident.Scenario.HasInterior)
            return "im Auto";

        string floor = cell.Floor == 0 ? "Erdgeschoss" : $"{cell.Floor}. OG";
        double middle = (incident.Fire.Columns - 1) / 2.0;
        string side = cell.Column < middle ? "Westseite" : cell.Column > middle ? "Ostseite" : "Mitte";
        return $"{floor}, {side}";
    }

    public static string BurningUnits(IncidentKind kind, int count) => kind switch
    {
        IncidentKind.ApartmentFire => count == 1 ? "1 Wohnung brennt" : $"{count} Wohnungen brennen",
        IncidentKind.HouseFire => count == 1 ? "1 Zimmer brennt" : $"{count} Zimmer brennen",
        IncidentKind.CommercialFire => count == 1 ? "1 Abschnitt brennt" : $"{count} Abschnitte brennen",
        _ => count == 1 ? "1 Auto brennt" : $"{count} Autos brennen"
    };
}
