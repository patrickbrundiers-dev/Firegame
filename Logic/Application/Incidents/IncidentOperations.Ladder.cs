using System;
using System.Collections.Generic;
using System.Linq;
using FireCommand.Application.Vehicles;
using FireCommand.Domain.Fire;
using FireCommand.Domain.Incidents;
using FireCommand.Domain.World;

namespace FireCommand.Application.Incidents
{
    public enum LadderAttackStage
    {
        /// <summary>Die Drehleiter fährt noch an oder ihre Besatzung steigt gerade auf.</summary>
        GettingReady,
        /// <summary>Die Leiter fährt aus oder schwenkt zum nächsten Fenster.</summary>
        Moving,
        /// <summary>In Reichweite steht kein Löschfahrzeug, das Wasser liefern könnte.</summary>
        WaitingForPump,
        /// <summary>Die Leitung vom Löschfahrzeug zum Korb wird verlegt.</summary>
        LayingLine,
        /// <summary>Eine Person kommt zuerst, gelöscht wird danach.</summary>
        Rescuing,
        Spraying,
        /// <summary>Das Rohr ist zu: ein eigener Trupp im Raum, zu wenig Wasser oder nichts in Reichweite.</summary>
        Holding
    }

    /// <summary>Löschangriff einer Drehleiter aus dem Korb. Ihre Besatzung bleibt am Fahrzeug.</summary>
    public sealed class LadderAttack
    {
        internal LadderAttack(string vehicleId) => VehicleId = vehicleId;

        public string VehicleId { get; }
        public LadderAttackStage Stage { get; internal set; }

        /// <summary>Löschfahrzeug, an dem die Leitung zum Korb hängt, null solange keine liegt.</summary>
        public string PumpId { get; internal set; }

        /// <summary>Teil des Gebäudes, vor dem der Korb steht oder zu dem er schwenkt.</summary>
        public FireCell Cell { get; internal set; }

        public bool IsSpraying { get; internal set; }

        /// <summary>Der Strahl kühlt einen unversehrten Teil über oder neben dem Brand.</summary>
        public bool IsShielding { get; internal set; }

        /// <summary>Wenderohr mit viel Wasser. Nur wenn das Gebäude verloren und niemand darin ist.</summary>
        public bool UsesMonitor { get; internal set; }

        /// <summary>Der Korb steht für die Person bereit, nicht für das Feuer.</summary>
        internal bool IsForPerson { get; set; }

        /// <summary>Der Stellplatz ist geprüft, das Fahrzeug fährt nicht noch einmal um.</summary>
        internal bool IsPositioned { get; set; }
        internal double SecondsToSwing { get; set; }
        internal double SecondsOnLine { get; set; }
        internal double SecondsIdle { get; set; }
        internal bool ReportedMissingPump { get; set; }
        internal bool ReportedEmptyTank { get; set; }
    }

    /// <summary>
    /// Löschangriff über die Drehleiter: Auf einen Befehl fährt die Leiter aus, die Leitung kommt vom nächsten
    /// Löschfahrzeug, und aus dem Korb wird Fenster für Fenster gelöscht. Regeln und Quellen in Docs/EINSATZTAKTIKEN.md.
    /// </summary>
    public sealed partial class IncidentOperations
    {
        private const double SecondsToLayLadderLine = 10;

        /// <summary>So schnell bewegt sich der Korb von Fenster zu Fenster, in Metern je Sekunde.</summary>
        public const double BasketSpeed = 1.5;
        private const double HeightOfFloor = 3;

        /// <summary>Auf Höhe des Fensters trifft das Wasser besser als vom Boden aus.</summary>
        private const double EffectFromBasket = 0.7;

        /// <summary>Wenderohr mit 800 Litern je Minute. Vieles davon läuft ungenutzt ab.</summary>
        private const double BasketMonitorLitersPerSecond = 13.3;
        private const double EffectOfBasketMonitor = 0.4;

        /// <summary>Ab diesem Anteil brennender Einheiten gilt das Gebäude als verloren.</summary>
        internal const double ShareOfLostBuilding = 0.6;

        /// <summary>Solange Trupps im Haus sind, bleibt ihnen dieser Rest im Tank.</summary>
        private const double ReserveForCrewsInside = 0.25;
        private const double SecondsUntilGivingUp = 25;

        private readonly List<LadderAttack> _ladderAttacks = new List<LadderAttack>();

