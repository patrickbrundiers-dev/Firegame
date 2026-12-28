using System;
using System.Collections.Generic;
using System.Linq;
using FireCommand.Application.Vehicles;
using FireCommand.Domain.Fire;
using FireCommand.Domain.Incidents;
using FireCommand.Domain.Vehicles;
using FireCommand.Domain.World;

namespace FireCommand.Application.Incidents
{
    /// <summary>
    /// Taktiken neben dem üblichen Löschangriff: Rückzug, Riegelstellung, Rettung durch das Fenster und Abluftöffnung.
    /// Regeln und Quellen in Docs/EINSATZTAKTIKEN.md.
    /// </summary>
    public sealed partial class IncidentOperations
    {
        /// <summary>Die Schiebleiter reicht bis ins dritte Obergeschoss, die Steckleiter bis ins zweite.</summary>
        public const int HighestFloorForLadder = 3;
        private const int HighestFloorForShortLadder = 2;

        /// <summary>Das Sprungpolster ist bis 16 Meter zugelassen.</summary>
        private const int HighestFloorForCushion = 4;
        private const int MostAtLadder = 4;

        /// <summary>Arbeit für das Aufrichten der Leiter, verteilt auf alle, die mit anpacken.</summary>
        private const double WorkToRaiseLadder = 48;
        private const double SecondsToInflate = 12;
        private const double SecondsToClimb = 2;
        private const double SecondsToClimbPerFloor = 1.5;
        private const double SecondsToHelpDown = 4;
        private const double SecondsToHelpDownPerFloor = 2;
        private const double SecondsToFall = 1.2;

        /// <summary>Ein Sprung geht selten ohne Verletzung ab, deshalb ist er das letzte Mittel.</summary>
        private const double InjuryFromJump = 0.2;
        private const double DistanceBehindLadder = 3.4;
        private const double DistanceBehindCushion = 6;
        private const double DistanceToOpenWindow = 3;
        private const double SecondsToOpenWindow = 3;

        /// <summary>Erst wenn die Fassade nass ist, schwenkt der Trupp zum nächsten Teil.</summary>
        private const double Soaked = 0.95;

        /// <summary>Was sich erst später entzünden könnte, braucht noch kein Wasser.</summary>
        private const double SecondsToCare = 180;

        /// <summary>Der Spieler hat das Gebäude räumen lassen, gelöscht wird nur noch von außen.</summary>
        public bool IsDefensive { get; private set; }

        /// <summary>Arbeitet gerade ein Trupp mit Leiter oder Sprungpolster an der Person?</summary>
        public bool IsWindowRescueRunning => _tasks.Any(task => task.IsWindowRescue);

        /// <summary>
        /// Rückzug auf Befehl: Alle Trupps verlassen das Gebäude, der Löschangriff läuft von außen weiter. Anders als eine
        /// Flucht vor Hitze oder Einsturz gilt das nicht als Notrückzug.
        /// </summary>
        public void OrderRetreat()
        {
            if (Incident.Phase != IncidentPhase.Active || IsDefensive || !NeedsDistributor || !Incident.Fire.IsBurning)
                return;

            IsDefensive = true;
            foreach (CrewTask task in _tasks.Where(task => task.LeadsInside).ToList())
            {
                if (task.IsInside)
                {
                    StartLeaving(task);
                    continue;
                }

                _orders.Cancel(task.UnitIds);
                Finish(task);
            }

            Notify(IncidentNotice.RetreatOrdered);
        }

        /// <summary>Hebt den Rückzug auf. Trupps im Löschangriff gehen wieder nach dem üblichen Ablauf vor.</summary>
        public void AllowEntry()
        {
            if (!IsDefensive)
                return;

            IsDefensive = false;
            foreach (CrewTask task in _tasks.Where(task => task.Kind is CrewTaskKind.AttackOutside or CrewTaskKind.Shield
                && _roster.AttackOf(task.SquadId)?.Goal == AttackGoal.Complete).ToList())
            {
                _orders.Cancel(task.UnitIds);
                Finish(task);
            }

            Notify(IncidentNotice.EntryAllowed);
        }

