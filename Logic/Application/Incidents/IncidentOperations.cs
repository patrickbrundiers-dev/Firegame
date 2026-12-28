using System;
using System.Collections.Generic;
using System.Linq;
using FireCommand.Application.Orders;
using FireCommand.Application.Vehicles;
using FireCommand.Domain.Fire;
using FireCommand.Domain.Incidents;
using FireCommand.Domain.Orders;
using FireCommand.Domain.Units;
using FireCommand.Domain.Vehicles;
using FireCommand.Domain.World;

namespace FireCommand.Application.Incidents
{
    public enum IncidentNotice
    {
        Alarm,
        CommandPostReady,
        /// <summary>Der Wasserwerfer ruht, weil ein Trupp im Gebäude ist.</summary>
        MonitorHeld,
        /// <summary>Die Drehleiter steht, aber in Reichweite ist kein Löschfahrzeug.</summary>
        LadderNeedsPump,
        /// <summary>Im Korb der Drehleiter ist Wasser am Rohr.</summary>
        LadderLineLaid,
        /// <summary>Es brennt an mehreren Stellen, ein zweiter Trupp geht mit hinein.</summary>
        SecondSquadEnters,
        /// <summary>Für einen zweiten Trupp im Haus fehlt draußen der Sicherheitstrupp.</summary>
        SecondSquadMissing,
        PersonLocated,
        NobodyInDanger,
        SiteSecured,
        FuelIgnited,
        HydrantConnected,
        DistributorPlaced,
        MainLineLaid,
        AttackLinesLaid,
        /// <summary>Nur noch ein Viertel im Tank, und kein Hydrant oder Tankwagen speist nach.</summary>
        TankLow,
        TankEmpty,
        /// <summary>Im Gebäude ist das Wasser ausgefallen, der Trupp kommt heraus.</summary>
        RetreatNoWater,
        /// <summary>Das Tor ist auf, das Feuer dahinter ist zu erreichen.</summary>
        GateOpened,
        /// <summary>Beim Öffnen schlagen Flammen heraus, Atemschutz und ein bereites Rohr schützen den Trupp.</summary>
        GateFlash,
        /// <summary>Flammen schlagen einem ungeschützten Trupp entgegen.</summary>
        GateFlashUnprotected,
        /// <summary>Eine Einsatzkraft ist verletzt, ein Kollege bringt sie weg.</summary>
        FirefighterHurt,
        RetreatLowAir,
        RetreatHeat,
        PersonRescued,
        /// <summary>Das Unfallauto ist gesichert und unterbaut.</summary>
        VehicleStabilised,
        /// <summary>Eine Kraft betreut die eingeklemmte Person im Auto.</summary>
        PersonReached,
        /// <summary>Die Befreiung wartet, solange Kraftstoff ausläuft.</summary>
        FireProtectionMissing,
        PersonLost,
        FireOut,
        FanRunning,
        /// <summary>Ein Glutnest ist wieder aufgeflammt.</summary>
        Rekindled,
        /// <summary>Alle Glutnester sind abgelöscht.</summary>
        EmbersOut,
        /// <summary>Tragende Teile sind ausgebrannt, alle müssen heraus.</summary>
        CollapseImminent,
        RoofCollapsed,
        PatientTreated,
        /// <summary>Das Feuer hat auf ein Haus, einen Baum oder ein Auto daneben übergegriffen.</summary>
        FireSpread,
        /// <summary>Alle Verletzten sind gesichtet und eingeteilt.</summary>
        TriageDone,
        /// <summary>Mehr geht ohne Notarzt nicht.</summary>
        DoctorNeeded,
        PatientLoaded,
        PatientDied,
        VehicleTooClose,
        /// <summary>Vor Ort sieht es anders aus, als der Anrufer es gemeldet hat.</summary>
        CallCorrected,
        /// <summary>Gilt für die ganze Leitstelle, nicht nur für diesen Einsatz.</summary>
        AlarmLevelRaised,
        AlarmLevelLowered,
        /// <summary>Gas oder Ruß hat sich entzündet, weil niemand rechtzeitig fertig war.</summary>
        GasIgnited,
        /// <summary>Schaulustige behindern die Arbeit.</summary>
        OnlookersInWay,
        SceneCordoned,
        /// <summary>Druckabfrage der Atemschutzüberwachung bei zwei Dritteln und bei einem Drittel der Luft.</summary>
        AirCheckEarly,
        AirCheckLate,
        SafetySquadReady,
        /// <summary>Ein Trupp kommt aus eigener Kraft nicht mehr heraus.</summary>
        Mayday,
        /// <summary>Der Sicherheitstrupp ist auf dem Weg zum Trupp in Not.</summary>
        SafetySquadEnters,
        /// <summary>Der Trupp in Not hat frische Luft und wird herausgebracht.</summary>
        SquadHelped,
        /// <summary>Ein Trupp ist im Gebäude, ohne dass draußen einer zu seiner Rettung bereitsteht.</summary>
        SafetySquadMissing,
        /// <summary>Kein Wasser von außen in den Raum, in dem ein eigener Trupp arbeitet.</summary>
        OutsideWaterHeld,
        /// <summary>Ein Trupp weicht vom üblichen Ablauf ab und geht wegen Lebensgefahr sofort ohne Rohr vor.</summary>
        RescueWithoutLine,
        /// <summary>Angesammelte Rauchgase haben durchgezündet.</summary>
        SmokeIgnited,
        /// <summary>Ein ganzer Raum steht schlagartig in Flammen.</summary>
        Flashover,
        /// <summary>Alle Trupps verlassen auf Befehl das Gebäude und halten das Feuer von außen auf.</summary>
        RetreatOrdered,
        /// <summary>Trupps dürfen wieder hinein.</summary>
        EntryAllowed,
        /// <summary>Neben dem Brand ist nichts mehr zu schützen.</summary>
        ShieldOver,
        /// <summary>Die Person kann nicht mehr selbst auf die Leiter steigen oder springen.</summary>
        PersonTooWeak,
        /// <summary>Der Lüfter läuft, bevor Wasser am Feuer ist.</summary>
        FanFeedsFire
    }

    /// <summary>
    /// Führt die Aufträge der Trupps am Einsatzort schrittweise aus. Trupps wechseln ihren Auftrag nie
    /// von sich aus, sie ziehen sich nur bei Lebensgefahr zurück und melden das.
    /// </summary>
    public sealed partial class IncidentOperations
    {
        private const int MinSquadSize = 2;
        
        /// <summary>Hohlstrahlrohr mit 235 Litern je Minute.</summary>
        private const double NozzleLitersPerSecond = 3.9;

        /// <summary>Durch das Fenster erreicht nur ein Teil des Wassers den Brand.</summary>
        private const double OutsideEffect = 0.5;

        /// <summary>Ein Auto lässt sich von außen fast vollständig treffen.</summary>
        private const double OutsideEffectOnVehicles = 0.8;
        private const double DistanceToBuilding = 10;
        private const double SpaceBetweenNozzles = 2.4;
        private const double DistanceToVehicles = 6;

        /// <summary>Seitlich versetzt, damit vor dem Auto Platz für das Rettungsgerät bleibt.</summary>
        private const double DistanceToSecure = 3;
        private const double SecondsToExplore = 8;

        /// <summary>So weit neben und vor dem Eingang sieht sich der zweite bei der Erkundung um.</summary>
        private const double SecondLooksAside = 6;
        private const double SecondLooksFrom = 3;

        /// <summary>So weit legt der zweite die Leitungen vom Verteiler in Richtung Eingang aus.</summary>
        private const double LengthOfLaidLine = 5;
        private const double SecondsAtHydrant = 8;
        private const double SecondsToEquip = 3;
        private const double SecondsToPlaceDistributor = 3;
        private const double SecondsToLayMainLine = 4;
        private const double SecondsPerAttackLine = 4;
        private const double SecondsToTakeLine = 2;
        private const double DistributorDistance = 8;
        private const double DistanceBehindPump = 1.2;

        /// <summary>Unter dieser Menge beginnt im Löschangriff kein Trupp mit dem Löschen.</summary>
        private const double MinLitersToAttack = 100;
        private const double SecondsToPickUp = 6;
        private const double SecondsToSecure = 12;
        private const double InjuryFromImmediateRescue = 0.25;
        private const double SecondsPerMeterOfLongLine = 0.15;
        private const double PaceWithHeavyTools = 1.8;
        private const double SecondsToCordonOff = 10;
        private const double SecondsToLoad = 4;
        private const double SecondsToLift = 5;
        private const double DistanceBehindAmbulance = 1.8;

        /// <summary>Reicht auch dann, wenn am Einsatzort schon alles zugeparkt ist und der Rettungswagen weiter hinten hält.</summary>
        private const double MaxDistanceToAmbulance = 160;
        private const double SecondsPerFloor = 5;
        private const double SecondsPerColumn = 3;
        private const double MinAirToEnter = 0.5;
        private const double AirToMopUp = 0.35;
        private const double HeatLimit = 0.85;

        /// <summary>Kühler Rauch zündet nicht mehr durch, erst darunter geht ein Trupp von der Tür in den Raum.</summary>
        public const double SafeSmokeTemperature = 280;

        /// <summary>Wird es drinnen wieder so heiß, geht der Trupp an die Tür zurück.</summary>
        public const double SmokeTooHotToStay = 450;

        /// <summary>So lange versucht es der Trupp allein mit Sprühstößen, danach löscht er von der Tür aus.</summary>
        private const double SecondsOfPulses = 3;

        /// <summary>Von der Tür aus trifft der Strahl nicht jede Brandstelle voll.</summary>
        private const double EffectFromDoor = 0.85;

        /// <summary>Anteil der Zeit, in der das Rohr bei kurzen Sprühstößen offen ist.</summary>
        private const double ShareOfPulse = 0.35;

