using System;
using System.Collections.Generic;
using System.Linq;
using FireCommand.Application.Vehicles;
using FireCommand.Domain.Incidents;
using FireCommand.Domain.Units;
using FireCommand.Domain.Vehicles;
using FireCommand.Domain.World;

namespace FireCommand.Application.Incidents
{
    /// <summary>Wer den Einsatz führt. Davon hängt ab, wie genau und wie früh die Lagebeurteilung ist.</summary>
    public enum CommandLevel
    {
        /// <summary>Nur die Trupps selbst, ohne Führungskraft am Ort.</summary>
        None,
        GroupLeader,
        /// <summary>Einsatzleiter mit Führungsstelle am Einsatzleitwagen.</summary>
        CommandPost
    }

    /// <summary>Führung am Einsatzort durch Gruppenführer und Einsatzleiter. Regeln und Quellen in Docs/EINSATZTAKTIKEN.md.</summary>
    public sealed partial class IncidentOperations
    {
        private const double SecondsToSetUpPost = 15;
        private const double PaceWithLeader = 1.15;
        private const double PaceWithPost = 1.25;
        private const double PostRadius = 80;

        /// <summary>Weit genug weg, um das ganze Gebäude zu überblicken, und außerhalb der Wege zum Eingang.</summary>
        private const double LeaderBeforeEntrance = 9;
        private const double LeaderBesideEntrance = 6;
        private const double SpaceBetweenLeaders = 1.6;
        private const double BesideVehicle = 1.4;

        private string _commandPost;
        private bool _leaderCannotExplore;

        /// <summary>Ist eine Führungskraft da, die von sich aus erkundet?</summary>
        internal Func<bool> IsLeaderAtHand { get; set; } = () => false;

        /// <summary>Einsatzleitwagen, an dem die Führungsstelle steht, sonst null. Fährt er weg, ist sie aufgelöst.</summary>
        public string CommandPost => _commandPost != null && IsAtSite(_commandPost) ? _commandPost : null;

        /// <summary>Steht die Führungsstelle am Einsatzort?</summary>
        public bool HasCommandPost => CommandPost != null;

        public CommandLevel CommandLevel => HasCommandPost ? CommandLevel.CommandPost
            : _tasks.Any(task => task.Kind == CrewTaskKind.Lead && task.Phase == CrewTaskPhase.Working) ? CommandLevel.GroupLeader
            : CommandLevel.None;

        /// <summary>Die Trupps überlassen der Führungskraft die Erkundung und beginnen gleich mit dem Aufbau.</summary>
        internal bool LeaderExplores => !_leaderCannotExplore && IsLeaderAtHand();

        private double CommandPace => CommandLevel switch
        {
            CommandLevel.CommandPost => PaceWithPost,
            CommandLevel.GroupLeader => PaceWithLeader,
            _ => 1
        };

        /// <summary>Nächster Schritt einer freien Führungskraft: erkunden, dann die Führungsstelle einrichten, dann führen.</summary>
        internal void TakeCommand(IReadOnlyList<string> unitIds, string vehicleId)
        {
            bool hasCommandCar = _traffic.VehicleOf(vehicleId).Type.IsCommand;
            if (!Incident.IsExplored && !_leaderCannotExplore && _tasks.All(task => task.Kind != CrewTaskKind.Explore))
                StartPerSquad(CrewTaskKind.Explore, unitIds, Incident.Entrance);
            else if (hasCommandCar)
                StartPerSquad(HasCommandPost ? CrewTaskKind.Lead : CrewTaskKind.SetUpCommandPost, unitIds, PlaceAtCommandCar(vehicleId));
            else
                StartPerSquad(CrewTaskKind.Lead, unitIds, PlaceForLeader);
        }

        private MapPoint PlaceForLeader => new MapPoint(
            Incident.Entrance.X + LeaderBesideEntrance + SpaceBetweenLeaders * _tasks.Count(task => task.Kind == CrewTaskKind.Lead),
            Incident.Entrance.Z - LeaderBeforeEntrance);

        private MapPoint PlaceAtCommandCar(string vehicleId) =>
            _traffic.PoseOf(vehicleId).Local(0, _traffic.VehicleOf(vehicleId).Type.Width / 2 + BesideVehicle);

        private bool IsAtSite(string vehicleId) => !_traffic.IsMoving(vehicleId) && DistanceTo(vehicleId, Incident.Entrance) < PostRadius;

        /// <summary>Wer an welchen Aufträgen mitarbeiten darf. Führungskräfte erkunden und führen, sie nehmen kein Rohr vor.</summary>
        private bool RefuseByRole(CrewTaskKind kind, string unitId) => ObstacleByRole(kind, unitId) is { } reason && RefuseIf(true, unitId, reason);

        private RefusalReason? ObstacleByRole(CrewTaskKind kind, string unitId)
        {
            Firefighter unit = _roster[unitId];
            if (kind is CrewTaskKind.Lead or CrewTaskKind.SetUpCommandPost)
                return unit.IsLeader ? (RefusalReason?)null : RefusalReason.NotLeader;
            if (kind is CrewTaskKind.Treat or CrewTaskKind.LoadPatient or CrewTaskKind.Triage)
                return unit.IsMedical ? (RefusalReason?)null : RefusalReason.NotMedicalCrew;
            if (kind == CrewTaskKind.CordonOff)
                return unit.IsPolice ? (RefusalReason?)null : RefusalReason.NotPoliceCrew;
            if (unit.IsLeader)
                return kind == CrewTaskKind.Explore ? (RefusalReason?)null : RefusalReason.LeaderDoesNotWork;
            return unit.IsFireService ? (RefusalReason?)null : RefusalReason.NotFireCrew;
        }

        private void CompleteCommandPost(CrewTask task)
        {
            _commandPost = _traffic.Vehicles.Where(vehicle => vehicle.Type.IsCommand && IsAtSite(vehicle.Id))
                .OrderBy(vehicle => DistanceTo(vehicle.Id, task.Destination)).FirstOrDefault()?.Id;
            Finish(task);
            if (_commandPost != null)
                Notify(IncidentNotice.CommandPostReady);
        }
    }
}