        private void EndRetreatAfterFire()
        {
            if (IsDefensive && !Incident.Fire.IsBurning)
                AllowEntry();
        }

        private bool _reportedSecondSquad;
        private bool _reportedMissingSquad;

        internal void ReportSecondSquad(string squadId)
        {
            if (!_reportedSecondSquad)
                Notify(IncidentNotice.SecondSquadEnters, squadId);
            _reportedSecondSquad = true;
        }

        internal void ReportMissingSecondSquad()
        {
            if (!_reportedMissingSquad)
                Notify(IncidentNotice.SecondSquadMissing);
            _reportedMissingSquad = true;
        }

        /// <summary>Droht das Feuer auf etwas überzuspringen, das sich noch von außen schützen lässt?</summary>
        public bool CanShield => ShieldTarget() != null || ThreatenedExposure() != null;

        /// <summary>
        /// Was neben dem Brandobjekt brennt oder sich als Nächstes entzündet. null, wenn nichts bedroht ist. Brennendes geht vor.
        /// </summary>
        /// <param name="current">Bisheriges Ziel. Der Trupp bleibt dabei, bis es gelöscht oder nass ist.</param>
        internal Exposure ThreatenedExposure(Exposure current = null)
        {
            if (current != null && (current.IsBurning || (current.Moisture < Soaked && !double.IsInfinity(current.SecondsToIgnite))))
                return current;
            return Incident.Surroundings.All.Where(exposure => exposure.IsBurning || exposure.SecondsToIgnite < SecondsToCare)
                .OrderBy(exposure => exposure.IsBurning ? 0 : 1)
                .ThenBy(exposure => _tasks.Any(task => task.Exposure == exposure && task.Phase != CrewTaskPhase.Finished) ? 1 : 0)
                .ThenBy(exposure => exposure.SecondsToIgnite).FirstOrDefault();
        }

        /// <summary>Außerhalb des Brandobjekts eilt es mehr als an seinen übrigen Teilen.</summary>
        private bool IsExposureUrgent(Exposure exposure) => exposure != null
            && (exposure.IsBurning || ShieldTarget() is not { } cell || exposure.SecondsToIgnite < Incident.Fire.SecondsToSpread(cell));

        /// <summary>
        /// Riegelstellung: Trupps kühlen von außen, was neben dem Brand noch unversehrt ist. Den Aufbau bis zum Verteiler
        /// erledigen sie selbst.
        /// </summary>
        public void Shield(IEnumerable<string> unitIds)
        {
            if (!IsActive(unitIds) || RefuseAll(unitIds, !CanShield, RefusalReason.NothingToShield))
                return;

            if (NeedsDistributor)
                Join(AttackGoal.Shield, unitIds);
            else
                StartPerSquad(CrewTaskKind.Shield, unitIds, PlaceForShield());
        }

        /// <summary>Unversehrter Teil, auf den das Feuer als Nächstes überspringt, null wenn nichts bedroht ist.</summary>
        /// <param name="current">Bisheriges Ziel des Trupps. Er bleibt dabei, bis es nass ist.</param>
        internal FireCell ShieldTarget(FireCell current = null)
        {
            if (current != null && current.Moisture < Soaked && IsThreatened(current))
                return current;
            return Incident.Fire.Cells.Where(IsThreatened).OrderBy(Incident.Fire.SecondsToSpread).FirstOrDefault();
        }

        private bool IsThreatened(FireCell cell) => !double.IsInfinity(Incident.Fire.SecondsToSpread(cell))
            && !_tasks.Any(task => task.IsInside && task.Phase != CrewTaskPhase.Leaving && task.Cell == cell);

        private MapPoint PlaceForShield()
        {
            Exposure exposure = ThreatenedExposure();
            if (IsExposureUrgent(exposure))
                return PlaceBefore(exposure.Area);

            MapPoint side = Incident.SouthSideOf(ShieldTarget());
            return new MapPoint(side.X, side.Z - (NeedsDistributor ? DistanceToBuilding : DistanceToVehicles));
        }