        /// <summary>Dichter Rauch bremst Trupps im Gebäude um so viel.</summary>
        private const double SlowdownInSmoke = 0.3;

        /// <summary>Darunter ist ein Gebäude ohne Atemschutz zu betreten.</summary>
        private const double ClearAir = 0.15;
        private const double SecondsToStartFan = 4;
        private const double SecondsToMopUp = 14;
        private const double DistanceToFan = 3;
        private const double FanBesideEntrance = 1.4;
        private const double SecondsForLadderRescue = 15;

        /// <summary>So viel schneller kommt ein Trupp heraus, dem der Sicherheitstrupp entgegengeht.</summary>
        private const double PaceWithSafetySquad = 1.6;
        private const double SafetyBesideEntrance = 3.5;
        private const double SafetyBeforeEntrance = 2.5;
        public const double QuickLineLength = 50;
        private const double QuickLitersPerSecond = 2.5;
        private const double HealthInDanger = 0.6;
        private const double HealthPerLevel = 0.1;
        private const double SmokeInDanger = 0.6;
        private const double SmokePerLevel = 0.12;

        /// <summary>Erfahrene Trupps finden sich auch im Rauch zurecht.</summary>
        private const double SlowdownPerLevel = 0.07;

        private readonly CrewRoster _roster;
        private readonly OrderService _orders;
        private readonly ICrewPlacement _placement;
        private readonly CrewService _crew;
        private readonly LadderService _ladders;
        private readonly RoadTraffic _traffic;
        private readonly CommandFeedback _feedback;
        private readonly List<CrewTask> _tasks = new List<CrewTask>();
        private HoseDistributor _distributor;
        private bool _isMainLineAtDistributor;
        private (string VehicleId, MapPoint Position)? _fan;
        private string _rescueLadder;
        private bool _warnedOfMissingSafety;
        private bool _warnedOfFuel;
        private double _ladderSecondsLeft;

        public IncidentOperations(
            Incident incident, CrewRoster roster, WaterSupply water, OrderService orders, ICrewPlacement placement,
            RoadTraffic traffic, CrewService crew, LadderService ladders, CommandFeedback feedback)
        {
            Incident = incident;
            _roster = roster;
            _orders = orders;
            _placement = placement;
            _traffic = traffic;
            _crew = crew;
            _ladders = ladders;
            _feedback = feedback;
            Water = water;
        }

        /// <summary>Meldung und betroffener Trupp oder betroffenes Fahrzeug, null für den ganzen Einsatz.</summary>
        public event Action<IncidentNotice, string> Notified;

        /// <summary>Der Einsatz ist beendet und bewertet.</summary>
        public event Action Closed;

        public Incident Incident { get; }
        public WaterSupply Water { get; }
        public IReadOnlyCollection<Firefighter> Units => _roster.Units;

        /// <summary>Laufende Aufträge an diesem Einsatzort.</summary>
        public IReadOnlyList<CrewTask> Tasks => _tasks;

        internal IReadOnlyList<Hydrant> Hydrants { get; set; } = Array.Empty<Hydrant>();

        /// <summary>Verteiler vor diesem Gebäude, null solange keiner steht.</summary>
        public HoseDistributor Distributor => _distributor != null && Water.IsInPlace(_distributor) ? _distributor : null;

        /// <summary>Platz des laufenden Lüfters, null solange keiner läuft. Fährt sein Fahrzeug weg, ist er mit abgebaut.</summary>
        public MapPoint? Fan => _fan is { } fan && Water.Reaches(fan.VehicleId, fan.Position) ? fan.Position : null;

        /// <summary>Lohnt sich ein Lüfter?</summary>
        public bool NeedsFan => NeedsDistributor && Fan == null && !Incident.Fire.HasCollapsed && !IsAirClear;

        /// <summary>Glut in einer Garage oder einem einsturzgefährdeten Gebäude wird von außen abgelöscht.</summary>
        internal bool MustCoolFromOutside => (Incident.IsUnsafe || Incident.Scenario.HasGates) && Incident.Fire.HasEmbers;

        /// <summary>Gibt es für ein Strahlrohr noch etwas zu tun?</summary>
        internal bool NeedsWater => Incident.Fire.IsBurning || Incident.Surroundings.IsBurning || MustCoolFromOutside;

        /// <summary>Bei brennenden Autos genügt eine Leitung direkt vom Fahrzeug.</summary>
        public bool NeedsDistributor => Incident.Scenario.HasInterior;

        /// <summary>Steht ein Löschfahrzeug nah genug am Brand?</summary>
        public bool CanReachFire => PumpForAttack != null;

        /// <summary>Löschangriff, der hier auf einen einzigen Befehl läuft, sonst null.</summary>
        public FireAttack CompleteAttack =>
            _roster.Attacks.FirstOrDefault(attack => attack.Owner == this && attack.Goal == AttackGoal.Complete);

        /// <summary>Hier verbrauchtes Löschwasser.</summary>
        public double LitersUsed { get; private set; }

        /// <summary>Prüft, ob ein Rettungswagen noch frei ist.</summary>
        internal Func<string, bool> CanTakePatient { get; set; } = _ => true;

        /// <summary>Rettungswagen, der gerade eine Person aufgenommen hat.</summary>
        internal event Action<string, Patient> PatientLoaded;

        /// <summary>Drehleiter, die gerade eine Person rettet, sonst null.</summary>
        public string RescueLadder => _rescueLadder;

        /// <summary>Aufgerichtete Drehleiter, die an das Fenster der gefundenen Person reicht, null ohne eine solche.</summary>
        public string LadderAtCasualty => Incident.Casualty?.State != CasualtyState.Located ? null
            : _traffic.Vehicles.Where(vehicle => vehicle.Type.HasLadder && _ladders.StateOf(vehicle.Id) == LadderState.Raised)
                .Select(vehicle => vehicle.Id).FirstOrDefault(LadderReachesCasualty);

        /// <summary>Restliche Atemluft, 0 bis 1.</summary>
        public double AirOf(string unitId) => _roster.AirOf(unitId);

        public CrewTask TaskOf(string unitId) => _roster.TaskOf(unitId);

        public bool IsInside(string unitId) => TaskOf(unitId)?.IsInside == true;

        public void Explore(IEnumerable<string> unitIds)
        {
            if (IsActive(unitIds))
                StartPerSquad(CrewTaskKind.Explore, unitIds, Incident.Entrance);
        }

        /// <summary>Das erste Fahrzeug ist da und erkennt auf Sicht, was passiert ist.</summary>
        internal void Reach()
        {
            bool wasUnknown = !Incident.IsKindKnown;
            Incident.Reach();
            if (wasUnknown && Incident.Phase == IncidentPhase.Active)
                Notify(IncidentNotice.CallCorrected);
        }

        private void Explore()
        {
            EmergencyCall known = Incident.Known;
            Incident.Explore();
            if (known.ReportsPerson != Incident.Known.ReportsPerson || known.ReportsSevere != Incident.Known.ReportsSevere)
                Notify(IncidentNotice.CallCorrected);
        }

        /// <summary>
        /// Lässt die Trupps den ganzen Löschangriff selbst aufbauen und durchführen. Jeder neue Befehl
        /// an einen Trupp nimmt ihn wieder heraus.
        /// </summary>
        public void StartFireAttack(IEnumerable<string> unitIds)
        {
            if (IsActive(unitIds) && !RefuseAll(unitIds, !Incident.Fire.IsBurning, RefusalReason.NothingBurning))
                Join(AttackGoal.Complete, unitIds);
        }

        public void AttackOutside(IEnumerable<string> unitIds)
        {
            if (!IsActive(unitIds) || RefuseAll(unitIds, !Incident.Fire.IsBurning && !Incident.Surroundings.IsBurning, RefusalReason.NothingBurning))
                return;

            // Brennt nur noch die Umgebung, ist das dieselbe Arbeit wie eine Riegelstellung.
            if (!Incident.Fire.IsBurning)
                Shield(unitIds);
            else if (NeedsDistributor)
                Join(AttackGoal.Outside, unitIds);
            else
                StartPerSquad(CrewTaskKind.AttackOutside, unitIds, PlaceForAttackOutside());
        }

        public void AttackInside(IEnumerable<string> unitIds)
        {
            if (IsActive(unitIds)
                && !RefuseAll(unitIds, !Incident.IsExplored, RefusalReason.NotExplored)
                && !RefuseAll(unitIds, Incident.IsUnsafe, RefusalReason.CollapseDanger)
                && !RefuseAll(unitIds, IsDefensive, RefusalReason.RetreatOrdered)
                && !RefuseAll(unitIds, !Incident.Fire.IsBurning, RefusalReason.NothingBurning))
                Join(AttackGoal.Inside, unitIds);
        }

        public void RescueInside(IEnumerable<string> unitIds)
        {
            if (IsActive(unitIds)
                && !RefuseAll(unitIds, !Incident.IsExplored, RefusalReason.NotExplored)
                && !RefuseAll(unitIds, Incident.Casualty?.State != CasualtyState.Located, RefusalReason.NobodyMissing)
                && !RefuseAll(unitIds, Incident.IsUnsafe, RefusalReason.CollapseDanger)
                && !RefuseAll(unitIds, IsDefensive, RefusalReason.RetreatOrdered))
                StartPerSquad(CrewTaskKind.RescueInside, unitIds, Incident.Entrance);
        }

        /// <summary>Stellt einen Trupp mit Atemschutz vor dem Eingang bereit, der Trupps in Not heraushilft.</summary>
        public void StandBy(IEnumerable<string> unitIds)
        {
            if (IsActive(unitIds) && !RefuseAll(unitIds, !NeedsDistributor, RefusalReason.NothingBurning)
                && !RefuseAll(unitIds, IsDefensive, RefusalReason.RetreatOrdered))
                StartPerSquad(CrewTaskKind.StandBy, unitIds, PlaceForSafetySquad);
        }

