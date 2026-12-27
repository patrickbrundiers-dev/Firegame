using System;
using FireCommand.Domain.World;
using NUnit.Framework;

namespace FireCommand.Domain.Tests
{
    public sealed class RoadGraphTests
    {
        private static RoadGraph Triangle()
        {
            var roads = new RoadGraph();
            roads.AddNode("a", new MapPoint(0, 0));
            roads.AddNode("b", new MapPoint(30, 40));
            roads.AddNode("c", new MapPoint(3, 4));
            roads.AddNode("island", new MapPoint(99, 99));
            roads.Connect("a", "b");
            return roads;
        }

        [Test]
        public void FindRoute_PrefersShorterDistance_OverFewerNodes()
        {
            var roads = new RoadGraph();
            roads.AddNode("a", new MapPoint(0, 0));
            roads.AddNode("detour", new MapPoint(0, 100));
            roads.AddNode("m1", new MapPoint(10, 0));
            roads.AddNode("m2", new MapPoint(20, 0));
            roads.AddNode("b", new MapPoint(30, 0));
            roads.Connect("a", "detour");
            roads.Connect("detour", "b");
            roads.Connect("a", "m1");
            roads.Connect("m1", "m2");
            roads.Connect("m2", "b");

            Assert.That(roads.FindRoute("a", "b"), Is.EqualTo(new[] { "a", "m1", "m2", "b" }));
        }

        [Test]
        public void FindRoute_WorksInBothDirections()
        {
            Assert.That(Triangle().FindRoute("b", "a"), Is.EqualTo(new[] { "b", "a" }));
        }

        [Test]
        public void FindRoute_IsEmpty_WhenNotConnected()
        {
            Assert.That(Triangle().FindRoute("a", "island"), Is.Empty);
        }

        [Test]
        public void FindRoute_ToStart_ContainsOnlyStart()
        {
            Assert.That(Triangle().FindRoute("a", "a"), Is.EqualTo(new[] { "a" }));
        }

        [Test]
        public void InvalidInput_IsRejected()
        {
            RoadGraph roads = Triangle();
            Assert.Throws<ArgumentException>(() => roads.AddNode("a", new MapPoint(1, 1)));
            Assert.Throws<ArgumentException>(() => roads.Connect("a", "unknown"));
            Assert.Throws<ArgumentException>(() => roads.Connect("a", "a"));
            Assert.Throws<ArgumentException>(() => roads.Connect("b", "a"));
            Assert.Throws<ArgumentException>(() => roads.FindRoute("a", null));
        }
    }
}
