using System;
using FireCommand.Application.Incidents;
using FireCommand.Domain.Fire;
using FireCommand.Domain.Incidents;
using FireCommand.Domain.Vehicles;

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

    public static string NameOf(ExposureKind kind) => kind switch
    {
        ExposureKind.House => "Nachbarhaus",
        ExposureKind.Tree => "Baum",
        _ => "geparktes Auto"
    };

    public static string NameOf(TriageCategory? category) => category switch
    {
        TriageCategory.Immediate => "Rot",
        TriageCategory.Delayed => "Gelb",
        TriageCategory.Minor => "Grün",
        _ => "Verletzte Person"
    };

    public static string NameOf(Tool tool) => tool switch
    {
        Tool.EntryTools => "Axt und Brechwerkzeug",
        Tool.RescueTools => "Spreizer und Schere",
        Tool.Hoses => "Schläuche",
        Tool.Fan => "Lüfter",
        Tool.Extinguisher => "Feuerlöscher",
        Tool.SafetyBag => "Rettungstasche",
        Tool.PortableLadder => "Steckleiter",
        Tool.JumpCushion => "Sprungpolster",
        Tool.Cones => "Leitkegel",
        Tool.Chainsaw => "Kettensäge",
        Tool.Absorbent => "Bindemittel",
        Tool.LockKit => "Türöffnungssatz",
        Tool.EmergencyBag => "Notfallrucksack und EKG",
        Tool.DoctorCase => "Notarztkoffer",
        Tool.Stretcher => "Trage",
        _ => throw new ArgumentOutOfRangeException(nameof(tool))
    };

    /// <summary>Stichwort nach dem, was die Leitstelle gerade weiß.</summary>
    public static string NameOf(Incident incident) => incident.IsKindKnown ? NameOf(incident.Scenario.Kind)
        : incident.Scenario.IsCasualtyTrapped ? "Unklarer Unfall" : "Unklare Rauchentwicklung";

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

    /// <summary>Was der Anrufer der Leitstelle sagt. Er kann sich irren.</summary>
    public static string CallOf(Incident incident)
    {
        IncidentScenario scenario = incident.Scenario;
        EmergencyCall call = incident.Call;
        string person = call.ReportsPerson ? " Da ist noch jemand drin!" : " Es sind wohl alle draußen.";
        if (!call.IsKeywordClear)
        {
            return scenario.IsCasualtyTrapped
                ? "„Hier hat es gerade furchtbar gekracht. " + (call.ReportsPerson ? "Ich höre jemanden rufen!“" : "Mehr kann ich von hier nicht sehen.“")
                : "„Hier zieht Rauch durch die Straße, woher er kommt, sehe ich nicht." + (call.ReportsPerson ? " Da ruft jemand um Hilfe!“" : "“");
        }

        return scenario.Kind switch
        {
            IncidentKind.ApartmentFire => "„Bei uns im Haus brennt eine Wohnung! Aus dem Fenster kommt dichter Rauch." + person + "“",
            IncidentKind.HouseFire => "„Hier brennt ein Einfamilienhaus, man sieht schon Flammen." + person + "“",
            IncidentKind.CommercialFire => "„Aus der Halle kommt schwarzer Qualm, drinnen brennt es." + person + "“",
            IncidentKind.VehicleFire => "„Auf dem Parkplatz brennt ein Auto, die Wagen daneben werden schon heiß.“",
            IncidentKind.TrafficAccident when !call.ReportsPerson => "„Zwei Autos sind zusammengestoßen. Ich glaube, es ist nur Blechschaden.“",
            IncidentKind.TrafficAccident => "„Zwei Autos sind zusammengestoßen, eine Person ist eingeklemmt! Es riecht nach Benzin.“",
            _ when call.ReportsSevere == scenario.IsSevere => $"„Bitte schnell einen Rettungswagen! {scenario.Complaint}.“",
            _ when call.ReportsSevere => $"„Kommen Sie sofort, ich glaube, hier stirbt jemand! {scenario.Complaint}.“",
            _ => "„Hier geht es jemandem nicht gut. So schlimm sieht es aber nicht aus.“"
        };
    }

    /// <summary>Rückmeldung der ersten Kräfte, wenn der Anrufer sich geirrt hat.</summary>
    public static string CorrectionOf(Incident incident)
    {
        if (!incident.IsExplored)
            return $"! Rückmeldung: {NameOf(incident.Scenario.Kind)}";
        if (incident.Scenario.IsMedical)
            return incident.Scenario.IsSevere ? "! Rückmeldung: Lebensgefahr, Notarzt nötig" : "Rückmeldung: keine Lebensgefahr";
        return incident.Known.ReportsPerson ? "! Rückmeldung: Es ist doch jemand in Gefahr" : "Rückmeldung: Niemand in Gefahr";
    }

    /// <summary>Hinweis für neue Spieler mit der nötigen Bedienung.</summary>
    public static string HintFor(GuideStep step, IncidentScenario scenario) => step switch
    {
        GuideStep.None => string.Empty,
        GuideStep.WaitForAlarm => "Warte auf den Alarm. Du kannst die Trupps schon einsteigen lassen.",
        GuideStep.AnswerCall => "Es klingelt in der Leitstelle. Nimm den Notruf oben in der Mitte an.",
        GuideStep.DispatchVehicles => "Oben sind passende Fahrzeuge vorgeschlagen. Mit „Alarmieren“ rücken sie aus.",
        GuideStep.DispatchAmbulance => "Eine Person ist verletzt. Alarmiere über „Kräfte nachalarmieren“ einen Rettungswagen.",
        GuideStep.CallBackup => "Für die Rettung fehlt ein Trupp mit Atemschutz. Alarmiere über „Kräfte nachalarmieren“ ein Löschfahrzeug.",
        GuideStep.LoadPatient => "Der Patient ist versorgt. Rettungswagen auswählen und „In den Rettungswagen bringen“ wählen.",
        GuideStep.BoardCrew => "Trupps auswählen und mit Rechtsklick auf ein Löschfahrzeug einsteigen lassen.",
        GuideStep.DriveToIncident => "Fahrzeug auswählen und unten „Zum Einsatzort fahren“ wählen. Auf der Karte pulsiert der Ort orange.",
        GuideStep.WaitForArrival => "Die Fahrzeuge sind unterwegs.",
        GuideStep.LeaveVehicle => "Löschfahrzeug auswählen und die Besatzung mit V absitzen lassen.",
        GuideStep.Explore => "Einen Trupp auswählen und unten „Lage erkunden“ wählen.",
        GuideStep.SecureFuel => "Kraftstoff läuft aus. Einen Trupp den Brandschutz sicherstellen lassen.",
        GuideStep.FreeTrapped => "Einen Trupp aus zwei Kräften die Person befreien lassen.",
        GuideStep.RescuePerson => "Einen Trupp mit Atemschutz die Person retten lassen. Wer noch klettern kann, kommt auch über Steckleiter oder Drehleiter heraus.",
        GuideStep.RescueByWindow => "Die Person kann noch klettern. Einen oder besser zwei freie Trupps auswählen und „Person über Steckleiter retten“ wählen. Danach den Löschangriff aufbauen.",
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

    public static string StanceOf(TacticalStance stance) => stance switch
    {
        TacticalStance.Rescue => "Rettung geht vor",
        TacticalStance.Attack => "Angriff: Das Feuer ist zu halten",
        TacticalStance.Defend => "Verteidigung: von außen halten, Nachbarn schützen",
        TacticalStance.Withdraw => "Rückzug: Das Dach hält nicht mehr lange",
        _ => throw new ArgumentOutOfRangeException(nameof(stance))
    };

    public static string DangerOf(DangerAhead ahead, Incident incident, bool isExact) => ahead.Danger switch
    {
        Danger.PersonWaiting => $"• Person {PlaceOf(ahead.Cell, incident)} kann noch selbst klettern",
        Danger.PersonHelpless => incident.Scenario.HasInterior
            ? $"• Person {PlaceOf(ahead.Cell, incident)} ist zu schwach zum Klettern"
            : "• Person ist in Lebensgefahr",
        Danger.FireSpreads when ahead.Exposure != null => $"• Feuer greift {When(ahead, isExact)} über: {NameOf(ahead.Exposure.Kind)}",
        Danger.FireSpreads when !incident.Scenario.HasInterior => $"• Feuer springt {When(ahead, isExact)} auf das nächste Auto über",
        Danger.FireSpreads => $"• Feuer springt {When(ahead, isExact)} über: {PlaceOf(ahead.Cell, incident)}",
        Danger.CollapseNear => $"• Einsturzgefahr {When(ahead, isExact)}",
        Danger.SmokeCanIgnite => $"• Rauch kann durchzünden: {PlaceOf(ahead.Cell, incident)}",
        _ => throw new ArgumentOutOfRangeException(nameof(ahead))
    };

    private static string When(DangerAhead ahead, bool isExact) => isExact ? $"in etwa {Rounded(ahead.Seconds)} s" : "bald";

    public static string AdviceOf(TacticalAdvice advice) => advice switch
    {
        TacticalAdvice.None => string.Empty,
        TacticalAdvice.StartAttack => "Löschangriff aufbauen",
        TacticalAdvice.RescueByLadder => "Person über Steckleiter retten",
        TacticalAdvice.RescueByCushion => "Sprungpolster, die Zeit reicht nicht für die Leiter",
        TacticalAdvice.RescueInside => "Trupp mit Atemschutz zur Person schicken",
        TacticalAdvice.Shield => "Riegelstellung aufbauen",
        TacticalAdvice.Retreat => "alle Trupps herausholen",
        _ => throw new ArgumentOutOfRangeException(nameof(advice))
    };

    /// <summary>Schätzung in Schritten von fünf Sekunden, genauer weiß es vor Ort niemand.</summary>
    private static int Rounded(double seconds) => Math.Max(5, (int)Math.Round(seconds / 5) * 5);

    public static string BurningUnits(IncidentKind kind, int count) => kind switch
    {
        IncidentKind.ApartmentFire => count == 1 ? "1 Wohnung brennt" : $"{count} Wohnungen brennen",
        IncidentKind.HouseFire => count == 1 ? "1 Zimmer brennt" : $"{count} Zimmer brennen",
        IncidentKind.CommercialFire => count == 1 ? "1 Abschnitt brennt" : $"{count} Abschnitte brennen",
        _ => count == 1 ? "1 Auto brennt" : $"{count} Autos brennen"
    };
}
