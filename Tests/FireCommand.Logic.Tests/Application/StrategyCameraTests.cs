using System;
using FireCommand.Application.CameraControl;
using FireCommand.Domain.World;
using NUnit.Framework;

namespace FireCommand.Application.Tests
{
    public sealed class StrategyCameraTests
    {
        private static StrategyCamera Create() => new StrategyCamera(new MapArea(new MapPoint(0, 0), 200, 100), 10, 80);

        [TestCase(0, 0, 5)]
        [TestCase(90, 5, 0)]
        [TestCase(180, 0, -5)]
        public void PanForward_FollowsViewDirection(double yaw, double expectedX, double expectedZ)
        {
            StrategyCamera camera = Create();
            camera.Rotate(yaw);
            camera.Pan(0, 5);

            Assert.That(camera.Focus.X, Is.EqualTo(expectedX).Within(1e-9));
            Assert.That(camera.Focus.Z, Is.EqualTo(expectedZ).Within(1e-9));
        }

        [Test]
        public void PanRight_IsPerpendicularToView()
        {
            StrategyCamera camera = Create();
            camera.Rotate(90);
            camera.Pan(5, 0);

            Assert.That(camera.Focus.X, Is.EqualTo(0).Within(1e-9));
            Assert.That(camera.Focus.Z, Is.EqualTo(-5).Within(1e-9));
        }

        [Test]
        public void Focus_NeverLeavesMap()
        {
            StrategyCamera camera = Create();
            camera.Pan(9999, -9999);

            Assert.That(camera.Focus.X, Is.EqualTo(100));
            Assert.That(camera.Focus.Z, Is.EqualTo(-50));
        }

        [Test]
        public void Zoom_StaysWithinLimits()
        {
            StrategyCamera camera = Create();
            camera.Zoom(1000);
            Assert.That(camera.Distance, Is.EqualTo(10));
            camera.Zoom(-1000);
            Assert.That(camera.Distance, Is.EqualTo(80));
        }

        [Test]
        public void Rotate_WrapsAround()
        {
            StrategyCamera camera = Create();
            camera.Rotate(-90);
            Assert.That(camera.YawDegrees, Is.EqualTo(270));
            camera.Rotate(100);
            Assert.That(camera.YawDegrees, Is.EqualTo(10));
        }

        [Test]
        public void InvalidLimits_AreRejected()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new StrategyCamera(new MapArea(new MapPoint(0, 0), 0, 100), 10, 80));
            Assert.Throws<ArgumentOutOfRangeException>(() => new StrategyCamera(new MapArea(new MapPoint(0, 0), 200, 100), 80, 10));
        }
    }
}
