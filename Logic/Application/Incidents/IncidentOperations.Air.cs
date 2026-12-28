using System;
using System.Collections.Generic;
using System.Linq;
using FireCommand.Application.Vehicles;
using FireCommand.Domain.Units;

namespace FireCommand.Application.Incidents
{
    /// <summary>
    /// Atemschutz nach FwDV 7: Druckabfragen, rechtzeitige Umkehr, Notruf eines Trupps in Not und Einsatz des
    /// Sicherheitstrupps.
    /// </summary>
    public sealed partial class IncidentOperations
    {
        private const double SecondsToHelpSquad = 5;

        /// <summary>Verletzt oder ohne Luft kriecht ein Trupp nur noch.</summary>
        private const double PaceWhenTrapped = 0.3;

        /// <summary>Unter diesem Druck reicht die Luft nicht mehr für ein normales Vorankommen.</summary>
        private const double AirForMayday = 0.03;
        private const double AirInSpareBottle = 0.5;

        /// <summary>Ein Notruf wiegt so schwer wie zwei überstürzte Rückzüge.</summary>
        private const int RetreatsPerMayday = 2;

        /// <summary>Atemschutzüberwachung: fragt den Druck ab und achtet auf den Sicherheitstrupp.</summary>
        private void WatchCrewsInside()
        {
            foreach (CrewTask task in _tasks.Where(task => task.IsInside && HaveApparatus(task.UnitIds)))
            {
                double air = task.UnitIds.Min(_roster.AirOf);
                int checks = air < 1 / 3.0 ? 2 : air < 2 / 3.0 ? 1 : 0;
                if (checks > task.AirChecks)
                    Notify(checks == 2 ? IncidentNotice.AirCheckLate : IncidentNotice.AirCheckEarly, task.SquadId);
                task.AirChecks = Math.Max(checks, task.AirChecks);
            }

            bool isMissing = _tasks.Any(task => task.IsInside && task.UsesNozzle) && !HasSafetySquad && CompleteAttack == null;
            if (isMissing && !_warnedOfMissingSafety)
                Notify(IncidentNotice.SafetySquadMissing);
            _warnedOfMissingSafety |= isMissing;
        }

        /// <summary>Trupp, der Mayday gerufen hat und noch auf Hilfe wartet, sonst null.</summary>
        public CrewTask SquadInTrouble => _tasks.FirstOrDefault(task => task.IsTrapped && task.IsInside);

        /// <summary>Schickt einen Trupp mit Atemschutz zu einem Trupp in Not.</summary>
        public void HelpSquad(IEnumerable<string> unitIds)
        {
            List<string> crew = unitIds.ToList();
            if (IsActive(crew) && !RefuseAll(crew, SquadInTrouble == null, RefusalReason.NobodyInTrouble))
                StartPerSquad(CrewTaskKind.HelpSquad, crew, Incident.Entrance, isPartOfAttack: true);
        }

        /// <summary>Misst beim ersten Raum den Verbrauch und rechnet ihn auf den Weg zu jedem weiteren Raum um.</summary>
        private void MeasureWayIn(CrewTask task)
        {
            if (task.AirAtEntry > 0)
                task.AirPerSecondOfWay = (task.AirAtEntry - task.UnitIds.Min(_roster.AirOf)) / Math.Max(1, task.SecondsOnWay);
            task.AirAtEntry = 0;
            task.AirUsedOnWayIn = task.AirPerSecondOfWay * SecondsToReach(task.Cell);
        }

        private void WatchForDanger(CrewTask task, bool wasWorking)
        {
            double air = HaveApparatus(task.UnitIds) ? task.UnitIds.Min(_roster.AirOf) : 1;
            // Mit Wasser am Rohr hält ein Trupp große Hitze aus, sonst nicht.
            bool isExposed = wasWorking && task.Phase == CrewTaskPhase.Working && !task.IsSpraying && task.Kind != CrewTaskKind.HelpSquad;
            if (!task.IsTrapped && (task.IsCaught || (isExposed && task.Cell.IsFlashing) || air < AirForMayday || (Incident.Fire.HasCollapsed && Incident.IsUnsafe)))
            {
                CallMayday(task);
                return;
            }

            if (task.Phase == CrewTaskPhase.Leaving)
                return;

            bool heat = isExposed && task.Cell.Intensity > HeatLimit;
            if (heat || Incident.IsUnsafe)
            {
                Incident.EmergencyRetreats++;
                task.IsInDanger = true;
                StartLeaving(task);
                // Der Einsturzalarm wird für das ganze Gebäude gemeldet.
                if (!Incident.IsUnsafe)
                    Notify(IncidentNotice.RetreatHeat, task.SquadId);
            }
            else if (air <= BreathingAir.NeededToReturn(task.AirUsedOnWayIn))
            {
                // Rechtzeitig umzukehren ist der vorgeschriebene Ablauf und kein Notrückzug.
                StartLeaving(task);
                Notify(IncidentNotice.RetreatLowAir, task.SquadId);
            }
        }

        private void CallMayday(CrewTask task)
        {
            task.IsTrapped = task.IsInDanger = true;
            Incident.EmergencyRetreats += RetreatsPerMayday;
            StartLeaving(task);
            Notify(IncidentNotice.Mayday, task.SquadId);
            CrewTask ready = _tasks.FirstOrDefault(other => other.Kind == CrewTaskKind.StandBy && other.Phase == CrewTaskPhase.Working);
            if (ready == null)
                return;

            Notify(IncidentNotice.SafetySquadEnters, ready.SquadId);
            StartPerSquad(CrewTaskKind.HelpSquad, ready.UnitIds, Incident.Entrance, isPartOfAttack: true);
        }

        private void HelpOut(CrewTask task, double seconds)
        {
            CrewTask troubled = SquadInTrouble;
            if (troubled == null)
            {
                StartLeaving(task);
                return;
            }

            // Der Trupp in Not kriecht zur Tür, deshalb muss niemand in den heißen Raum.
            if (!Countdown(task, seconds))
                return;

            foreach (string unitId in troubled.UnitIds)
                _roster.GiveSpareAir(unitId, AirInSpareBottle);
            troubled.IsTrapped = false;
            Notify(IncidentNotice.SquadHelped, troubled.SquadId);
            StartLeaving(task);
        }

        /// <summary>Ein Trupp in Not kriecht. Steht draußen ein Sicherheitstrupp, kommt er anderen auf dem Rückzug entgegen.</summary>
        private double PaceOfRetreat(CrewTask task) =>
            task.IsTrapped ? PaceWhenTrapped : task.IsInDanger && HasSafetySquad ? PaceWithSafetySquad : 1;
    }
}