        public IReadOnlyList<LadderAttack> LadderAttacks => _ladderAttacks;

        public LadderAttack LadderAttackOf(string vehicleId) => _ladderAttacks.Find(attack => attack.VehicleId == vehicleId);

        /// <summary>Holt eine Drehleiter die gefundene Person gerade aus dem Fenster oder schwenkt sie dafür ein?</summary>
        internal bool IsLadderRescuing => _rescueLadder != null || _ladderAttacks.Any(attack => attack.IsForPerson);

        /// <summary>Steht das Fahrzeug so, dass seine Leiter an dieses Gebäude reicht?</summary>
        internal bool LadderReachesSite(string vehicleId) => Incident.Fire.Cells.Any(cell => FacadeFor(vehicleId, cell) != null);

        /// <summary>Reicht seine Leiter an jeden brennenden Teil des Gebäudes?</summary>
        internal bool LadderReachesFire(string vehicleId) => LadderReachesSite(vehicleId) && BurningCells().All(cell => FacadeFor(vehicleId, cell) != null);

        /// <summary>Beginnt den Löschangriff über eine Drehleiter. Was noch fehlt, holt sie selbst nach.</summary>
        internal void StartLadderAttack(string vehicleId)
        {
            if (LadderAttackOf(vehicleId) == null
                && !RefuseIf(Incident.Phase != IncidentPhase.Active, vehicleId, RefusalReason.NoIncident)
                && !RefuseIf(!_traffic.VehicleOf(vehicleId).Type.HasLadder, vehicleId, RefusalReason.NoLadder)
                && !RefuseIf(!NeedsDistributor || !NeedsWater, vehicleId, RefusalReason.NothingBurning))
                _ladderAttacks.Add(new LadderAttack(vehicleId));
        }

        /// <summary>Beendet den Löschangriff einer Drehleiter und baut ihre Leitung ab. Die Leiter bleibt, wie sie steht.</summary>
        internal void StopLadderAttack(string vehicleId)
        {
            if (!(LadderAttackOf(vehicleId) is { } attack))
                return;

            DisconnectLadder(attack);
            _ladderAttacks.Remove(attack);
        }

        private void DisconnectLadder(LadderAttack attack)
        {
            if (attack.PumpId != null)
                Water.DisconnectNozzle(attack.PumpId);
            attack.PumpId = null;
            attack.IsSpraying = false;
            attack.SecondsOnLine = 0;
        }

        private void AdvanceLadderAttacks(double seconds)
        {
            foreach (LadderAttack attack in _ladderAttacks.ToList())
            {
                attack.IsSpraying = false;
                if (_rescueLadder == attack.VehicleId)
                {
                    attack.Stage = LadderAttackStage.Rescuing;
                    continue;
                }

                attack.IsForPerson = false;
                if (Incident.Phase != IncidentPhase.Active || !NeedsWater)
                {
                    EndLadderAttack(attack);
                    continue;
                }

                if (!IsLadderReady(attack, seconds))
                    continue;

                // Menschenrettung geht vor Brandbekämpfung.
                attack.IsForPerson = CanLadderRescue(attack.VehicleId);
                attack.Cell = attack.IsForPerson ? Incident.Casualty.Cell : TargetFor(attack) ?? attack.Cell ?? NearestCell(attack.VehicleId);
                bool inPlace = MoveLadder(attack, seconds);
                bool hasWater = LayLadderLine(attack, seconds);
                if (!inPlace)
                    attack.Stage = LadderAttackStage.Moving;
                else if (attack.IsForPerson)
                    RescueWithLadder(attack.VehicleId);
                else if (hasWater)
                    SprayFromBasket(attack, seconds);
            }
        }

        /// <summary>Steht das Fahrzeug vor dem Gebäude, und ist jemand an Bord? Kommt es dazu nicht, gibt die Besatzung auf.</summary>
        private bool IsLadderReady(LadderAttack attack, double seconds)
        {
            string id = attack.VehicleId;
            bool isStanding = !_traffic.IsMoving(id);
            bool hasCrew = _crew.CrewOf(id).Count > 0;
            if (attack.IsPositioned && isStanding && hasCrew && LadderReachesSite(id))
            {
                attack.SecondsIdle = 0;
                return true;
            }

            attack.Stage = LadderAttackStage.GettingReady;
            bool isBusy = !isStanding || (!hasCrew && _crew.IsBoarding(id));
            attack.SecondsIdle = isBusy ? 0 : attack.SecondsIdle + seconds;
            if (attack.SecondsIdle > SecondsUntilGivingUp)
            {
                _feedback.Refuse(id, hasCrew ? RefusalReason.NoBuildingInReach : RefusalReason.NoCrew);
                EndLadderAttack(attack);
            }

            return false;
        }