        /// <summary>Platz vor einem Nachbarn, auf der Seite, die sowohl von ihm als auch vom Feuer Abstand hält.</summary>
        private MapPoint PlaceBefore(MapArea area)
        {
            MapArea site = Incident.Area;
            // Liegt der Nachbar hinter dem Haus, steht der Trupp seitlich davon.
            if (area.South >= site.North)
                return new MapPoint((area.Center.X >= site.Center.X ? site.East : site.West) + (area.Center.X >= site.Center.X ? 1 : -1) * DistanceToBuilding, site.North);
            return new MapPoint(Math.Clamp(area.Center.X, site.West - Surroundings.Reach, site.East + Surroundings.Reach), Math.Min(area.South, site.South) - DistanceToBuilding);
        }

        private void ShieldNeighbours(CrewTask task, double seconds)
        {
            Exposure exposure = ThreatenedExposure(task.Exposure);
            if (IsExposureUrgent(exposure) || (exposure != null && exposure == task.Exposure))
            {
                task.Exposure = exposure;
                task.Cell = null;
                Spray(task, seconds, OutsideEffectOnVehicles);
                return;
            }

            task.Exposure = null;
            FireCell cell = ShieldTarget(task.Cell);
            if (cell == null)
            {
                Finish(task);
                if (NeedsWater)
                    Notify(IncidentNotice.ShieldOver, task.SquadId);
                return;
            }

            task.Cell = cell;
            Spray(task, seconds, Incident.Scenario.HasInterior ? OutsideEffect : OutsideEffectOnVehicles);
        }

        /// <summary>
        /// Rettung über tragbare Leitern. Zwei Kräfte genügen für die Steckleiter, vier richten sie doppelt so schnell auf.
        /// Für die Schiebleiter ins dritte Obergeschoss braucht es vier. Atemschutz ist nicht nötig.
        /// </summary>
        public void RescueByLadder(IEnumerable<string> unitIds) => RescueByWindow(CrewTaskKind.RescueByLadder, unitIds);

        /// <summary>Sprungpolster: am schnellsten bereit, aber die Person verletzt sich beim Sprung.</summary>
        public void RescueByCushion(IEnumerable<string> unitIds) => RescueByWindow(CrewTaskKind.RescueByCushion, unitIds);

        /// <summary>Lässt sich die Person gerade mit tragbarer Leiter oder Sprungpolster retten?</summary>
        public bool CanRescueByWindow => NeedsDistributor && Incident.IsExplored
            && Incident.Casualty is { State: CasualtyState.Located, CanHelpItself: true, Cell.Floor: > 0 and <= HighestFloorForCushion };

        private void RescueByWindow(CrewTaskKind kind, IEnumerable<string> unitIds)
        {
            List<string> crew = unitIds.ToList();
            bool byLadder = kind == CrewTaskKind.RescueByLadder;
            if (!IsActive(crew)
                || RefuseAll(crew, !Incident.IsExplored, RefusalReason.NotExplored)
                || RefuseAll(crew, !NeedsDistributor || Incident.Casualty?.State != CasualtyState.Located, RefusalReason.NobodyMissing))
                return;

            FireCell cell = Incident.Casualty.Cell;
            MapPoint window = Incident.SouthSideOf(cell);
            string supplier = byLadder ? Water.NearestPump(window) : NearestCushion(window);
            crew = crew.Where(id => !RefuseByRole(kind, id)
                && !RefuseIf(_crew.VehicleOf(id) != null, id, RefusalReason.UnitAboard)).Take(byLadder ? MostAtLadder : MinSquadSize).ToList();
            if (crew.Count == 0
                || RefuseAll(crew, cell.Floor == 0, RefusalReason.PersonAtGroundFloor)
                || RefuseAll(crew, cell.Floor > (byLadder ? HighestFloorForLadder : HighestFloorForCushion), RefusalReason.PersonOutOfReach)
                || RefuseAll(crew, !Incident.Casualty.CanHelpItself, RefusalReason.PersonTooWeak)
                || RefuseAll(crew, supplier == null, byLadder ? RefusalReason.NoPumpNearby : RefusalReason.NoCushionNearby))
                return;

            crew = Release(crew);
            if (crew.Count == 0
                || RefuseAll(crew, crew.Count < MinSquadSize, RefusalReason.SquadIncomplete)
                || RefuseAll(crew, byLadder && cell.Floor > HighestFloorForShortLadder && crew.Count < MostAtLadder, RefusalReason.LadderNeedsFour))
                return;

            var task = new CrewTask(this, kind, _roster[crew[0]].SquadId, crew, supplier, null)
            {
                Destination = new MapPoint(window.X, window.Z - (byLadder ? DistanceBehindLadder : DistanceBehindCushion)),
                Cell = cell,
                Tool = byLadder ? Tool.PortableLadder : Tool.JumpCushion,
                ToolVehicleId = supplier
            };
            task.Stops.Enqueue((RearOf(supplier), SecondsToEquip));
            _orders.Move(crew, task.CurrentPlace);
            _tasks.Add(task);
            _roster.Add(task);
        }