        /// <summary>
        /// Schnellangriff: Ein Trupp geht mit der fest angeschlossenen Leitung des Löschfahrzeugs vor, ohne Verteiler und
        /// nur mit dem Wasser aus dem Tank. Das Fahrzeug muss dafür nah genug stehen.
        /// </summary>
        public void QuickAttack(IEnumerable<string> unitIds)
        {
            if (!IsActive(unitIds) || RefuseAll(unitIds, !Incident.Fire.IsBurning, RefusalReason.NothingBurning)
                || RefuseAll(unitIds, PumpForQuickAttack == null, RefusalReason.TooFarForQuickAttack))
                return;

            List<string> ids = unitIds.ToList();
            Join(AttackGoal.Quick, ids.Where(id => _roster[id].SquadId == _roster[ids[0]].SquadId));
        }

        /// <summary>Stehendes Löschfahrzeug mit freiem Schnellangriff in Reichweite, sonst null.</summary>
        public string PumpForQuickAttack
        {
            get
            {
                string pump = Water.NearestPump(Incident.Entrance);
                return pump != null && DistanceTo(pump, Incident.Entrance) <= QuickLineLength
                    && !_tasks.Any(task => task.IsQuick && task.SupplierId == pump) ? pump : null;
            }
        }

        /// <summary>
        /// Ist die vermisste Person so gefährdet, dass der Trupp nicht auf Wasser und Sicherheitstrupp wartet?
        /// Erfahrene Trupps erkennen das früher.
        /// </summary>
        internal bool MustRescueAtOnce(IReadOnlyList<string> unitIds)
        {
            if (!(Incident.Casualty is { State: CasualtyState.Located } person))
                return false;
            double experience = ExperienceOf(unitIds);
            return person.Cell.State == FireCellState.Burning
                || person.Health < HealthInDanger + experience * HealthPerLevel
                || person.Cell.Smoke > SmokeInDanger - experience * SmokePerLevel;
        }

        private double ExperienceOf(IReadOnlyList<string> unitIds) => unitIds.Average(id => _roster[id].Level);

        /// <summary>Steht ein Sicherheitstrupp vor dem Eingang?</summary>
        public bool HasSafetySquad => _tasks.Any(task => task.Kind == CrewTaskKind.StandBy && task.Phase == CrewTaskPhase.Working);

        /// <summary>Lässt einen Trupp den Lüfter vor den Eingang stellen. Er drückt den Rauch hinaus, facht offenes Feuer aber an.</summary>
        public void Ventilate(IEnumerable<string> unitIds)
        {
            if (!IsActive(unitIds) || RefuseAll(unitIds, !NeedsFan, RefusalReason.NoSmoke))
                return;

            List<string> ids = unitIds.ToList();
            StartPerSquad(CrewTaskKind.Ventilate, ids.Where(id => _roster[id].SquadId == _roster[ids[0]].SquadId), PlaceForFan);
        }

        /// <summary>Lässt Glutnester ablöschen. Droht der Einsturz, geschieht das von außen.</summary>
        public void MopUp(IEnumerable<string> unitIds)
        {
            if (!IsActive(unitIds)
                || RefuseAll(unitIds, Incident.Fire.IsBurning, RefusalReason.StillBurning)
                || RefuseAll(unitIds, !Incident.Fire.HasEmbers, RefusalReason.NoEmbers))
                return;

            if (GateToOpen != null)
                OpenGate(unitIds);
            else if (Incident.IsUnsafe || Incident.Scenario.HasGates)
                Join(AttackGoal.Outside, unitIds);
            else
                StartPerSquad(CrewTaskKind.MopUp, unitIds, Incident.Entrance);
        }

        /// <summary>Stellt an einer Unfallstelle den Brandschutz sicher, bevor sich Kraftstoff entzündet.</summary>
        public void Secure(IEnumerable<string> unitIds)
        {
            if (IsActive(unitIds) && !RefuseAll(unitIds, !Incident.HasFuelLeak, RefusalReason.NothingLeaking))
                StartPerSquad(CrewTaskKind.Secure, unitIds, new MapPoint(Incident.Area.East, Incident.Area.South - DistanceToSecure));
        }

        /// <summary>Befreit eine eingeklemmte Person mit dem Rettungsgerät eines Fahrzeugs.</summary>
        public void FreeTrapped(IEnumerable<string> unitIds)
        {
            if (IsActive(unitIds)
                && !RefuseAll(unitIds, !Incident.IsExplored, RefusalReason.NotExplored)
                && !RefuseAll(unitIds, !IsSomeoneTrapped, RefusalReason.NobodyTrapped)
                && !RefuseAll(unitIds, IsBurningAtCasualty, RefusalReason.BurningAtPerson))
                StartPerSquad(CrewTaskKind.FreeTrapped, unitIds, Incident.Entrance);
        }

        /// <summary>Sofortrettung bei akuter Lebensgefahr, ohne Sicherung und ohne Rücksicht auf weitere Verletzungen.</summary>
        public void FreeAtOnce(IEnumerable<string> unitIds)
        {
            List<string> crew = unitIds.ToList();
            FreeTrapped(crew);
            if (crew.Any(id => TaskOf(id)?.Kind == CrewTaskKind.FreeTrapped))
                Incident.TechnicalRescue.RescueAtOnce();
        }

        /// <summary>Lässt Streifen den Einsatzort absperren.</summary>
        public void CordonOff(IEnumerable<string> unitIds)
        {
            if (IsActive(unitIds) && !RefuseAll(unitIds, Incident.IsCordoned, RefusalReason.AlreadyCordoned))
                StartPerSquad(CrewTaskKind.CordonOff, unitIds, Incident.CordonPlace);
        }

        /// <summary>Verlegt eine Leitung vom Hydranten zum nächsten Löschfahrzeug oder baut sie wieder ab.</summary>
        public void ToggleHydrant(IEnumerable<string> unitIds, Hydrant hydrant)
        {
            List<string> free = Available(unitIds);
            if (free.Count > 0 && !Water.DisconnectHydrant(hydrant.Id))
                StartPerSquad(CrewTaskKind.ConnectHydrant, free, hydrant.Position, hydrant);
        }

        /// <summary>Holt die Person über die aufgebaute Drehleiter aus dem Fenster.</summary>
        public void RescueWithLadder(string vehicleId)
        {
            if (Incident.Phase != IncidentPhase.Active)
                _feedback.Refuse(vehicleId, RefusalReason.NoIncident);
            else if (!_traffic.VehicleOf(vehicleId).Type.HasLadder)
                _feedback.Refuse(vehicleId, RefusalReason.NoLadder);
            else if (!Incident.IsExplored)
                _feedback.Refuse(vehicleId, RefusalReason.NotExplored);
            else if (Incident.Casualty?.State != CasualtyState.Located)
                _feedback.Refuse(vehicleId, RefusalReason.NobodyMissing);
            else if (_ladders.StateOf(vehicleId) != LadderState.Raised)
                _feedback.Refuse(vehicleId, RefusalReason.LadderNotReady);
            else if (_crew.CrewOf(vehicleId).Count == 0)
                _feedback.Refuse(vehicleId, RefusalReason.NoCrew);
            else if (!LadderReachesCasualty(vehicleId))
                _feedback.Refuse(vehicleId, RefusalReason.PersonOutOfReach);
            else
            {
                Incident.Casualty.PickUp();
                _rescueLadder = vehicleId;
                _ladderSecondsLeft = SecondsForLadderRescue;
            }
        }

        /// <summary>
        /// Beendet die Aufträge der Einheiten für einen neuen Befehl. Trupps im Gebäude kommen erst heraus.
        /// </summary>
        /// <returns>Einheiten, die sofort frei sind.</returns>
        public List<string> Release(IEnumerable<string> unitIds)
        {
            foreach (string unitId in unitIds)
                _roster.DismissSquadOf(unitId);
            return ReleaseTasks(unitIds);
        }

        private List<string> ReleaseTasks(IEnumerable<string> unitIds)
        {
            var free = new List<string>();
            foreach (string unitId in unitIds)
            {
                CrewTask task = TaskOf(unitId);
                if (task?.IsInside == true)
                {
                    task.Owner.StartLeaving(task);
                    _feedback.Refuse(unitId, RefusalReason.UnitInside);
                    continue;
                }

                // Mit einer Person auf der Leiter lässt niemand los.
                if (RefuseIf(task?.IsWindowRescue == true && task.CarriesCasualty, unitId, RefusalReason.LadderBusy))
                    continue;

                if (task != null)
                {
                    _orders.Cancel(task.UnitIds);
                    task.Owner.Finish(task);
                }

                free.Add(unitId);
            }

            return free;
        }

