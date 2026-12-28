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
        IncidentKind.PatientTransfer => "Krankentransport",
        IncidentKind.AutomaticAlarm => "Brandmeldeanlage",
        IncidentKind.SmokeDetector => "Rauchmelder",
        IncidentKind.BinFire => "Mülltonnenbrand",
        IncidentKind.FieldFire => "Feldbrand",
        IncidentKind.ContainerFire => "Containerbrand",
        IncidentKind.GarageFire => "Garagenbrand",
        IncidentKind.RoofFire => "Dachstuhlbrand",
        IncidentKind.ChimneyFire => "Schornsteinbrand",
        IncidentKind.OilSpill => "Ölspur",
        IncidentKind.FallenTree => "Baum auf Straße",
        IncidentKind.DoorOpening => "Türöffnung",
        IncidentKind.RearEndCollision => "Auffahrunfall",
        IncidentKind.SidewalkCrash => "Unfall auf dem Gehweg",
        IncidentKind.BusAccident => "Busunfall",
        IncidentKind.PersonUnderLoad => "Person unter Last",
        IncidentKind.GasLeak => "Gasgeruch",
        IncidentKind.StuckLift => "Person im Aufzug",
        IncidentKind.FloodedCellar => "Wasser im Keller",
        IncidentKind.LooseRoofPart => "Loses Dachteil",
        IncidentKind.AnimalRescue => "Tierrettung",
        IncidentKind.HazmatLeak => "Gefahrstoffaustritt",
        IncidentKind.WaterRescue => "Person im Wasser",
        IncidentKind.ElectricCarFire => "Brennendes E-Auto",
        IncidentKind.WildlifeCrash => "Wildunfall",
        IncidentKind.WallCrash => "Auto gegen Hauswand",
        IncidentKind.TrappedChild => "Kind im Klettergerüst",
        IncidentKind.HangingBranch => "Loser Ast",
        IncidentKind.FloodedStreet => "Straße überflutet",
        IncidentKind.BrokenGasPipe => "Gasleitung beschädigt",
        IncidentKind.ScaffoldCollapse => "Gerüst eingestürzt",
        IncidentKind.TruckFire => "LKW-Brand",
        IncidentKind.ForestFire => "Waldbrand",
        IncidentKind.TrainFire => "Lokbrand",
        IncidentKind.MissingPerson => "Vermisste Person",
        IncidentKind.RiverRescue => "Person im Fluss",
        IncidentKind.CarInWater => "Auto im Wasser",
        IncidentKind.TramCrash => "Straßenbahnunfall",
        IncidentKind.PlaneCrash => "Flugzeugabsturz",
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
        Tool.CutOffSaw => "Trennschleifer",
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
            { Injured.Count: > 1 } => "viele Verletzte",
            { Injured.Count: 1 } => "eine Person ist verletzt",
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
            IncidentKind.PatientTransfer => $"„Wir brauchen einen Krankentransport. {scenario.Complaint}. Es eilt nicht.“",
            IncidentKind.AutomaticAlarm => "Die Brandmeldeanlage hat automatisch ausgelöst. Vor Ort hat noch niemand nachgesehen.",
            IncidentKind.SmokeDetector => "„Bei den Nachbarn piept seit Minuten ein Rauchmelder, und niemand macht auf.“",
            IncidentKind.BinFire => "„Hier brennen Mülltonnen, das Feuer greift schon auf die nächste über.“",
            IncidentKind.FieldFire => "„Auf dem Stoppelfeld brennt es, der Wind treibt das Feuer weiter!“",
            IncidentKind.ContainerFire => "„Aus einem Container am Hafen schlägt Qualm, daneben stehen noch mehr.“",
            IncidentKind.GarageFire => "„Aus einer Garage quillt Rauch, das Tor ist zu und niemand hat den Schlüssel!“",
            IncidentKind.RoofFire => "„Der Dachstuhl brennt, die Flammen schlagen oben heraus!" + person + "“",
            IncidentKind.ChimneyFire => "„Aus unserem Schornstein fliegen Funken, und es dröhnt wie ein Zug.“",
            IncidentKind.OilSpill => "„Hier ist eine lange Ölspur auf der Straße, gerade ist jemand mit dem Rad gerutscht.“",
            IncidentKind.FallenTree => "„Ein Baum ist umgestürzt und liegt halb auf der Straße.“",
            IncidentKind.DoorOpening => "„Meine Nachbarin macht seit gestern nicht auf, ich mache mir Sorgen.“",
            IncidentKind.RearEndCollision => "„Hier ist einer aufgefahren. Einem Fahrer tut der Nacken weh, und es läuft etwas aus.“",
            IncidentKind.SidewalkCrash => "„Ein Auto ist auf den Gehweg gerast und hat einen Fußgänger erfasst! Er liegt am Boden, der Fahrer blutet am Kopf.“",
            IncidentKind.BusAccident => "„Ein Reisebus ist von der Straße abgekommen! Da sind viele Verletzte!“",
            IncidentKind.PersonUnderLoad => "„Eine Palette ist umgekippt, unser Kollege liegt darunter! Schnell!“",
            IncidentKind.GasLeak => "„Im ganzen Haus riecht es nach Gas. Wir sind schon draußen.“",
            IncidentKind.StuckLift => "„Der Aufzug hängt zwischen den Stockwerken, und wir sind drin!“",
            IncidentKind.FloodedCellar => "„Unser Keller läuft voll, das Wasser steht schon kniehoch.“",
            IncidentKind.LooseRoofPart => "„Am Dach hat sich ein Blech gelöst, das kann jeden Moment auf den Gehweg fallen.“",
            IncidentKind.AnimalRescue => "„Eine Katze sitzt seit heute früh im Baum und kommt nicht mehr herunter.“",
            IncidentKind.HazmatLeak => "„Uns ist ein Fass umgefallen, da läuft etwas aus, und es brennt in den Augen.“",
            IncidentKind.WaterRescue => "„Im Teich ist jemand, der sich kaum noch über Wasser hält!“",
            IncidentKind.ElectricCarFire => "„An der Ladesäule brennt ein Elektroauto, es zischt und knallt!“",
            IncidentKind.TruckFire => "„Auf der Landstraße brennt ein Lastwagen, der Fahrer ist heraus. Unter der Zugmaschine läuft etwas aus.“",
            IncidentKind.ForestFire => "„Am Waldrand brennt der Boden, und der Wind treibt das Feuer zwischen die Bäume!“",
            IncidentKind.TrainFire => "Der Fahrdienstleiter meldet: „Unsere Rangierlok brennt, sie steht vor der Güterhalle. Die Oberleitung hat noch Strom!“",
            IncidentKind.MissingPerson => "„Mein Vater ist vom Spaziergang nicht zurück. Er findet allein nicht mehr nach Hause!“",
            IncidentKind.RiverRescue => "„Im Fluss treibt jemand und ruft um Hilfe! Vom Ufer kommen wir nicht heran.“",
            IncidentKind.CarInWater => "„Ein Auto ist die Böschung hinunter in den Fluss gerollt. Es geht unter, und der Fahrer ist noch drin!“",
            IncidentKind.TramCrash when !call.ReportsPerson => "„Die Straßenbahn hat ein Auto gerammt. Ich glaube, alle sind ausgestiegen.“",
            IncidentKind.TramCrash => "„Die Straßenbahn hat ein Auto gerammt! Der Fahrer steckt fest, und in der Bahn sind Leute gestürzt.“",
            IncidentKind.PlaneCrash when !call.ReportsPerson => "„Ein kleines Flugzeug ist auf das Feld gestürzt! Ob noch jemand drin ist, sehe ich nicht.“",
            IncidentKind.PlaneCrash => "„Ein kleines Flugzeug ist auf das Feld gestürzt! Einer ist heraus, der andere hängt noch in der Kabine.“",
            IncidentKind.WildlifeCrash => "„Mir ist ein Reh vors Auto gelaufen. Ich habe mich am Kopf gestoßen, und der Wagen steht noch halb auf der Straße.“",
            IncidentKind.WallCrash => "„Ein Auto ist in unsere Hauswand gefahren! Der Fahrer rührt sich kaum, und in der Wand sind Risse.“",
            IncidentKind.TrappedChild => "„Ein Kind steckt mit dem Bein im Klettergerüst fest und weint. Wir bekommen es nicht heraus.“",
            IncidentKind.HangingBranch => "„Im Park hängt ein dicker Ast nur noch an ein paar Fasern, genau über dem Weg.“",
            IncidentKind.FloodedStreet => "„Die Straße steht unter Wasser, die Gullys schaffen es nicht mehr.“",
            IncidentKind.BrokenGasPipe => "„Unser Bagger hat eine Gasleitung erwischt, es zischt aus der Grube!“",
            IncidentKind.ScaffoldCollapse => "„Das Gerüst ist zusammengebrochen! Einer liegt darunter, ein anderer ist verletzt.“",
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

    /// <summary>Ergebnis der Erkundung, wenn die Person in Gefahr erst noch erreicht oder gefunden werden muss.</summary>
    public static string SearchReportOf(IncidentKind kind) => kind switch
    {
        IncidentKind.WaterRescue or IncidentKind.RiverRescue => "! Erkundung: Eine Person treibt im Wasser",
        IncidentKind.CarInWater => "! Erkundung: Eine Person ist noch im versunkenen Auto",
        IncidentKind.MissingPerson => "! Erkundung: Von der vermissten Person fehlt jede Spur, Gelände absuchen",
        IncidentKind.TrappedChild => "! Erkundung: Ein Kind steckt fest",
        _ => "Erkundung: Hinter der Tür antwortet niemand"
    };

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
        GuideStep.StartFireAttack when scenario.HasGates => "Das Tor ist zu, von außen lässt sich nur kühlen. Löschfahrzeug auswählen und „Löschangriff aufbauen“ wählen: Ein Trupp kühlt, der andere schneidet das Tor auf.",
        GuideStep.StartFireAttack => "Fahrzeuge am Einsatzort auswählen und unten „Löschangriff aufbauen“ wählen. Die Trupps sitzen ab und erledigen den Rest. Schneller am Feuer ist ein einzelner Trupp mit „Schnellangriff“.",
        GuideStep.ExtinguishFire => scenario.HasInterior
            ? "Einen Trupp löschen lassen. Er setzt bei Bedarf selbst den Verteiler. Der Innenangriff wirkt stärker, braucht aber Atemschutz."
            : "Einen Trupp das Feuer löschen lassen.",
        GuideStep.ReinforceAttack => "Das Feuer breitet sich aus. Setze einen weiteren Trupp zum Löschen ein.",
        GuideStep.Ventilate => "Das Feuer ist aus, der Rauch steht noch im Haus. Einen Trupp den Lüfter aufstellen lassen.",
        GuideStep.Work when scenario.Kind == IncidentKind.TrainFire => "Die Oberleitung steht noch unter Spannung, niemand darf Wasser geben. Einen Trupp „Oberleitung erden“ lassen.",
        GuideStep.Work when scenario.Kind == IncidentKind.MissingPerson => "Trupps auswählen und „Gelände absuchen“ wählen. Je mehr Trupps in der Suchkette gehen, desto schneller geht es.",
        GuideStep.Work => "Einen Trupp der Feuerwehr auswählen und den nächsten Arbeitsschritt beginnen lassen. Mit passendem Gerät geht es schneller.",
        GuideStep.MopUp => "Glutnester können wieder aufflammen. Einen Trupp „Glutnester ablöschen“ lassen.",
        GuideStep.WaitForCrews when scenario.IsMedical => "Der Rettungsdienst versorgt den Patienten. Danach entscheidest du über den Transport.",
        GuideStep.WaitForCrews when scenario.IsTechnical => "Die Trupps arbeiten. Weitere Trupps machen es schneller.",
        GuideStep.WaitForCrews => "Die Trupps arbeiten. Behalte Feuer und Atemluft im Blick.",
        _ => throw new ArgumentOutOfRangeException(nameof(step))
    };

    /// <summary>Lage einer Einheit im Gebäude, etwa "2. OG, Westseite".</summary>
    public static string PlaceOf(FireCell cell, Incident incident)
    {
        if (!incident.Scenario.HasInterior)
        {
            return incident.Scenario.Kind switch
            {
                IncidentKind.TrafficAccident or IncidentKind.TramCrash => "im Auto",
                IncidentKind.PlaneCrash => "im Flugzeug",
                IncidentKind.PersonUnderLoad => "unter der Last",
                IncidentKind.ScaffoldCollapse => "unter dem Gerüst",
                IncidentKind.GarageFire => $"in Garage {cell.Column + 1}",
                _ => "im Freien"
            };
        }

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
        Danger.FireSpreads when !incident.Scenario.HasInterior => $"• Feuer springt {When(ahead, isExact)} {NextObject(incident.Scenario.Kind)} über",
        Danger.FireSpreads => $"• Feuer springt {When(ahead, isExact)} über: {PlaceOf(ahead.Cell, incident)}",
        Danger.CollapseNear => $"• Einsturzgefahr {When(ahead, isExact)}",
        Danger.SmokeCanIgnite => $"• Rauch kann durchzünden: {PlaceOf(ahead.Cell, incident)}",
        _ => throw new ArgumentOutOfRangeException(nameof(ahead))
    };

    private static string NextObject(IncidentKind kind) => kind switch
    {
        IncidentKind.BinFire => "auf die nächste Tonne",
        IncidentKind.ContainerFire => "auf den nächsten Container",
        IncidentKind.GarageFire => "auf die nächste Garage",
        IncidentKind.FieldFire => "weiter über das Feld",
        IncidentKind.ForestFire => "auf die nächsten Bäume",
        IncidentKind.TruckFire => "auf den Auflieger",
        IncidentKind.TrainFire => "auf den nächsten Wagen",
        IncidentKind.VehicleFire or IncidentKind.TrafficAccident or IncidentKind.RearEndCollision or IncidentKind.ElectricCarFire => "auf das nächste Auto",
        _ => "auf die Umgebung"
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

    /// <summary>Teile eines Gebäudes im Dativ, etwa "2 von 5 Wohnungen".</summary>
    public static string UnitsOf(IncidentKind kind, int count) => kind switch
    {
        IncidentKind.ApartmentFire => count == 1 ? "Wohnung" : "Wohnungen",
        IncidentKind.HouseFire => count == 1 ? "Zimmer" : "Zimmern",
        IncidentKind.CommercialFire => count == 1 ? "Abschnitt" : "Abschnitten",
        _ => count == 1 ? "Raum" : "Räumen"
    };

    /// <summary>Schätzung in Schritten von fünf Sekunden, genauer weiß es vor Ort niemand.</summary>
    private static int Rounded(double seconds) => Math.Max(5, (int)Math.Round(seconds / 5) * 5);

    public static string BurningUnits(IncidentKind kind, int count) => kind switch
    {
        IncidentKind.ApartmentFire => count == 1 ? "1 Wohnung brennt" : $"{count} Wohnungen brennen",
        IncidentKind.HouseFire => count == 1 ? "1 Zimmer brennt" : $"{count} Zimmer brennen",
        IncidentKind.CommercialFire => count == 1 ? "1 Abschnitt brennt" : $"{count} Abschnitte brennen",
        IncidentKind.VehicleFire or IncidentKind.TrafficAccident or IncidentKind.RearEndCollision or IncidentKind.ElectricCarFire => count == 1 ? "1 Auto brennt" : $"{count} Autos brennen",
        IncidentKind.BinFire => count == 1 ? "1 Tonne brennt" : $"{count} Tonnen brennen",
        IncidentKind.ContainerFire => count == 1 ? "1 Container brennt" : $"{count} Container brennen",
        IncidentKind.GarageFire => count == 1 ? "1 Garage brennt" : $"{count} Garagen brennen",
        IncidentKind.FieldFire => count == 1 ? "1 Teil des Felds brennt" : $"{count} Teile des Felds brennen",
        IncidentKind.ForestFire => count == 1 ? "1 Teil des Waldrands brennt" : $"{count} Teile des Waldrands brennen",
        IncidentKind.TruckFire => count == 1 ? "ein Teil des Lastzugs brennt" : "der ganze Lastzug brennt",
        IncidentKind.TrainFire => count == 1 ? "1 Teil des Zugs brennt" : $"{count} Teile des Zugs brennen",
        IncidentKind.PlaneCrash => "das Flugzeug brennt",
        IncidentKind.SidewalkCrash or IncidentKind.WildlifeCrash or IncidentKind.WallCrash or IncidentKind.TramCrash => "das Auto brennt",
        IncidentKind.BusAccident => "der Bus brennt",
        IncidentKind.PersonUnderLoad or IncidentKind.ScaffoldCollapse => "die Umgebung brennt",
        IncidentKind.BrokenGasPipe => "das Gas brennt",
        _ => count == 1 ? "1 Raum brennt" : $"{count} Räume brennen"
    };

    /// <summary>Befehl für einen Arbeitsschritt.</summary>
    public static string OrderOf(WorkKind kind) => kind switch
    {
        WorkKind.ResetAlarm => "Anlage prüfen und zurückstellen",
        WorkKind.SilenceDetector => "Rauchmelder abschalten",
        WorkKind.OpenDoor => "Tür öffnen",
        WorkKind.SpreadBinder => "Ölspur abstreuen",
        WorkKind.SweepBinder => "Bindemittel aufkehren",
        WorkKind.SawTree => "Baum zersägen",
        WorkKind.ClearRoad => "Straße räumen",
        WorkKind.ShutOffGas => "Gas abstellen",
        WorkKind.MeasureGas => "Lüften und nachmessen",
        WorkKind.PumpWater => "Keller auspumpen",
        WorkKind.FreeLift => "Aufzug öffnen",
        WorkKind.SweepChimney => "Schornstein kehren",
        WorkKind.SecureRoofPart => "Dachteil sichern",
        WorkKind.RescueAnimal => "Tier retten",
        WorkKind.SecureVehicle => "Fahrzeug sichern",
        WorkKind.SealLeak => "Leck abdichten",
        WorkKind.CollectHazmat => "Gefahrstoff aufnehmen",
        WorkKind.RescueFromWater => "Person aus dem Wasser holen",
        WorkKind.CoolBattery => "Akku kühlen",
        WorkKind.PropWall => "Hauswand abstützen",
        WorkKind.FreeChild => "Kind befreien",
        WorkKind.SawBranch => "Ast absägen",
        WorkKind.ClearDrains => "Gullys frei machen",
        WorkKind.SqueezePipe => "Gasleitung abquetschen",
        WorkKind.EarthLine => "Oberleitung erden",
        WorkKind.SearchArea => "Gelände absuchen",
        WorkKind.LaunchBoat => "Boot zu Wasser lassen",
        WorkKind.DiveForPerson => "Taucher einsetzen",
        WorkKind.PullOutCar => "Auto herausziehen",
        _ => throw new ArgumentOutOfRangeException(nameof(kind))
    };

    /// <summary>Meldung nach einem Arbeitsschritt.</summary>
    public static string ResultOf(WorkKind kind) => kind switch
    {
        WorkKind.ResetAlarm => "Kein Feuer mehr, die Anlage ist zurückgestellt",
        WorkKind.SilenceDetector => "Der Rauchmelder ist aus",
        WorkKind.OpenDoor => "Die Tür ist offen",
        WorkKind.SpreadBinder => "Die Ölspur ist abgestreut",
        WorkKind.SweepBinder => "Die Straße ist wieder sauber",
        WorkKind.SawTree => "Der Baum ist zersägt",
        WorkKind.ClearRoad => "Die Straße ist wieder frei",
        WorkKind.ShutOffGas => "Das Gas ist abgestellt",
        WorkKind.MeasureGas => "Kein Gas mehr messbar",
        WorkKind.PumpWater => "Der Keller ist leer gepumpt",
        WorkKind.FreeLift => "Alle sind aus dem Aufzug heraus",
        WorkKind.SweepChimney => "Der Schornstein ist frei",
        WorkKind.SecureRoofPart => "Das Dachteil ist gesichert",
        WorkKind.RescueAnimal => "Die Katze ist wieder unten",
        WorkKind.SecureVehicle => "Das Fahrzeug ist gesichert",
        WorkKind.SealLeak => "Das Leck ist dicht",
        WorkKind.CollectHazmat => "Der Gefahrstoff ist aufgenommen",
        WorkKind.RescueFromWater => "Die Person ist an Land",
        WorkKind.CoolBattery => "Der Akku ist kalt",
        WorkKind.PropWall => "Die Hauswand steht sicher",
        WorkKind.FreeChild => "Das Kind ist frei",
        WorkKind.SawBranch => "Der Ast liegt am Boden",
        WorkKind.ClearDrains => "Das Wasser läuft ab",
        WorkKind.SqueezePipe => "Es strömt kein Gas mehr aus",
        WorkKind.EarthLine => "Die Oberleitung ist geerdet, jetzt darf Wasser fließen",
        WorkKind.SearchArea => "Die vermisste Person ist gefunden",
        WorkKind.LaunchBoat => "Das Boot ist im Wasser",
        WorkKind.DiveForPerson => "Der Taucher hat die Person an Land gebracht",
        WorkKind.PullOutCar => "Das Auto steht wieder am Ufer",
        _ => throw new ArgumentOutOfRangeException(nameof(kind))
    };
}