        /// <summary>Sprungpolster liegen auf HLF, Drehleiter und Rüstwagen.</summary>
        private string NearestCushion(MapPoint point) => _traffic.Vehicles
            .Where(vehicle => VehicleLoad.Of(vehicle.Type).Contains(Tool.JumpCushion) && Water.Reaches(vehicle.Id, point))
            .OrderBy(vehicle => DistanceTo(vehicle.Id, point)).FirstOrDefault()?.Id;

        private void BeginStage(CrewTask task, WindowRescueStage stage)
        {
            int floor = task.Cell.Floor;
            bool byLadder = task.Kind == CrewTaskKind.RescueByLadder;
            task.RescueStage = stage;
            task.SecondsLeft = task.SecondsOnWay = stage switch
            {
                WindowRescueStage.SettingUp => byLadder ? WorkToRaiseLadder / task.UnitIds.Count : SecondsToInflate,
                WindowRescueStage.Climbing => SecondsToClimb + SecondsToClimbPerFloor * floor,
                _ => byLadder ? SecondsToHelpDown + SecondsToHelpDownPerFloor * floor : SecondsToFall
            };
        }

        private void RescueThroughWindow(CrewTask task, double seconds)
        {
            Casualty person = Incident.Casualty;
            if (!task.CarriesCasualty && person.State != CasualtyState.Located)
            {
                Finish(task);
                return;
            }

            if (!task.CarriesCasualty && !person.CanHelpItself)
            {
                Finish(task);
                Notify(IncidentNotice.PersonTooWeak, task.SquadId);
                return;
            }

            if (!Countdown(task, seconds))
                return;

            if (task.CarriesCasualty)
            {
                if (task.Kind == CrewTaskKind.RescueByCushion)
                    person.Hurt(InjuryFromJump);
                Finish(task);
                CompleteRescue(task.SquadId);
            }
            else if (task.Kind == CrewTaskKind.RescueByLadder && task.RescueStage == WindowRescueStage.SettingUp)
            {
                BeginStage(task, WindowRescueStage.Climbing);
            }
            else
            {
                person.PickUp();
                task.CarriesCasualty = true;
                BeginStage(task, WindowRescueStage.ComingDown);
            }
        }

        /// <summary>
        /// Vor dem Lüfter kommt die Abluftöffnung, möglichst nah am Brand. Ohne sie drückt er den Rauch nur in andere Räume.
        /// Nicht dort, wo ein eigener Trupp zwischen Feuer und Öffnung geraten könnte.
        /// </summary>
        private void PlanExhaust(CrewTask task)
        {
            if (Incident.Fire.HasExhaust)
                return;

            task.ExhaustCell = Incident.Fire.Cells.Where(cell => !_tasks.Any(other => other.IsInside && other.Cell == cell))
                .OrderByDescending(cell => cell.Smoke).FirstOrDefault();
            if (task.ExhaustCell == null)
                return;

            MapPoint window = Incident.SouthSideOf(task.ExhaustCell);
            task.Stops.Enqueue((new MapPoint(window.X, window.Z - DistanceToOpenWindow), SecondsToOpenWindow));
        }
    }
}