        public void Tick(double seconds)
        {
            bool wasActive = Incident.Phase != IncidentPhase.Waiting;
            bool wasBurning = Incident.Fire.IsBurning;
            int spread = Incident.Surroundings.All.Count(exposure => exposure.State != ExposureState.Safe);
            bool hadEmbers = Incident.Fire.HasEmbers;
            int rekindled = Incident.Fire.Rekindled;
            int flashes = Incident.Fire.Flashes;
            int flashovers = Incident.Fire.Flashovers;
            bool wasLeaking = Incident.HasFuelLeak;
            bool wasUnsafe = Incident.IsCollapseImminent;
            bool hadCollapsed = Incident.Fire.HasCollapsed;
            int dead = Incident.Patients.Count(patient => patient.State == PatientState.Dead);
            bool couldFlash = Incident.CanFlash;
            bool hadOnlookers = Incident.HasOnlookers;
            bool wasLost = Incident.Casualty?.State == CasualtyState.Lost;
            Incident.Fire.IsVentilated = Fan != null;
            Incident.Tick(seconds);
            if (!wasActive && Incident.Phase == IncidentPhase.Active)
                Notify(IncidentNotice.Alarm);
            if (wasLeaking && !Incident.HasFuelLeak)
                Notify(IncidentNotice.FuelIgnited);
            if (Incident.Surroundings.All.Count(exposure => exposure.State != ExposureState.Safe) > spread)
                Notify(IncidentNotice.FireSpread);
            if (Incident.Fire.Rekindled > rekindled)
                Notify(IncidentNotice.Rekindled);
            if (Incident.Fire.Flashovers > flashovers)
                Notify(IncidentNotice.Flashover);
            if (!hadOnlookers && Incident.HasOnlookers)
                Notify(IncidentNotice.OnlookersInWay);
            if (!wasLost && Incident.Casualty?.State == CasualtyState.Lost)
                Notify(IncidentNotice.PersonLost);
            if (couldFlash && Incident.Fire.IsBurning)
                Notify(IncidentNotice.GasIgnited);
            if (Incident.Patients.Count(patient => patient.State == PatientState.Dead) > dead)
                Notify(IncidentNotice.PatientDied);
            if (!wasUnsafe && Incident.IsCollapseImminent)
                Notify(IncidentNotice.CollapseImminent);
            if (!hadCollapsed && Incident.Fire.HasCollapsed)
                Notify(IncidentNotice.RoofCollapsed);

            foreach (CrewTask task in _tasks.ToList())
                Advance(task, seconds);
            WatchTanks();
            BringHurtToSafety();
            AdvanceMonitors(seconds);
            AdvanceLadderAttacks(seconds);
            WatchCrewsInside();
            AdvanceAttacks(seconds);
            AdvanceLadderRescue(seconds);

            if (Incident.Fire.Flashes > flashes)
                Notify(IncidentNotice.SmokeIgnited);
            if (wasBurning && !Incident.Fire.IsBurning)
                Notify(IncidentNotice.FireOut);
            if (hadEmbers && !Incident.Fire.HasEmbers && !Incident.Fire.IsBurning)
                Notify(IncidentNotice.EmbersOut);
            EndRetreatAfterFire();
            if (!_tasks.Any(task => task.IsInside) && Incident.TryClose(LitersUsed))
            {
                AdvanceAttacks();
                Closed?.Invoke();
            }
        }

        internal bool HaveApparatus(IEnumerable<string> unitIds) => unitIds.All(id => _roster[id].HasBreathingApparatus);

        /// <summary>Darf der Trupp grundsätzlich hinein, sobald die Atemluft reicht?</summary>
        internal bool CouldEnter(IReadOnlyList<string> unitIds) =>
            NeedsDistributor && !Incident.IsUnsafe && !IsDefensive && unitIds.Count >= MinSquadSize && HaveApparatus(unitIds);

        internal bool HasEnoughAir(string unitId) => !_roster[unitId].HasBreathingApparatus || _roster.AirOf(unitId) >= MinAirToEnter;

        internal bool CanEnter(IReadOnlyList<string> unitIds) =>
            CouldEnter(unitIds) && Incident.IsExplored && unitIds.All(id => _roster.AirOf(id) >= MinAirToEnter);

        /// <summary>Im Rauch nur mit Atemschutz, sonst genügt ein vollzähliger Trupp.</summary>
        internal bool CanMopUp(IReadOnlyList<string> unitIds) =>
            !Incident.IsUnsafe && !Incident.Scenario.HasGates && unitIds.Count >= MinSquadSize
            && (IsAirClear || (HaveApparatus(unitIds) && unitIds.All(id => _roster.AirOf(id) >= MinAirToEnter)));

        /// <summary>
        /// Hinein geht ein Trupp nur, wenn draußen ein anderer mit Atemschutz als Sicherheitstrupp bleibt. Gibt es im
        /// Löschangriff nur einen solchen Trupp, geht er zur Not allein vor.
        /// </summary>
        internal bool LeavesSafetySquad(IReadOnlyList<string> unitIds, IEnumerable<IReadOnlyList<string>> squads)
        {
            List<IReadOnlyList<string>> others = squads.Where(squad => squad != unitIds && CouldEnter(squad)).ToList();
            return others.Count == 0 || others.Any(squad => !squad.Any(IsInside) && squad.All(id => _roster.AirOf(id) >= MinAirToEnter));
        }

        private bool IsAirClear => Incident.Fire.MaxSmoke <= ClearAir;

        internal string PumpForAttack => Distributor?.VehicleId ?? Water.NearestPump(Incident.Entrance);

        /// <summary>Nächster freier Hydrant am Löschfahrzeug, null wenn keiner reicht oder schon einer angeschlossen ist.</summary>
        internal Hydrant HydrantForAttack
        {
            get
            {
                string pump = PumpForAttack;
                if (pump == null || Water.Hydrants.ContainsKey(pump))
                    return null;

                return Hydrants.Where(hydrant => Water.Hydrants.Values.All(used => used.Id != hydrant.Id) && Water.ReachesHydrant(pump, hydrant))
                    .OrderBy(hydrant => _traffic.PoseOf(pump).Position.DistanceTo(hydrant.Position)).FirstOrDefault();
            }
        }

        internal bool IsQuickWaterReady => PumpForQuickAttack is { } pump && Water.LitersIn(pump) >= MinLitersToAttack;

        /// <summary>Kann ein weiterer Trupp sofort ein Strahlrohr übernehmen?</summary>
        internal bool IsWaterReady
        {
            get
            {
                string pump = PumpForAttack;
                return pump != null && Water.LitersIn(pump) >= MinLitersToAttack
                    && (!NeedsDistributor || (Distributor?.IsConnected == true && Distributor.Lines > _tasks.Count(task => task.UsesNozzle && !task.IsQuick)));
            }
        }

        /// <summary>Verlegte Leitungen am Verteiler, an denen noch kein Trupp hängt.</summary>
        internal int FreeLines => (Distributor?.Lines ?? 0) - _tasks.Count(task => task.UsesNozzle && !task.IsQuick);

        /// <summary>Beginnt die nächste Aufgabe eines Trupps im Löschangriff.</summary>
        /// <returns>null, wenn sie sich gerade nicht beginnen lässt.</returns>
        internal CrewTask Begin(CrewTaskKind kind, IReadOnlyList<string> unitIds, bool isQuick = false)
        {
            Hydrant hydrant = kind == CrewTaskKind.ConnectHydrant ? HydrantForAttack : null;
            MapPoint start = kind switch
            {
                CrewTaskKind.ConnectHydrant => hydrant.Position,
                CrewTaskKind.PlaceDistributor => PlaceForDistributor(PumpForAttack),
                CrewTaskKind.LayMainLine or CrewTaskKind.LayAttackLines => Distributor.Position,
                CrewTaskKind.AttackOutside => PlaceForAttackOutside(),
                CrewTaskKind.Shield => PlaceForShield(),
                CrewTaskKind.Ventilate => PlaceForFan,
                CrewTaskKind.StandBy => PlaceForSafetySquad,
                CrewTaskKind.OpenGate => PlaceAtGate,
                _ => Incident.Entrance
            };
            StartPerSquad(kind, unitIds, start, hydrant, isPartOfAttack: true, isQuick);
            return TaskOf(unitIds[0]);
        }

        internal void Dismiss(string squadId) => _roster.Dismiss(squadId);

        private void Join(AttackGoal goal, IEnumerable<string> unitIds)
        {
            List<string> free = Available(unitIds);
            var joining = new List<(string, IReadOnlyList<string>)>();
            int attackers = _tasks.Count(task => task.UsesNozzle && !task.IsQuick && _roster.AttackOf(task.SquadId)?.Goal is null or AttackGoal.Complete)
                + _roster.Attacks.Where(attack => attack.Owner == this && attack.Goal is AttackGoal.Inside or AttackGoal.Outside or AttackGoal.Shield).Sum(attack => attack.SquadIds.Count());
            foreach (var squad in free.GroupBy(id => _roster[id].SquadId))
            {
                List<string> members = squad.ToList();
                bool inside = goal == AttackGoal.Inside;
                if (RefuseByRole(CrewTaskKind.AttackOutside, members[0])
                    || (inside && RefuseIf(!HaveApparatus(members), members[0], RefusalReason.NoBreathingApparatus))
                    || (inside && RefuseIf(members.Count < MinSquadSize, members[0], RefusalReason.SquadIncomplete))
                    || (inside && RefuseIf(members.Any(id => _roster.AirOf(id) < MinAirToEnter), members[0], RefusalReason.AirLow))
                    || RefuseIf(PumpForAttack == null, members[0], RefusalReason.NoPumpNearby)
                    || (goal is AttackGoal.Inside or AttackGoal.Outside or AttackGoal.Shield && RefuseIf(attackers >= HoseDistributor.Outlets, members[0], RefusalReason.AllOutletsUsed)))
                    continue;

                attackers++;
                joining.Add((squad.Key, members));
            }

            if (joining.Count == 0)
                return;

            // Später eingetroffene Trupps verstärken den laufenden Löschangriff, die Aufgaben werden neu verteilt.
            if (goal == AttackGoal.Complete && CompleteAttack != null)
                joining.InsertRange(0, CompleteAttack.Squads.Where(squad => joining.All(other => other.Item1 != squad.SquadId)).ToList());

            _roster.Join(new FireAttack(this, goal, joining));
            AdvanceAttacks();
        }

        private void AdvanceAttacks(double seconds = 0)
        {
            foreach (FireAttack attack in _roster.Attacks.Where(attack => attack.Owner == this).ToList())
            {
                if (attack.IsOver)
                    attack.SquadIds.ToList().ForEach(_roster.Dismiss);
                else
                    attack.Tick(seconds);
            }
        }