        private void EndLadderAttack(LadderAttack attack)
        {
            StopLadderAttack(attack.VehicleId);
            _ladders.Lower(attack.VehicleId);
        }

        private bool CanLadderRescue(string vehicleId) => _rescueLadder == null
            && Incident.IsExplored && Incident.Casualty is { State: CasualtyState.Located, IsTrapped: false, Cell.Floor: > 0 } person
            && !_ladderAttacks.Any(other => other.VehicleId != vehicleId && other.IsForPerson)
            && !IsWindowRescueRunning && !_tasks.Any(task => task.Kind == CrewTaskKind.RescueInside)
            && FacadeFor(vehicleId, person.Cell) != null;

        /// <summary>
        /// Die Trupps im Haus arbeiten sich von unten nach oben vor, der Korb beginnt deshalb oben. So kommt er ihnen nicht in
        /// die Quere. Ist nichts frei, kühlt er, worauf das Feuer als Nächstes überspringt.
        /// </summary>
        private FireCell TargetFor(LadderAttack attack)
        {
            bool Reaches(FireCell cell) => FacadeFor(attack.VehicleId, cell) != null;
            bool IsFree(FireCell cell) => !HasSquadAt(cell);
            // Zwei Drehleitern teilen sich die Fenster auf.
            bool IsTaken(FireCell cell) => _ladderAttacks.Any(other => other != attack && other.Cell == cell);

            attack.IsShielding = false;
            if (attack.Cell is { State: FireCellState.Burning } current && Reaches(current) && IsFree(current))
                return current;
            FireCell burning = BurningCells().Where(cell => Reaches(cell) && IsFree(cell))
                .OrderBy(IsTaken).ThenByDescending(cell => cell.Floor).ThenByDescending(cell => cell.Intensity).FirstOrDefault();
            if (burning != null)
                return burning;
            if (MustCoolFromOutside)
            {
                if (attack.Cell is { Embers: > 0 } glowing && Reaches(glowing))
                    return glowing;
                return Incident.Fire.Cells.Where(cell => cell.Embers > 0 && Reaches(cell))
                    .OrderBy(IsTaken).ThenBy(cell => _tasks.Any(task => task.Kind == CrewTaskKind.AttackOutside && task.Cell == cell))
                    .ThenByDescending(cell => cell.Floor).ThenByDescending(cell => cell.SecondsSmouldering).FirstOrDefault();
            }

            attack.IsShielding = true;
            if (attack.Cell is { } wet && wet.Moisture < Soaked && IsThreatened(wet) && Reaches(wet))
                return wet;
            return Incident.Fire.Cells.Where(cell => IsThreatened(cell) && Reaches(cell) && cell.Moisture < Soaked)
                .OrderBy(Incident.Fire.SecondsToSpread).FirstOrDefault();
        }

        /// <summary>Arbeitet dort ein eigener Trupp, oder ist er dorthin unterwegs?</summary>
        private bool HasSquadAt(FireCell cell) => _tasks.Any(task => task.IsInside && task.Phase != CrewTaskPhase.Leaving && task.Cell == cell);

        private FireCell NearestCell(string vehicleId) => Incident.Fire.Cells.Where(cell => FacadeFor(vehicleId, cell) != null)
            .OrderBy(cell => FacadeFor(vehicleId, cell).Value.DistanceTo(_traffic.PoseOf(vehicleId).Position)).First();

        /// <summary>
        /// Nächste Außenwand dieser Einheit, bei den äußeren auch der Giebel. null, wenn die Leiter dort nicht hinreicht.
        /// </summary>
        private MapPoint? FacadeFor(string vehicleId, FireCell cell)
        {
            MapPoint from = _traffic.PoseOf(vehicleId).Position;
            MapArea area = Incident.Area;
            double middle = Incident.SouthSideOf(cell).X;
            var walls = new List<MapPoint> { new MapPoint(middle, from.Z > area.Center.Z ? area.North : area.South) };
            if (cell.Column == 0 && from.X < area.West)
                walls.Add(new MapPoint(area.West, Math.Clamp(from.Z, area.South, area.North)));
            if (cell.Column == Incident.Fire.Columns - 1 && from.X > area.East)
                walls.Add(new MapPoint(area.East, Math.Clamp(from.Z, area.South, area.North)));
            MapPoint nearest = walls.OrderBy(from.DistanceTo).First();
            return nearest.DistanceTo(from) <= _traffic.VehicleOf(vehicleId).Type.LadderReach ? nearest : null;
        }

