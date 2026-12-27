using System;
using FireCommand.Application.Incidents;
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
        IncidentKind.MedicalEmergency => "Medizinischer Notfall",
        _ => throw new ArgumentOutOfRangeException(nameof(kind))
    };

    public static string AlarmOf(IncidentScenario scenario)
    {
        string danger = scenario switch
        {
            { IsMedical: true } => scenario.Complaint,
            { IsCasualtyTrapped: true } => "eine Person ist eingeklemmt",
            { CasualtyAt: not null } => "eine Person wird vermisst",
            _ => "keine Person gemeldet"
        };
        return $"! ALARM: {NameOf(scenario.Kind)}, {scenario.Place}, {danger}";
    }

    /// <summary>Was der Anrufer der Leitstelle sagt.</summary>
    public static string CallOf(IncidentScenario scenario)
    {
        string person = scenario.CasualtyAt != null ? " Da ist noch jemand drin!" : " Es sind wohl alle draußen.";
        return scenario.Kind switch
        {
            IncidentKind.ApartmentFire => "„Bei uns im Haus brennt eine Wohnung! Aus dem Fenster kommt dichter Rauch." + person + "“",
            IncidentKind.HouseFire => "„Hier brennt ein Einfamilienhaus, man sieht schon Flammen." + person + "“",
            IncidentKind.CommercialFire => "„Aus der Halle kommt schwarzer Qualm, drinnen brennt es." + person + "“",
            IncidentKind.VehicleFire => "„Auf dem Parkplatz brennt ein Auto, die Wagen daneben werden schon heiß.“",
            IncidentKind.TrafficAccident => "„Zwei Autos sind zusammengestoßen, eine Person ist eingeklemmt! Es riecht nach Benzin.“",
            _ => $"„Bitte schnell einen Rettungswagen! {scenario.Complaint}.“"
        };
    }

    /// <summary>Hinweis für neue Spieler mit der nötigen Bedienung.</summary>
    public static string HintFor(GuideStep step, IncidentScenario scenario) => step switch
    {
        GuideStep.None => string.Empty,
        GuideStep.WaitForAlarm => "Warte auf den Alarm. Du kannst die Trupps schon einsteigen lassen.",
        GuideStep.AnswerCall => "Es klingelt in der Leitstelle. Nimm den Notruf oben in der Mitte an.",
        GuideStep.DispatchVehicles => "Oben sind passende Fahrzeuge vorgeschlagen. Mit „Alarmieren“ rücken sie aus.",
        GuideStep.DispatchAmbulance => "Eine Person ist verletzt. Alarmiere über „Kräfte nachalarmieren“ einen Rettungswagen.",
        GuideStep.LoadPatient => "Der Patient ist versorgt. Rettungswagen auswählen und „In den Rettungswagen bringen“ wählen.",
        GuideStep.BoardCrew => "Trupps auswählen und mit Rechtsklick auf ein Löschfahrzeug einsteigen lassen.",
        GuideStep.DriveToIncident => "Fahrzeug auswählen und unten „Zum Einsatzort fahren“ wählen. Auf der Karte pulsiert der Ort orange.",
        GuideStep.WaitForArrival => "Die Fahrzeuge sind unterwegs.",
        GuideStep.LeaveVehicle => "Löschfahrzeug auswählen und die Besatzung mit V absitzen lassen.",
        GuideStep.Explore => "Einen Trupp auswählen und unten „Lage erkunden“ wählen.",
        GuideStep.SecureFuel => "Kraftstoff läuft aus. Einen Trupp den Brandschutz sicherstellen lassen.",
        GuideStep.FreeTrapped => "Einen Trupp aus zwei Kräften die Person befreien lassen.",
        GuideStep.RescuePerson => "Einen Trupp mit Atemschutz die Person retten lassen, oder die Drehleiter dafür nehmen.",
        GuideStep.ConnectHydrant => "Das Wasser im Tank geht zur Neige. Einen Trupp mit Rechtsklick auf einen Hydranten schicken.",
        GuideStep.StartFireAttack => "Fahrzeuge am Einsatzort auswählen und unten „Löschangriff aufbauen“ wählen. Die Trupps sitzen ab und erledigen den Rest. Schneller am Feuer ist ein einzelner Trupp mit „Schnellangriff“.",
        GuideStep.ExtinguishFire => scenario.HasInterior
            ? "Einen Trupp löschen lassen. Er setzt bei Bedarf selbst den Verteiler. Der Innenangriff wirkt stärker, braucht aber Atemschutz."
            : "Einen Trupp das Feuer löschen lassen.",
        GuideStep.ReinforceAttack => "Das Feuer breitet sich aus. Setze einen weiteren Trupp zum Löschen ein.",
        GuideStep.Ventilate => "Das Feuer ist aus, der Rauch steht noch im Haus. Einen Trupp den Lüfter aufstellen lassen.",
        GuideStep.MopUp => "Glutnester können wieder aufflammen. Einen Trupp „Glutnester ablöschen“ lassen.",
        GuideStep.WaitForCrews when scenario.IsMedical => "Der Rettungsdienst versorgt den Patienten. Danach entscheidest du über den Transport.",
        GuideStep.WaitForCrews => "Die Trupps arbeiten. Behalte Feuer und Atemluft im Blick.",
        _ => throw new ArgumentOutOfRangeException(nameof(step))
    };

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
