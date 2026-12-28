using System;
using System.Collections.Generic;
using System.Linq;
using FireCommand.Application.Orders;
using FireCommand.Domain.Orders;
using FireCommand.Domain.World;
using NUnit.Framework;

namespace FireCommand.Application.Tests
{
    public sealed class OrderServiceTests
    {
        private static readonly MapPoint Target = new MapPoint(10, 20);

        private FakeNavigator _navigator;
        private OrderService _orders;
        private List<OrderStatus> _history;

        [SetUp]
        public void SetUp()
        {
            _navigator = new FakeNavigator();
            _orders = new OrderService(_navigator);
            _history = new List<OrderStatus>();
            _orders.StatusChanged += order => _history.Add(order.Status);
        }

        [Test]
        public void SuccessfulMove_PassesThroughWholeLifecycle()
        {
            _orders.Move(new[] { "a" }, Target);
            _orders.Tick(0.1);
            _navigator.States["a"] = MovementState.Arrived;
            _orders.Tick(0.1);

            Assert.That(_history, Is.EqualTo(new[]
            {
                OrderStatus.Validated, OrderStatus.Accepted, OrderStatus.Executing, OrderStatus.Completed
            }));
        }

        [Test]
        public void SquadWithNozzle_LinesUp_WithItsBackToTheHose()
        {
            _orders.Move(new[] { "a", "b" }, Target, new MapPoint(10, 30));
            Assert.That(_orders.LatestOrderOf("a").Target, Is.EqualTo(Target));
            Assert.That(_orders.LatestOrderOf("b").Target.X, Is.EqualTo(10).Within(0.01));
            Assert.That(_orders.LatestOrderOf("b").Target.Z, Is.InRange(18.5, 19.2));
        }

        [Test]
        public void UnreachableTarget_IsReportedBlocked_ThenFailsAfterLimitedRetries()
        {
            _navigator.IsReachable = _ => false;
            _orders.Move(new[] { "a" }, Target);
            Assert.That(Status("a"), Is.EqualTo(OrderStatus.Blocked));

            int attemptsBefore = _navigator.Attempts;
            for (int i = 0; i < 100; i++)
                _orders.Tick(OrderService.SecondsBetweenRetries);

            Assert.That(Status("a"), Is.EqualTo(OrderStatus.Failed));
            Assert.That(_navigator.Attempts - attemptsBefore, Is.EqualTo(OrderService.MaxRetries));
        }

        [Test]
        public void BlockadeOnTheWay_ContinuesWhenPathIsFreeAgain()
        {
            _orders.Move(new[] { "a" }, Target);
            _navigator.States["a"] = MovementState.Blocked;
            _orders.Tick(0.1);
            Assert.That(Status("a"), Is.EqualTo(OrderStatus.Blocked));

            _orders.Tick(OrderService.SecondsBetweenRetries / 2);
            Assert.That(Status("a"), Is.EqualTo(OrderStatus.Blocked));
            _orders.Tick(OrderService.SecondsBetweenRetries / 2);
            Assert.That(Status("a"), Is.EqualTo(OrderStatus.Executing));
        }

        [Test]
        public void NewOrder_CancelsPreviousOne()
        {
            _orders.Move(new[] { "a" }, Target);
            MoveOrder first = _orders.LatestOrderOf("a");
            _orders.Move(new[] { "a" }, new MapPoint(0, 0));

            Assert.That(first.Status, Is.EqualTo(OrderStatus.Cancelled));
            Assert.That(Status("a"), Is.EqualTo(OrderStatus.Executing));
        }

        [Test]
        public void Cancel_StopsOnlyGivenUnits_AndLeavesFinishedOrders()
        {
            _orders.Move(new[] { "a", "b", "c" }, Target);
            _navigator.States["c"] = MovementState.Arrived;
            _orders.Tick(0.1);
            _orders.Cancel(new[] { "a", "c", "without-order" });

            Assert.That(Status("a"), Is.EqualTo(OrderStatus.Cancelled));
            Assert.That(_navigator.States["a"], Is.EqualTo(MovementState.Idle));
            Assert.That(Status("b"), Is.EqualTo(OrderStatus.Executing));
            Assert.That(Status("c"), Is.EqualTo(OrderStatus.Completed));
        }

        [Test]
        public void UnreachableFormationPlace_FallsBackToTarget()
        {
            _navigator.IsReachable = point => point.DistanceTo(Target) < 0.01;
            _orders.Move(new[] { "a", "b" }, Target);

            Assert.That(Status("a"), Is.EqualTo(OrderStatus.Executing));
            Assert.That(_orders.LatestOrderOf("a").Target.DistanceTo(Target), Is.EqualTo(0));
        }

        [TestCase(1)]
        [TestCase(2)]
        [TestCase(6)]
        public void Formation_KeepsDistance_AndIsCenteredOnTarget(int count)
        {
            IReadOnlyList<MapPoint> points = Formation.Around(Target, count);

            Assert.That(points, Has.Count.EqualTo(count));
            Assert.That(points.Average(p => p.X), Is.EqualTo(Target.X).Within(1e-9));
            Assert.That(points.Average(p => p.Z), Is.EqualTo(Target.Z).Within(1e-9));
            for (int i = 0; i < count; i++)
                for (int j = i + 1; j < count; j++)
                    Assert.That(points[i].DistanceTo(points[j]), Is.GreaterThan(1.2));
        }

        [Test]
        public void FinishedOrder_RejectsFurtherChanges()
        {
            var order = new MoveOrder("a", Target);
            Assert.Throws<InvalidOperationException>(() => order.ChangeStatus(OrderStatus.Completed));
            order.ChangeStatus(OrderStatus.Cancelled);
            Assert.Throws<InvalidOperationException>(() => order.ChangeStatus(OrderStatus.Executing));
            Assert.Throws<InvalidOperationException>(() => order.ChangeStatus(OrderStatus.Cancelled));
        }

        private OrderStatus Status(string unitId) => _orders.LatestOrderOf(unitId).Status;

        private sealed class FakeNavigator : IUnitNavigator
        {
            public Dictionary<string, MovementState> States { get; } = new Dictionary<string, MovementState>();

            public Func<MapPoint, bool> IsReachable { get; set; } = _ => true;

            public int Attempts { get; private set; }

            public bool TryMove(string unitId, MapPoint target)
            {
                Attempts++;
                bool reachable = IsReachable(target);
                States[unitId] = reachable ? MovementState.Moving : MovementState.Blocked;
                return reachable;
            }

            public MovementState StateOf(string unitId) => States[unitId];

            public void Stop(string unitId) => States[unitId] = MovementState.Idle;
        }
    }
}