        /// <returns>true, sobald der Korb vor dem Ziel steht.</returns>
        private bool MoveLadder(LadderAttack attack, double seconds)
        {
            string id = attack.VehicleId;
            MapPoint facade = FacadeFor(id, attack.Cell).Value;
            if (_ladders.StateOf(id) == LadderState.Raised)
            {
                (MapPoint Place, int? Floor) before = (_ladders.TargetOf(id), _ladders.FloorOf(id));
                double way = before.Place.DistanceTo(facade) + Math.Abs((before.Floor ?? attack.Cell.Floor) - attack.Cell.Floor) * HeightOfFloor;
                if (way > 0)
                    attack.SecondsToSwing = way / BasketSpeed;
            }

            _ladders.Aim(id, facade, attack.Cell.Floor);
            if (_ladders.StateOf(id) != LadderState.Raised)
                return false;
            attack.SecondsToSwing -= seconds;
            return attack.SecondsToSwing <= 0;
        }

        /// <returns>true, sobald Wasser bis in den Korb kommt.</returns>
        private bool LayLadderLine(LadderAttack attack, double seconds)
        {
            MapPoint place = _traffic.PoseOf(attack.VehicleId).Position;
            if (attack.PumpId != null && !Water.Reaches(attack.PumpId, place))
                DisconnectLadder(attack);
            if (attack.PumpId != null)
                return true;

            string pump = Water.NearestPump(place);
            attack.Stage = pump == null ? LadderAttackStage.WaitingForPump : LadderAttackStage.LayingLine;
            if (pump == null)
            {
                if (!attack.ReportedMissingPump)
                    Notify(IncidentNotice.LadderNeedsPump, attack.VehicleId);
                attack.ReportedMissingPump = true;
                return false;
            }

            attack.SecondsOnLine += seconds;
            if (attack.SecondsOnLine < SecondsToLayLadderLine)
                return false;

            attack.PumpId = pump;
            Water.ConnectNozzle(pump);
            Notify(IncidentNotice.LadderLineLaid, attack.VehicleId);
            return true;
        }

        private void SprayFromBasket(LadderAttack attack, double seconds)
        {
            FireCell cell = attack.Cell;
            bool isCrewInside = _tasks.Any(task => task.IsInside);
            double share = Water.LitersIn(attack.PumpId) / _traffic.VehicleOf(attack.PumpId).Type.TankLiters;
            bool isUseful = attack.IsShielding ? IsThreatened(cell) && cell.Moisture < Soaked : cell.State == FireCellState.Burning || (MustCoolFromOutside && cell.Embers > 0);
            attack.Stage = LadderAttackStage.Holding;
            if (!isUseful || HasSquadAt(cell) || (isCrewInside && share < ReserveForCrewsInside))
                return;

            bool isLost = IsDefensive || Incident.IsUnsafe || BurningCells().Count() >= ShareOfLostBuilding * Incident.Fire.Cells.Count;
            attack.UsesMonitor = isLost && !isCrewInside && !attack.IsShielding;
            double liters = Water.Deliver(attack.PumpId, (attack.UsesMonitor ? BasketMonitorLitersPerSecond : NozzleLitersPerSecond) * seconds);
            LitersUsed += liters;
            attack.IsSpraying = liters > 0;
            if (attack.IsSpraying)
                attack.Stage = LadderAttackStage.Spraying;
            double effect = liters * (attack.UsesMonitor ? EffectOfBasketMonitor : EffectFromBasket);
            if (attack.IsShielding)
                Incident.Fire.Protect(cell, effect);
            else
                Incident.Fire.ApplyWater(cell, effect, throughWindow: true);

            bool isDry = !attack.IsSpraying && Water.IsDry(attack.PumpId);
            if (isDry && !attack.ReportedEmptyTank)
                Notify(IncidentNotice.TankEmpty, attack.PumpId);
            attack.ReportedEmptyTank = isDry;
        }
    }
}
