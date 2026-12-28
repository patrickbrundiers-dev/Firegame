using System;
using System.Collections.Generic;
using System.Linq;
using FireCommand.Application.Dispatch;
using FireCommand.Application.Incidents;
using FireCommand.Application.Orders;
using FireCommand.Application.Selection;
using FireCommand.Application.Vehicles;
using FireCommand.Core;
using FireCommand.Domain.Fire;
using FireCommand.Domain.Incidents;
using FireCommand.Domain.Management;
using FireCommand.Domain.Units;
using FireCommand.Domain.Vehicles;
using FireCommand.Domain.World;
using NUnit.Framework;

namespace FireCommand.Application.Tests
{
    /// <summary>Gemeinsamer Aufbau und Zeitablauf der Einsatztests.</summary>
    public abstract class IncidentTestBase
    {
        protected const double Step = 0.1;
        protected static readonly string Engine = StarterFleet.Engine.Id;
        protected static readonly string Ladder = StarterFleet.Ladder.Id;
        protected static readonly string[] Attack = { "unit.01", "unit.02" };
        protected static readonly string[] WaterSquad = { "unit.03", "unit.04" };
        protected static readonly string[] HoseSquad = { "unit.05", "unit.06" };

        private CityLayout _layout;
        protected TestWorld World { get; private set; }
        protected TacticalCommands Commands { get; private set; }
        protected List<RefusalReason> Refusals { get; private set; }
        protected List<IncidentNotice> Notices { get; private set; }

        /// <summary>Dürfen Fahrzeuge wie im Spiel über Höfe und Wiesen fahren?</summary>
        protected virtual bool HasOpenGround => false;

        protected Incident Incident => Commands.Operations.Incident;
        protected WaterSupply Water => Commands.Operations.Water;

        /// <summary>Beginnt einen Einsatz mit Fahrzeugen, die schon in der Nähe stehen.</summary>
        protected void Begin(IncidentScenario scenario, string engineNode, string ladderNode, ulong seed = 1, IReadOnlyList<Firefighter> members = null)
        {
            _layout = City.Create();
            World = new TestWorld();
            var traffic = new RoadTraffic(_layout.Roads);
            if (HasOpenGround)
                traffic.Ground = new OpenGround(_layout, Array.Empty<MapArea>());
            traffic.Add(StarterFleet.Engine, engineNode, 0);
            traffic.Add(StarterFleet.Ladder, ladderNode, 0);
            var feedback = new CommandFeedback();
            var orders = new OrderService(World);
            var crew = new CrewService(orders, traffic, World, feedback);
            var ladders = new LadderService(_layout, traffic, crew, feedback);
            var vehicleOrders = new OrderService(traffic);
            var deployment = new Deployment(members ?? StarterCrew.Members, new[] { StarterFleet.Engine, StarterFleet.Ladder }, seed, scenario);
            var center = new ControlCenter(_layout, deployment, orders, vehicleOrders, World, traffic, crew, ladders, feedback);
            Commands = new TacticalCommands(
                new UnitSelection(StarterCrew.Members.Select(m => m.Id).Append(Engine).Append(Ladder)), orders,
                vehicleOrders, traffic, crew, ladders, center, feedback);

            Refusals = new List<RefusalReason>();
            feedback.Refused += (_, reason) => Refusals.Add(reason);
            Notices = new List<IncidentNotice>();
            center.Notified += (_, notice, _) => Notices.Add(notice);
        }

        protected Hydrant Hydrant(string id) => _layout.Hydrants.Single(h => h.Id == id);

        protected void Select(params string[] ids) => Commands.Selection.Set(ids);

        protected void Explore()
        {
            Select(Attack);
            Commands.Explore();
            WalkAndWork(11);
        }

        /// <summary>Lässt die Kräfte auch Wege mit Zwischenhalten zu Ende gehen.</summary>
        protected void WalkAndWork(double seconds)
        {
            for (double t = 0; t < seconds; t += Step)
                Arrive();
        }

        protected void Arrive()
        {
            World.ArriveAll();
            Commands.Tick(Step);
        }

        protected void Run(double seconds)
        {
            for (double t = 0; t < seconds; t += Step)
                Commands.Tick(Step);
        }

        protected void RunUntil(Func<bool> condition, double maxSeconds)
        {
            for (double t = 0; t < maxSeconds; t += Step)
            {
                if (condition())
                    return;
                World.ArriveAll();
                Commands.Tick(Step);
            }

            Assert.Fail($"Bedingung nach {maxSeconds} Sekunden nicht erfüllt.");
        }
    }
}