        /// <summary>Zwischen Löschfahrzeug und Eingang, mit Abstand zur Fassade.</summary>
        private MapPoint PlaceForDistributor(string pump)
        {
            MapPoint entrance = Incident.Entrance;
            MapPoint from = _traffic.PoseOf(pump).Position;
            double distance = entrance.DistanceTo(from);
            if (from.Z >= entrance.Z || distance < 1)
                return new MapPoint(entrance.X, entrance.Z - DistributorDistance);

            double share = Math.Min(DistributorDistance / distance, 0.5);
            return new MapPoint(entrance.X + (from.X - entrance.X) * share, entrance.Z + (from.Z - entrance.Z) * share);
        }

        /// <summary>Schräg vor der Tür, damit die Trupps daneben vorbeikommen.</summary>
        private MapPoint PlaceForFan => new MapPoint(Incident.Entrance.X + FanBesideEntrance, Incident.Entrance.Z - DistanceToFan);

        private MapPoint PlaceForSafetySquad =>
            new MapPoint(Incident.Entrance.X - SafetyBesideEntrance, Incident.Entrance.Z - SafetyBeforeEntrance);

        private MapPoint PlaceForAttackOutside()
        {
            MapPoint side = Incident.SouthSideOf(CellFromOutside() ?? HottestCell());
            if (NeedsDistributor)
                return new MapPoint(side.X, side.Z - DistanceToBuilding);

            // Im Freien stellt sich jeder weitere Trupp daneben auf, damit sich niemand im Weg steht.
            int others = _tasks.Count(task => task.Kind == CrewTaskKind.AttackOutside);
            double offset = (others + 1) / 2 * (others % 2 == 0 ? -1 : 1) * SpaceBetweenNozzles;
            return new MapPoint(side.X + offset, side.Z - DistanceToVehicles);
        }

        private MapPoint RearOf(string vehicleId) =>
            _traffic.PoseOf(vehicleId).Local(-(_traffic.VehicleOf(vehicleId).Type.Length / 2 + DistanceBehindPump), 0);

        /// <summary>Teilt die Auswahl nach Trupps auf und prüft jeden Trupp für sich.</summary>
        private void StartPerSquad(
            CrewTaskKind kind, IEnumerable<string> unitIds, MapPoint start, Hydrant hydrant = null, bool isPartOfAttack = false,
            bool isQuick = false, Patient patient = null)
        {
            bool working = kind == CrewTaskKind.Work;
            // Zur Rettung nimmt der Trupp ein Rohr mit, wenn schon Wasser da ist.
            bool rescuing = kind is CrewTaskKind.RescueInside or CrewTaskKind.HelpSquad;
            bool takesLine = isPartOfAttack && (!rescuing || (Incident.Fire.IsBurning && IsWaterReady));
            bool mopping = kind == CrewTaskKind.MopUp;
            bool standingBy = kind == CrewTaskKind.StandBy;
            bool inside = kind == CrewTaskKind.AttackInside || kind == CrewTaskKind.RescueInside || kind == CrewTaskKind.HelpSquad || standingBy || (mopping && !IsAirClear);
            bool freeing = kind == CrewTaskKind.FreeTrapped;
            bool medical = kind is CrewTaskKind.Treat or CrewTaskKind.LoadPatient or CrewTaskKind.Triage;
            bool policing = kind == CrewTaskKind.CordonOff;
            bool leading = kind is CrewTaskKind.Lead or CrewTaskKind.SetUpCommandPost;
            bool loading = kind == CrewTaskKind.LoadPatient;
            bool needsPump = kind != CrewTaskKind.Explore && (!rescuing || takesLine) && !standingBy && !mopping && !freeing && !medical && !policing && !leading && !working && kind != CrewTaskKind.OpenGate;
            string supplier = isQuick && needsPump ? PumpForQuickAttack
                : isPartOfAttack && needsPump ? PumpForAttack
                : needsPump ? Water.NearestPump(start)
                : freeing ? Water.NearestRescueTools(start)
                : working ? NearestEquipment(start)
                : loading ? NearestAmbulance(start, unitIds.First()) : null;
            var starting = new List<CrewTask>();

            List<string> free = isPartOfAttack ? ReleaseTasks(unitIds) : Available(unitIds);
            foreach (var squad in free.GroupBy(id => _roster[id].SquadId).ToList())
            {
                List<string> members = squad.ToList();
                if (RefuseByRole(kind, members[0]))
                    continue;
                if (loading && RefuseIf(supplier == null, members[0], RefusalReason.NoAmbulanceNearby))
                    continue;
                if (inside && RefuseIf(members.Any(id => !_roster[id].HasBreathingApparatus), members[0], RefusalReason.NoBreathingApparatus))
                    continue;
                if ((inside || mopping || freeing) && RefuseIf(members.Count < MinSquadSize, members[0], RefusalReason.SquadIncomplete))
                    continue;
                if (inside && RefuseIf(members.Any(id => _roster.AirOf(id) < MinAirToEnter), members[0], RefusalReason.AirLow))
                    continue;
                if (needsPump && RefuseIf(supplier == null, members[0], RefusalReason.NoPumpNearby))
                    continue;
                if (working && RefuseIf(supplier == null, members[0], RefusalReason.NoEquipmentNearby))
                    continue;
                if (freeing && RefuseIf(supplier == null, members[0], RefusalReason.NoRescueToolsNearby))
                    continue;

                var task = new CrewTask(this, kind, squad.Key, members, supplier, hydrant) { Destination = start, TakesLine = takesLine, IsQuick = isQuick, Patient = patient };
                if (kind == CrewTaskKind.OpenGate)
                    task.Cell = GateToOpen;
                AddStops(task);
                starting.Add(task);
            }

            if (starting.Count == 0)
                return;

            MapPoint first = starting[0].Stops.Count > 0 ? starting[0].Stops.Peek().Place : start;
            _orders.Move(starting.SelectMany(task => task.UnitIds).ToList(), first);
            foreach (CrewTask task in starting)
            {
                if (task.Stops.Count == 0)
                    SendSecondApart(task);
                if (task.Kind == CrewTaskKind.RescueInside && isPartOfAttack && !takesLine && Incident.Fire.IsBurning)
                    Notify(IncidentNotice.RescueWithoutLine, task.SquadId);
                _tasks.Add(task);
                _roster.Add(task);
                if (task.UsesNozzle)
                    Water.ConnectNozzle(task.SupplierId);
            }
        }

        private void AddStops(CrewTask task)
        {
            task.PlaceOfSecond = PlaceOfSecondFor(task);
            if (ToolFor(task) is { } tool)
                FetchTool(task, tool);
            else if (task.Kind == CrewTaskKind.LayMainLine && _isMainLineAtDistributor)
                task.HasEquipment = true;
            // Jeder im Trupp trägt die Schläuche für ein Rohr, nach zwei Leitungen holt der Trupp neue.
            else if (task.Kind is CrewTaskKind.ConnectHydrant or CrewTaskKind.PlaceDistributor or CrewTaskKind.LayMainLine or CrewTaskKind.Work
                || (task.Kind == CrewTaskKind.LayAttackLines && Distributor.Lines % task.UnitIds.Count == 0))
                task.Stops.Enqueue((RearOf(task.SupplierId), SecondsToEquip));
            else if (task.IsQuick && task.UsesNozzle)
                task.Stops.Enqueue((RearOf(task.SupplierId), SecondsToTakeLine));
            else if (task.UsesNozzle && Distributor != null)
                task.Stops.Enqueue((Distributor.Position, SecondsToTakeLine));
            if (task.Kind == CrewTaskKind.Ventilate)
                PlanExhaust(task);
        }

        /// <summary>
        /// Im Trupp hat jeder seine Aufgabe: Bei der Erkundung sieht der erste am Eingang nach und der zweite an der Hausecke.
        /// Bei den Leitungen für die Rohre kuppelt der erste am Verteiler, der zweite legt sie zum Eingang hin aus.
        /// </summary>
        private MapPoint? PlaceOfSecondFor(CrewTask task)
        {
            if (task.UnitIds.Count < MinSquadSize || !Incident.Scenario.HasInterior)
                return null;

            MapPoint entrance = Incident.Entrance;
            if (task.Kind == CrewTaskKind.Explore)
            {
                double side = entrance.X - Incident.Area.West > Incident.Area.East - entrance.X ? -1 : 1;
                return new MapPoint(entrance.X + side * SecondLooksAside, entrance.Z - SecondLooksFrom);
            }

            if (task.Kind != CrewTaskKind.LayAttackLines)
                return null;
            double distance = Math.Max(1, task.Destination.DistanceTo(entrance));
            double share = Math.Min(LengthOfLaidLine, distance / 2) / distance;
            return new MapPoint(task.Destination.X + (entrance.X - task.Destination.X) * share, task.Destination.Z + (entrance.Z - task.Destination.Z) * share);
        }

        private void SendSecondApart(CrewTask task)
        {
            if (task.PlaceOfSecond is { } place)
                _orders.Move(new[] { task.UnitIds[1] }, place);
        }

        private void Advance(CrewTask task, double seconds)
        {
            bool wasWorking = task.Phase == CrewTaskPhase.Working;
            double effort = task.GainsFromLead ? seconds * CommandPace : seconds;
            task.IsSpraying = false;
            task.IsWithoutWater = false;
            switch (task.Phase)
            {
                case CrewTaskPhase.Approaching:
                    Approach(task);
                    break;
                case CrewTaskPhase.Equipping:
                    if (Countdown(task, effort))
                        GoOn(task);
                    break;
                case CrewTaskPhase.Entering:
                    if (Countdown(task, seconds * PaceInSmoke(task)))
                        StartWorking(task);
                    break;
                case CrewTaskPhase.Working:
                    Work(task, effort);
                    break;
                case CrewTaskPhase.Leaving:
                    if (Countdown(task, seconds * PaceInSmoke(task) * PaceOfRetreat(task)))
                        StepOutside(task);
                    break;
            }

            WatchForWater(task, seconds);
            if (task.IsInside)
                WatchForDanger(task, wasWorking);
        }

