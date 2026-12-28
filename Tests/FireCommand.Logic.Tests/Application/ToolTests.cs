using System.Linq;
using FireCommand.Application.Incidents;
using FireCommand.Domain.Fire;
using FireCommand.Domain.Incidents;
using FireCommand.Domain.Units;
using FireCommand.Domain.Vehicles;
using NUnit.Framework;

namespace FireCommand.Application.Tests
{
    /// <summary>Geräte kommen aus den Fahrzeugen, und der Atemschutz folgt der FwDV 7.</summary>
    public sealed class ToolTests : IncidentTestBase
    {
        private IncidentOperations Operations => Commands.Operations;

        [SetUp]
        public void SetUp()
        {
            Begin(IncidentCatalog.All.Single(scenario => scenario.Id == "incident.apartments-01"), "road.crossing-ne", "road.apartments-01");
            Run(10);
        }

        [Test]
        public void Squad_FetchesItsToolAtTheVehicle_AndKeepsIt()
        {
            Select(Attack);
            Commands.Explore();
            CrewTask task = Operations.TaskOf(Attack[0]);
            Assert.That(task.Tool, Is.EqualTo(Tool.EntryTools));
            Assert.That(task.IsFetching, Is.True);
            Assert.That(task.CurrentPlace.DistanceTo(Commands.Traffic.PoseOf(Engine).Position), Is.LessThan(3));
            Assert.That(Commands.Center.Roster.ToolOf(Attack[0]), Is.Null);

            RunUntil(() => Incident.IsExplored, 60);
            Assert.That(Commands.Center.Roster.ToolOf(Attack[1]), Is.EqualTo(Tool.EntryTools), "Der ganze Trupp hat das Gerät");
            Commands.Explore();
            Assert.That(Operations.TaskOf(Attack[0]).IsFetching, Is.False, "Kein zweiter Weg zum Fahrzeug");

            Commands.StandBy();
            RunUntil(() => Commands.Center.Roster.ToolOf(Attack[0]) == Tool.SafetyBag, 60);
            Commands.Board(Engine);
            RunUntil(() => Commands.Crew.VehicleOf(Attack[0]) != null && Commands.Crew.VehicleOf(Attack[1]) != null, 60);
            Assert.That(Commands.Center.Roster.ToolOf(Attack[0]), Is.Null, "Beim Aufsitzen kommt es wieder ins Fahrzeug");
        }

        [Test]
        public void EveryTool_IsCarriedBySomeVehicle_AndEveryVehicleHasAnExtinguisher()
        {
            Vehicle[] all = StationFleet;
            Assert.That(System.Enum.GetValues<Tool>().Where(tool => !all.Any(vehicle => VehicleLoad.Of(vehicle.Type).Contains(tool))), Is.Empty);
            Assert.That(all.Where(vehicle => !VehicleLoad.Of(vehicle.Type).Contains(Tool.Extinguisher)), Is.Empty);
            Assert.That(all.Where(vehicle => vehicle.Type.HasRescueTools != VehicleLoad.Of(vehicle.Type).Contains(Tool.RescueTools)), Is.Empty);
        }

        private static Vehicle[] StationFleet => Domain.Management.StationCatalog.WithPartners.SelectMany(station => station.AllVehicles).ToArray();

        [Test]
        public void SafetySquad_BringsOutASquadInTrouble()
        {
            CrewTask troubled = SquadCaughtInside(withSafetySquad: true);
            RunUntil(() => !troubled.IsTrapped, 60);
            Assert.That(Notices, Does.Contain(IncidentNotice.SquadHelped));
            Assert.That(Attack.Min(Operations.AirOf), Is.GreaterThan(0.3), "Reserveflasche aus der Rettungstasche");
            RunUntil(() => World.Hidden.Count == 0, 60);
        }

        [Test]
        public void SquadInTrouble_WithoutSafetySquad_NeedsMuchLonger()
        {
            double TimeToGetOut(bool withSafetySquad)
            {
                SetUp();
                CrewTask troubled = SquadCaughtInside(withSafetySquad);
                double seconds = 0;
                RunUntil(() => (seconds += Step) > 0 && troubled.Phase == CrewTaskPhase.Finished, 200);
                return seconds;
            }

            double alone = TimeToGetOut(false);
            Assert.That(alone, Is.GreaterThan(TimeToGetOut(true) * 1.4));
            Assert.That(Incident.EmergencyRetreats, Is.EqualTo(2));
        }

        /// <summary>Der Trupp hat im Gebäude plötzlich keine Luft mehr.</summary>
        private CrewTask SquadCaughtInside(bool withSafetySquad)
        {
            Explore();
            Select(Attack);
            Commands.AttackInside();
            if (withSafetySquad)
            {
                Select(WaterSquad);
                Commands.StandBy();
            }

            RunUntil(() => World.Hidden.Count == Attack.Length && Operations.TaskOf(Attack[0]).Phase == CrewTaskPhase.Working
                && (!withSafetySquad || Operations.HasSafetySquad), 200);
            CrewTask task = Operations.TaskOf(Attack[0]);
            Commands.Center.Roster.Breathe(1000, _ => false);
            Commands.Tick(Step);
            Assert.That(task.IsTrapped, Is.True);
            Assert.That(Notices, Does.Contain(IncidentNotice.Mayday));
            Assert.That(Operations.SquadInTrouble, Is.EqualTo(task));
            return task;
        }

        [Test]
        public void LongWayIn_LeavesTwiceAsMuchForTheWayBack()
        {
            Assert.That(BreathingAir.NeededToReturn(0.05), Is.EqualTo(0.2).Within(0.001));
            Assert.That(BreathingAir.NeededToReturn(0.2), Is.EqualTo(0.4).Within(0.001));
            Assert.That(BreathingAir.BarOf(1), Is.EqualTo(300));
        }
    }
}
