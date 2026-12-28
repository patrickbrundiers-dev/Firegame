using System;
using System.Collections.Generic;
using System.Linq;
using FireCommand.Application.Vehicles;
using FireCommand.Domain.Units;
using FireCommand.Domain.Vehicles;
using FireCommand.Domain.World;
using NUnit.Framework;

namespace FireCommand.Application.Tests
{
    /// <summary>Misst auf Fahrten durch die Stadt, ob sich Fahrzeuge wie auf Rädern bewegen.</summary>
    public sealed class DrivingBehaviourTests
    {
        private const double Step = 0.1;

        private static readonly MapPoint[] Targets =
        {
            new MapPoint(50, 67), new MapPoint(-120, -56), new MapPoint(-60, 80), new MapPoint(50, -17), new MapPoint(-5, 22)
        };

        private static readonly Vehicle[] Vehicles = { StarterFleet.Engine, StarterFleet.Ladder, PoliceService.Patrol1 };

        private CityLayout _layout;
        private RoadTraffic _traffic;

        [SetUp]
        public void SetUp()
        {
            _layout = StarterDistrict.Create();
            _traffic = new RoadTraffic(_layout.Roads);
        }

        [TestCaseSource(nameof(Vehicles))]
        public void RearAxle_DoesNotSlideSideways(Vehicle vehicle)
        {
            var slides = new List<double>();
            Drive(vehicle, (before, after, _) =>
            {
                double axle = VehicleMotion.RearAxleOf(vehicle.Type);
                MapPoint from = before.Local(-axle, 0);
                MapPoint to = after.Local(-axle, 0);
                double heading = (before.HeadingDegrees + RoadTraffic.AngleBetween(before.HeadingDegrees, after.HeadingDegrees) / 2) * Math.PI / 180;
                slides.Add(Math.Abs((to.X - from.X) * Math.Cos(heading) - (to.Z - from.Z) * Math.Sin(heading)) / Step);
            });

            slides.Sort();
            Assert.That(slides[slides.Count * 95 / 100], Is.LessThan(0.3), "Meter pro Sekunde quer, fast immer");
            Assert.That(slides[slides.Count - 1], Is.LessThan(1.2), "Meter pro Sekunde quer, höchstens");
        }

        [TestCaseSource(nameof(Vehicles))]
        public void Vehicle_NeitherJumpsForward_NorStopsDead(Vehicle vehicle)
        {
            double last = 0;
            Drive(vehicle, (before, after, isNewTrip) =>
            {
                double speed = _traffic.MotionOf(vehicle.Id).Speed;
                if (!isNewTrip && _traffic.IsMoving(vehicle.Id))
                {
                    Assert.That((speed - last) / Step, Is.LessThan(VehicleMotion.Pull(vehicle.Type) + 0.01));
                    Assert.That((last - speed) / Step, Is.LessThan(12));
                }

                last = speed;
            });
        }

        [Test]
        public void HeavyTruck_PullsAwaySlowerThanPatrolCar()
        {
            double Reached(Vehicle vehicle)
            {
                var motion = new VehicleMotion();
                for (int i = 0; i < 30; i++)
                    motion.Approach(20, vehicle.Type, 1, Step);
                return motion.Speed;
            }

            Assert.That(Reached(StarterFleet.Engine), Is.LessThan(Reached(PoliceService.Patrol1) * 0.8));
        }

        /// <summary>Früher setzte jedes Fahrzeug alle 20 Sekunden grundlos sieben Meter zurück.</summary>
        [Test]
        public void Vehicle_OnAFreeRoad_NeverStopsBeforeItsGoal()
        {
            _traffic.Add(StarterFleet.Engine, StarterDistrict.Bay1, _layout.Stations[0].BayHeading);
            string id = StarterFleet.Engine.Id;
            _traffic.TryMove(id, new MapPoint(-120, -56));
            for (int i = 0; i < 40; i++)
                _traffic.Advance(Step);
            while (_traffic.IsMoving(id))
            {
                double left = _traffic.PoseOf(id).Position.DistanceTo(_traffic.RemainingPath(id).Last());
                Assert.That(left < 5 || _traffic.MotionOf(id).Speed > 1, $"steht {left:0} m vor dem Ziel");
                _traffic.Advance(Step);
            }
        }

        [Test]
        public void Vehicle_SignalsBeforeTurning()
        {
            _traffic.Add(StarterFleet.Engine, StarterDistrict.Bay1, _layout.Stations[0].BayHeading);
            string id = StarterFleet.Engine.Id;
            _traffic.TryMove(id, new MapPoint(50, 67));
            bool signalledLeft = false;
            while (_traffic.IsMoving(id))
            {
                // Auf der Nordstraße nach Osten, an der Kreuzung bei X = 50 geht es links nach Norden.
                MapPoint place = _traffic.PoseOf(id).Position;
                if (Math.Abs(place.Z - 20.6) < 0.5 && place.X > 28 && place.X < 38)
                    signalledLeft |= _traffic.MotionOf(id).Signal == -1;
                _traffic.Advance(Step);
            }

            Assert.That(signalledLeft, Is.True);
            Assert.That(_traffic.MotionOf(id).Signal, Is.Zero);
        }

        private void Drive(Vehicle vehicle, Action<VehiclePose, VehiclePose, bool> afterStep)
        {
            _traffic.Add(vehicle, StarterDistrict.Bay1, _layout.Stations[0].BayHeading);
            foreach (MapPoint target in Targets.Append(_traffic.HomeOf(vehicle.Id)))
            {
                Assert.That(_traffic.TryMove(vehicle.Id, target), Is.True);
                for (int i = 0; i < 1200 && _traffic.IsMoving(vehicle.Id); i++)
                {
                    _traffic.Advance(Step);
                    afterStep(_traffic.PreviousPoseOf(vehicle.Id), _traffic.PoseOf(vehicle.Id), i == 0);
                }

                Assert.That(_traffic.IsMoving(vehicle.Id), Is.False);
            }
        }
    }
}