        private void Approach(CrewTask task)
        {
            List<MoveOrder> orders = task.UnitIds.Select(_orders.LatestOrderOf).ToList();
            bool failed = orders.Any(order => order.Status == OrderStatus.Failed || order.Status == OrderStatus.Cancelled);
            if (failed && task.IsFetching && GetsAroundObstacle(task))
                return;
            // Ist der eigene Platz des zweiten versperrt, bleibt er beim ersten.
            if (failed && task.PlaceOfSecond != null && task.Stops.Count == 0)
            {
                task.PlaceOfSecond = null;
                _orders.Move(task.UnitIds, task.Destination);
                return;
            }

            if (failed && !task.CarriesStretcher)
            {
                _orders.Cancel(task.UnitIds);
                task.HasFailed = true;
                _leaderCannotExplore |= task.Kind == CrewTaskKind.Explore && _roster[task.UnitIds[0]].IsLeader;
                Finish(task);
            }
            else if (task.Stops.Count > 0 && orders.All(order => order.Status == OrderStatus.Completed))
            {
                task.Phase = CrewTaskPhase.Equipping;
                task.SecondsLeft = task.Stops.Peek().Seconds;
            }
            else if (failed || orders.All(order => order.Status == OrderStatus.Completed))
            {
                if (task.LeadsInside)
                    StepInside(task);
                else
                    StartWorking(task);
            }
        }

        /// <summary>Weiter zum nächsten Zwischenhalt oder zum Ziel.</summary>
        private void GoOn(CrewTask task)
        {
            task.Stops.Dequeue();
            bool hasTool = !task.IsFetching || TakeTool(task);
            if (task.ExhaustCell != null && task.Stops.Count == 0)
                Incident.Fire.OpenWindows(task.ExhaustCell);
            task.HasEquipment = hasTool;
            task.Phase = CrewTaskPhase.Approaching;
            if (task.Stops.Count > 0)
                _orders.Move(task.UnitIds, task.Stops.Peek().Place);
            else if (task.Kind is CrewTaskKind.AttackOutside or CrewTaskKind.Shield)
                _orders.Move(task.UnitIds, task.Destination, task.Cell == null ? Incident.Area.Center : Incident.SouthSideOf(task.Cell));
            else
                _orders.Move(task.UnitIds, task.Destination);
            if (task.Stops.Count == 0)
                SendSecondApart(task);
        }

        private void StepInside(CrewTask task)
        {
            FireCell cell = NextCellInside(task);
            if (cell == null)
            {
                Finish(task);
                return;
            }

            foreach (string unitId in task.UnitIds)
                _placement.Hide(unitId);
            task.Phase = CrewTaskPhase.Entering;
            task.AirAtEntry = task.UnitIds.Min(_roster.AirOf);
            task.SecondsLeft = task.SecondsOnWay = SecondsToReach(cell);
            task.CameFrom = null;
            task.Cell = cell;
        }

        private void StartWorking(CrewTask task)
        {
            task.Phase = CrewTaskPhase.Working;
            if (task.IsInside)
                MeasureWayIn(task);
            if (task.UsesNozzle && task.IsInside && Incident.Fire.Floors > 1)
                Incident.Fire.HangSmokeCurtain(task.Cell);
            if (task.IsInside)
                Incident.Fire.OpenDoor(task.Cell);
            task.SecondsAtDoor = 0;
            task.IsAtDoor = task.IsInside;
            switch (task.Kind)
            {
                case CrewTaskKind.Explore:
                    task.SecondsLeft = SecondsToExplore;
                    break;
                case CrewTaskKind.ConnectHydrant:
                    // Je weiter der Hydrant, desto mehr Schläuche sind zu kuppeln.
                    double line = task.SupplierId == null ? 0 : DistanceTo(task.SupplierId, task.Hydrant.Position);
                    task.SecondsLeft = SecondsAtHydrant + Math.Max(0, line - WaterSupply.MaxHoseLength) * SecondsPerMeterOfLongLine;
                    break;
                case CrewTaskKind.PlaceDistributor:
                    task.SecondsLeft = SecondsToPlaceDistributor;
                    break;
                case CrewTaskKind.LayMainLine:
                    task.SecondsLeft = SecondsToLayMainLine;
                    break;
                case CrewTaskKind.LayAttackLines:
                    task.SecondsLeft = SecondsPerAttackLine;
                    break;
                case CrewTaskKind.RescueInside:
                    task.SecondsLeft = SecondsToPickUp;
                    break;
                case CrewTaskKind.HelpSquad:
                    task.SecondsLeft = SecondsToHelpSquad;
                    break;
                case CrewTaskKind.Ventilate:
                    task.SecondsLeft = SecondsToStartFan;
                    break;
                case CrewTaskKind.Secure:
                    task.SecondsLeft = SecondsToSecure;
                    break;
                case CrewTaskKind.Triage:
                    task.SecondsLeft = SecondsToAssess;
                    break;
                case CrewTaskKind.LoadPatient:
                    task.SecondsLeft = task.CarriesStretcher ? SecondsToLoad : SecondsToLift;
                    break;
                case CrewTaskKind.OpenGate:
                    task.SecondsLeft = SecondsToOpenGate;
                    break;
                case CrewTaskKind.CordonOff:
                    task.SecondsLeft = SecondsToCordonOff;
                    break;
                case CrewTaskKind.RescueByLadder:
                case CrewTaskKind.RescueByCushion:
                    BeginStage(task, WindowRescueStage.SettingUp);
                    break;
                case CrewTaskKind.SetUpCommandPost:
                    task.SecondsLeft = SecondsToSetUpPost;
                    break;
                case CrewTaskKind.StandBy:
                    Notify(IncidentNotice.SafetySquadReady, task.SquadId);
                    break;
            }
        }

        private void Work(CrewTask task, double seconds)
        {
            switch (task.Kind)
            {
                case CrewTaskKind.Explore:
                    if (Countdown(task, seconds))
                        CompleteExploration(task);
                    break;
                case CrewTaskKind.ConnectHydrant:
                    if (Countdown(task, seconds))
                        CompleteHydrant(task);
                    break;
                case CrewTaskKind.PlaceDistributor:
                    if (Countdown(task, seconds))
                        CompleteDistributor(task);
                    break;
                case CrewTaskKind.LayMainLine:
                case CrewTaskKind.LayAttackLines:
                    if (Countdown(task, seconds))
                        CompleteLine(task);
                    break;
                case CrewTaskKind.AttackOutside:
                    AttackFromOutside(task, seconds);
                    break;
                case CrewTaskKind.Shield:
                    ShieldNeighbours(task, seconds);
                    break;
                case CrewTaskKind.RescueByLadder:
                case CrewTaskKind.RescueByCushion:
                    RescueThroughWindow(task, seconds);
                    break;
                case CrewTaskKind.SetUpCommandPost:
                    if (Countdown(task, seconds))
                        CompleteCommandPost(task);
                    break;
                case CrewTaskKind.Lead:
                    if (Incident.Phase != IncidentPhase.Active)
                        Finish(task);
                    break;
                case CrewTaskKind.StandBy:
                    if (!IsSafetySquadNeeded)
                        Finish(task);
                    break;
                case CrewTaskKind.Ventilate:
                    if (Countdown(task, seconds))
                        CompleteFan(task);
                    break;
                case CrewTaskKind.AttackInside:
                case CrewTaskKind.MopUp:
                    AttackFromInside(task, seconds);
                    break;
                case CrewTaskKind.HelpSquad:
                    HelpOut(task, seconds);
                    break;
                case CrewTaskKind.RescueInside:
                    PickUpCasualty(task, seconds);
                    break;
                case CrewTaskKind.Secure:
                    if (!Incident.HasFuelLeak)
                        Finish(task);
                    else if (Countdown(task, seconds * Incident.WorkPace))
                        CompleteSecuring(task);
                    break;
                case CrewTaskKind.Treat:
                    TreatPatient(task, seconds);
                    break;
                case CrewTaskKind.Triage:
                    AssessPatients(task, seconds);
                    break;
                case CrewTaskKind.LoadPatient:
                    LoadPatient(task, seconds);
                    break;
                case CrewTaskKind.Work:
                    AdvanceWork(task, seconds);
                    break;
                case CrewTaskKind.FreeTrapped:
                    FreeCasualty(task, seconds * Incident.WorkPace * (HasHeavyTools(task.SupplierId) && Incident.TechnicalRescue.Stage == RescueStage.Free ? PaceWithHeavyTools : 1));
                    break;
                case CrewTaskKind.OpenGate:
                    if (Countdown(task, seconds * PaceAtGate(task)))
                        CompleteGate(task);
                    break;
                case CrewTaskKind.CordonOff:
                    if (Countdown(task, seconds))
                        CompleteCordon(task);
                    break;
            }
        }

        private double DistanceTo(string vehicleId, MapPoint point) => _traffic.PoseOf(vehicleId).Position.DistanceTo(point);

        private void CompleteExploration(CrewTask task)
        {
            bool isNew = !Incident.IsExplored;
            Explore();
            Finish(task);
            if (isNew && Incident.Casualty == null)
                Notify(IncidentNotice.NobodyInDanger);
            else if (isNew && Incident.Casualty.State == CasualtyState.Located)
                Notify(IncidentNotice.PersonLocated);
        }

        private bool HasHeavyTools(string vehicleId) => _traffic.VehicleOf(vehicleId).Type.HasHeavyRescueTools;

        private void CompleteCordon(CrewTask task)
        {
            bool isNew = !Incident.IsCordoned;
            Incident.CordonOff();
            Finish(task);
            if (isNew)
                Notify(IncidentNotice.SceneCordoned, task.SquadId);
        }

        private void CompleteSecuring(CrewTask task)
        {
            Incident.Secure();
            Finish(task);
            Notify(IncidentNotice.SiteSecured, task.SquadId);
        }

        private void FreeCasualty(CrewTask task, double seconds)
        {
            if (!IsSomeoneTrapped)
            {
                Finish(task);
            }
            else if (IsBurningAtCasualty)
            {
                Incident.EmergencyRetreats++;
                Finish(task);
                Notify(IncidentNotice.RetreatHeat, task.SquadId);
            }
            else if (WaitsForFireProtection)
            {
                // Schneidgerät schlägt Funken, vorher muss der Kraftstoff gebunden sein.
                if (!_warnedOfFuel)
                    Notify(IncidentNotice.FireProtectionMissing, task.SquadId);
                _warnedOfFuel = true;
            }
            else if (Incident.TechnicalRescue.Work(seconds))
            {
                CompleteStage(task);
            }
        }

        /// <summary>Außer bei akuter Lebensgefahr beginnt die Befreiung erst, wenn der Brandschutz steht.</summary>
        public bool WaitsForFireProtection => Incident.HasFuelLeak && Incident.TechnicalRescue is { Stage: RescueStage.Free, IsImmediate: false };

        private void CompleteStage(CrewTask task)
        {
            switch (Incident.TechnicalRescue.Stage)
            {
                case RescueStage.Access:
                    Notify(IncidentNotice.VehicleStabilised, task.SquadId);
                    break;
                case RescueStage.Free:
                    Incident.Casualty.IsCaredFor = true;
                    Notify(IncidentNotice.PersonReached, task.SquadId);
                    break;
                case RescueStage.Done:
                    if (Incident.TechnicalRescue.IsImmediate)
                        Incident.Casualty.Hurt(InjuryFromImmediateRescue);
                    Incident.Casualty.PickUp();
                    foreach (CrewTask helper in _tasks.Where(other => other.Kind == CrewTaskKind.FreeTrapped).ToList())
                        Finish(helper);
                    CompleteRescue(task.SquadId);
                    break;
            }
        }

        private void CompleteHydrant(CrewTask task)
        {
            Finish(task);
            // Das Fahrzeug kann inzwischen weggefahren sein.
            string pump = Water.ReachesHydrant(task.SupplierId, task.Hydrant) ? task.SupplierId : Water.NearestPump(task.Hydrant.Position);
            if (pump == null)
            {
                _feedback.Refuse(task.UnitIds[0], RefusalReason.NoPumpNearby);
                return;
            }

            Water.ConnectHydrant(pump, task.Hydrant);
            Notify(IncidentNotice.HydrantConnected, pump);
        }

        private void CompleteFan(CrewTask task)
        {
            Finish(task);
            _fan = (task.SupplierId, task.Destination);
            if (Fan != null)
                Notify(IncidentNotice.FanRunning, task.SquadId);
            if (Fan != null && Incident.Fire.IsBurning && !_tasks.Any(other => other.Kind == CrewTaskKind.AttackInside && other.IsInside))
                Notify(IncidentNotice.FanFeedsFire);
        }

        private void CompleteDistributor(CrewTask task)
        {
            Finish(task);
            if (!Water.Reaches(task.SupplierId, task.Destination))
            {
                task.HasFailed = true;
                _feedback.Refuse(task.UnitIds[0], RefusalReason.NoPumpNearby);
                return;
            }

            _distributor = Water.PlaceDistributor(task.SupplierId, task.Destination);
            // Der zweite hat die Leitung vom Fahrzeug gleich mitgezogen, sie muss nur noch gekuppelt werden.
            _isMainLineAtDistributor = task.UnitIds.Count > 1;
            Notify(IncidentNotice.DistributorPlaced, task.SquadId);
        }

        private void CompleteLine(CrewTask task)
        {
            Finish(task);
            HoseDistributor distributor = Distributor;
            if (distributor == null)
                return;

            if (task.Kind == CrewTaskKind.LayMainLine)
            {
                distributor.IsConnected = true;
                _isMainLineAtDistributor = false;
                Notify(IncidentNotice.MainLineLaid, task.SquadId);
            }
            else
            {
                distributor.Lines++;
                Notify(IncidentNotice.AttackLinesLaid, task.SquadId);
            }
        }

        /// <summary>
        /// Nie von außen in einen Raum spritzen, in dem ein eigener Trupp steht: Dampf und Hitze würden ihm
        /// entgegenschlagen. Das Rohr schützt dann andere brennende Räume oder bleibt zu.
        /// </summary>
        private void AttackFromOutside(CrewTask task, double seconds)
        {
            FireCell cell = TargetFromOutside(task.Cell, _tasks.Where(other => other != task && other.Kind == CrewTaskKind.AttackOutside).Select(other => other.Cell).ToList());
            if (cell != null)
            {
                task.Cell = cell;
                task.Exposure = null;
                task.HoldsWater = false;
                Spray(task, seconds, Incident.Scenario.HasInterior ? OutsideEffect : OutsideEffectOnVehicles);
                return;
            }

            // Am Brandobjekt ist nichts mehr zu tun, daneben schon.
            if (ThreatenedExposure(task.Exposure) is { IsBurning: true } exposure)
            {
                task.Exposure = exposure;
                task.HoldsWater = false;
                Spray(task, seconds, OutsideEffectOnVehicles);
                return;
            }

            if (HottestCell() == null || _roster.AttackOf(task.SquadId)?.Goal == AttackGoal.Complete)
            {
                Finish(task);
                return;
            }

            if (!task.HoldsWater)
                Notify(IncidentNotice.OutsideWaterHeld, task.SquadId);
            task.HoldsWater = true;
        }

        /// <summary>
        /// Niemand geht in einen Raum, in dem der Rauch noch zünden kann. Der Trupp bleibt an der Tür und kühlt mit
        /// Sprühstößen. Reicht das nicht, löscht er von dort, bis der Raum zu betreten ist.
        /// </summary>
        /// <returns>true, solange der Trupp an der Tür zu tun hat oder umkehrt.</returns>
        private bool HoldAtDoor(CrewTask task, double seconds)
        {
            FireCell cell = task.Cell;
            task.IsCaught = !task.IsAtDoor && cell.IsFlashing;
            if (!task.IsAtDoor && (cell.Temperature > SmokeTooHotToStay || cell.IsFlashing))
            {
                task.IsAtDoor = true;
                task.SecondsAtDoor = 0;
            }

            if (task.IsAtDoor && cell.Temperature <= SafeSmokeTemperature && !cell.IsFlashing)
                task.IsAtDoor = false;
            if (!task.IsAtDoor)
                return false;

            bool burns = cell.State == FireCellState.Burning;
            if (task.UsesNozzle)
            {
                if (burns && task.SecondsAtDoor >= SecondsOfPulses)
                    Spray(task, seconds, EffectFromDoor);
                else
                    Spray(task, seconds, 1, NozzleUse.SmokeCooling);
            }
            else if (burns)
            {
                // Ohne Rohr ist gegen das Feuer nichts auszurichten.
                Incident.EmergencyRetreats++;
                StartLeaving(task);
                Notify(IncidentNotice.RetreatHeat, task.SquadId);
            }

            task.SecondsAtDoor += seconds;
            return true;
        }

        private void AttackFromInside(CrewTask task, double seconds)
        {
            if (HoldAtDoor(task, seconds))
                return;

            if (task.Cell.State == FireCellState.Burning && task.UsesNozzle)
            {
                Spray(task, seconds, 1);
                return;
            }

            // Brennt anderswo noch etwas, um das sich drinnen niemand kümmert, geht das vor. Sonst löscht der Trupp diese
            // Einheit ganz ab, bevor er zur nächsten geht, solange die Luft gut reicht.
            if (task.Cell.Embers > 0 && !BurningCells().Any(cell => !IsAttackedInside(cell, task)))
            {
                if (task.UnitIds.Any(id => _roster.AirOf(id) < AirToMopUp))
                {
                    StartLeaving(task);
                    return;
                }

                Incident.Fire.Cool(task.Cell, seconds * PaceInSmoke(task) / SecondsToMopUp);
                return;
            }

            FireCell next = NextCellInside(task);
            if (next == null)
            {
                StartLeaving(task);
                return;
            }

            task.SecondsLeft = task.SecondsOnWay = Math.Abs(next.Floor - task.Cell.Floor) * SecondsPerFloor
                + Math.Abs(next.Column - task.Cell.Column) * SecondsPerColumn;
            task.CameFrom = task.Cell;
            task.Cell = next;
            task.Phase = CrewTaskPhase.Entering;
        }

        private void PickUpCasualty(CrewTask task, double seconds)
        {
            if (Incident.Casualty?.State != CasualtyState.Located)
            {
                StartLeaving(task);
                return;
            }

            if (HoldAtDoor(task, seconds))
                return;
            if (task.UsesNozzle && task.Cell.State == FireCellState.Burning)
                Spray(task, seconds, 1);
            if (!Countdown(task, seconds))
                return;

            Incident.Casualty.PickUp();
            task.CarriesCasualty = true;
            StartLeaving(task);
        }

        private void Spray(CrewTask task, double seconds, double effect, NozzleUse use = NozzleUse.Seat)
        {
            double open = use == NozzleUse.SmokeCooling ? ShareOfPulse : 1;
            double liters = Water.Deliver(task.SupplierId, (task.IsQuick ? QuickLitersPerSecond : NozzleLitersPerSecond) * seconds * open);
            LitersUsed += liters;
            task.IsSpraying = liters > 0;
            task.IsWithoutWater = !task.IsSpraying && Water.IsDry(task.SupplierId);
            task.NozzleUse = use;
            if (task.Exposure != null)
                task.Exposure.ApplyWater(liters * effect);
            else if (task.Kind == CrewTaskKind.Shield)
                Incident.Fire.Protect(task.Cell, liters * effect);
            else if (use == NozzleUse.SmokeCooling)
                Incident.Fire.CoolSmoke(task.Cell, liters);
            else
                Incident.Fire.ApplyWater(task.Cell, liters * effect, throughWindow: task.Kind == CrewTaskKind.AttackOutside);
            if (task.IsSpraying)
            {
                task.ReportedEmptyTank &= Water.LitersIn(task.SupplierId) < NozzleLitersPerSecond;
            }
            else if (task.IsWithoutWater && !task.ReportedEmptyTank)
            {
                // Hängen mehrere Rohre am selben Tank, genügt eine Meldung.
                if (!_tasks.Any(other => other.SupplierId == task.SupplierId && other.ReportedEmptyTank))
                    Notify(IncidentNotice.TankEmpty, task.SupplierId);
                task.ReportedEmptyTank = true;
            }
        }

        private void StartLeaving(CrewTask task)
        {
            if (task.Phase == CrewTaskPhase.Leaving)
                return;

            // Wer umkehrt, bevor er oben ist, hat nur den bisherigen Weg vor sich.
            double done = task.Phase == CrewTaskPhase.Entering && task.CameFrom == null ? task.SecondsOnWay - task.SecondsLeft : double.MaxValue;
            task.Phase = CrewTaskPhase.Leaving;
            task.SecondsOnWay = SecondsToReach(task.Cell);
            task.SecondsLeft = Math.Min(task.SecondsOnWay, done);
        }

        private void StepOutside(CrewTask task)
        {
            IReadOnlyList<MapPoint> places = Formation.Around(Incident.Entrance, task.UnitIds.Count);
            for (int i = 0; i < task.UnitIds.Count; i++)
                _placement.Show(task.UnitIds[i], places[i]);
            Finish(task);
            if (task.CarriesCasualty)
                CompleteRescue(task.SquadId);
        }

        private void Finish(CrewTask task)
        {
            if (task.UsesNozzle)
                Water.DisconnectNozzle(task.SupplierId);
            task.IsSpraying = false;
            task.Phase = CrewTaskPhase.Finished;
            _tasks.Remove(task);
            _roster.Remove(task);
        }

        private void AdvanceLadderRescue(double seconds)
        {
            if (_rescueLadder == null)
                return;

            _ladderSecondsLeft -= seconds;
            if (_ladderSecondsLeft > 0)
                return;

            string vehicleId = _rescueLadder;
            _rescueLadder = null;
            CompleteRescue(vehicleId);
        }

        private void CompleteRescue(string rescuerId)
        {
            Incident.Casualty.BringToSafety();
            Notify(IncidentNotice.PersonRescued, rescuerId);
        }

        private FireCell NextCellInside(CrewTask task)
        {
            if (task.Kind == CrewTaskKind.HelpSquad)
                return SquadInTrouble?.Cell;
            if (task.Kind == CrewTaskKind.RescueInside)
                return Incident.Casualty?.State == CasualtyState.Located ? Incident.Casualty.Cell : null;

            bool IsTaken(FireCell cell) => _tasks.Any(other => other != task && other.IsInside && other.Cell == cell);
            FireCell glowing = Incident.Fire.Cells.Where(cell => cell.Embers > 0)
                .OrderBy(IsTaken).ThenBy(cell => cell.Floor).ThenByDescending(cell => cell.SecondsSmouldering).FirstOrDefault();
            if (!Incident.Fire.IsBurning)
                return glowing;
            // Ohne Strahlrohr geht es nicht ins Feuer.
            if (!task.UsesNozzle)
                return null;

            // Sind alle Flammen in Arbeit, löscht der Trupp schon einmal ab, was hinter den anderen noch glimmt.
            if (glowing != null && !IsTaken(glowing) && BurningCells().All(cell => IsAttackedInside(cell, task)))
                return glowing;

            // Jeder Trupp nimmt sich eine eigene Einheit vor, von unten nach oben, damit der Rückweg frei bleibt.
            return BurningCells().OrderBy(cell => IsAttackedInside(cell, task)).ThenBy(cell => cell.Floor).ThenByDescending(cell => cell.Intensity).FirstOrDefault();
        }

        /// <summary>Löscht dort schon ein anderer Trupp von innen, oder ist er dorthin unterwegs?</summary>
        private bool IsAttackedInside(FireCell cell, CrewTask except) => _tasks.Any(other => other != except && other.Kind == CrewTaskKind.AttackInside
            && other.IsInside && other.Phase != CrewTaskPhase.Leaving && other.Cell == cell);

        private bool IsSomeoneTrapped => Incident.Casualty?.IsTrapped == true && Incident.Casualty.State == CasualtyState.Located;

        private bool IsBurningAtCasualty => Incident.Casualty?.Cell.State == FireCellState.Burning;

        /// <summary>Heißester Raum ohne eigenen Trupp darin, null wenn es keinen gibt.</summary>
        internal FireCell CellFromOutside()
        {
            // Hinter einem verschlossenen Tor lässt sich nur kühlen, offene Brandstellen gehen vor.
            FireCell hottest = BurningCells().Where(cell => !_tasks.Any(task => task.IsInside && task.Phase != CrewTaskPhase.Leaving && task.Cell == cell))
                .OrderBy(cell => cell.HasLockedGate).ThenByDescending(cell => cell.Intensity).FirstOrDefault();
            return hottest ?? (Incident.Fire.IsBurning ? null : HottestCell());
        }

        /// <summary>
        /// Ein Rohr bleibt an seinem Raum, bis er aus ist. Danach nimmt es einen, an dem noch niemand löscht. Wechselte es ständig
        /// zum heißesten, gingen alle Räume erst ganz am Ende aus, und die Glut flammte vorher wieder auf.
        /// </summary>
        /// <param name="current">Bisheriges Ziel oder null.</param>
        /// <param name="taken">Räume, auf die schon andere Rohre halten.</param>
        internal FireCell TargetFromOutside(FireCell current, IReadOnlyCollection<FireCell> taken)
        {
            bool IsFree(FireCell cell) => !cell.HasLockedGate && !_tasks.Any(task => task.IsInside && task.Phase != CrewTaskPhase.Leaving && task.Cell == cell);

            List<FireCell> open = BurningCells().Where(IsFree).ToList();
            if (open.Count == 0 && !Incident.Fire.IsBurning && MustCoolFromOutside)
                open = Incident.Fire.Cells.Where(cell => cell.Embers > 0 && IsFree(cell)).ToList();
            if (open.Count == 0)
                return CellFromOutside();
            if (open.Contains(current))
                return current;
            // Bei Glut zuerst dorthin, wo sie am längsten schwelt und deshalb am ehesten wieder aufflammt.
            return open.OrderBy(taken.Contains).ThenByDescending(cell => cell.Intensity).ThenByDescending(cell => cell.SecondsSmouldering).First();
        }

        /// <summary>Solange jemand hineingehen könnte oder drinnen ist, steht der Sicherheitstrupp bereit.</summary>
        internal bool IsSafetySquadNeeded => !Incident.Fire.HasCollapsed
            && (_tasks.Any(task => task.IsInside || task.LeadsInside) || (Incident.Fire.IsBurning && !Incident.IsUnsafe && !IsDefensive));

        private FireCell HottestCell() => BurningCells().OrderByDescending(cell => cell.Intensity).FirstOrDefault()
            ?? (MustCoolFromOutside ? Incident.Fire.Cells.Where(cell => cell.Embers > 0 && !cell.HasLockedGate).OrderByDescending(cell => cell.Embers).FirstOrDefault() : null);

        private double PaceInSmoke(CrewTask task) =>
            1 - Math.Max(0, SlowdownInSmoke - ExperienceOf(task.UnitIds) * SlowdownPerLevel) * task.Cell.Smoke;

        private IEnumerable<FireCell> BurningCells() => Incident.Fire.Cells.Where(cell => cell.State == FireCellState.Burning);

        private double SecondsToReach(FireCell cell)
        {
            double columnsFromStairs = Math.Abs(cell.Column - (Incident.Fire.Columns - 1) / 2.0);
            return SecondsPerFloor * (cell.Floor + 1) + SecondsPerColumn * columnsFromStairs;
        }

        /// <summary>Die Leiter reicht nur an den Giebel, vor dem sie steht.</summary>
        private bool LadderReachesCasualty(string vehicleId)
        {
            MapPoint target = _ladders.TargetOf(vehicleId);
            MapArea area = Incident.Area;
            double columnWidth = area.Width / Incident.Fire.Columns;
            double west = area.West + Incident.Casualty.Cell.Column * columnWidth;
            return Incident.Scenario.HasInterior && target.Z >= area.South && target.Z <= area.North
                && target.X >= west && target.X <= west + columnWidth;
        }

        private static bool Countdown(CrewTask task, double seconds)
        {
            task.SecondsLeft -= seconds;
            return task.SecondsLeft <= 0;
        }

        private List<string> Available(IEnumerable<string> unitIds)
        {
            return Release(unitIds.Where(id => !RefuseIf(_crew.VehicleOf(id) != null, id, RefusalReason.UnitAboard)).ToList());
        }

        private bool IsActive(IEnumerable<string> unitIds)
        {
            return !RefuseAll(unitIds, Incident.Phase != IncidentPhase.Active, RefusalReason.NoIncident);
        }

        private bool RefuseAll(IEnumerable<string> unitIds, bool condition, RefusalReason reason)
        {
            return RefuseIf(condition, unitIds.FirstOrDefault(), reason);
        }

        private bool RefuseIf(bool condition, string id, RefusalReason reason)
        {
            if (condition && id != null)
                _feedback.Refuse(id, reason);
            return condition;
        }

        private void Notify(IncidentNotice notice, string id = null) => Notified?.Invoke(notice, id);
    }
}
