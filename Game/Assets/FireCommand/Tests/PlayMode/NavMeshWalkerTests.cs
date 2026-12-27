using System.Collections;
using FireCommand.Infrastructure.Navigation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.TestTools;

namespace FireCommand.PlayMode.Tests
{
    public sealed class NavMeshWalkerTests
    {
        private GameObject _ground;
        private GameObject _figure;
        private NavMeshDataInstance _navMesh;
        private NavMeshWalker _walker;

        [SetUp]
        public void SetUp()
        {
            _ground = new GameObject("Boden");
            AddPlatform(new Vector3(0, -0.5f, 0));
            AddPlatform(new Vector3(40, -0.5f, 0));
            Physics.SyncTransforms();
            _navMesh = RuntimeNavMesh.Build(_ground.transform, new Bounds(Vector3.zero, new Vector3(120, 20, 40)));

            _figure = new GameObject("Figur");
            NavMeshAgent agent = _figure.AddComponent<NavMeshAgent>();
            agent.speed = 10;
            agent.acceleration = 50;
            _walker = _figure.AddComponent<NavMeshWalker>();
        }

        [TearDown]
        public void TearDown()
        {
            Object.Destroy(_figure);
            Object.Destroy(_ground);
            _navMesh.Remove();
        }

        [UnityTest]
        public IEnumerator ReachableTarget_IsReached()
        {
            var target = new Vector3(5, 0, 5);
            Assert.That(_walker.MoveTo(target), Is.True);

            float deadline = Time.time + 10;
            while (_walker.State == WalkState.Moving && Time.time < deadline)
                yield return null;

            Assert.That(_walker.State, Is.EqualTo(WalkState.Arrived));
            Assert.That(Vector3.Distance(_figure.transform.position, target), Is.LessThan(0.5f));
        }

        [UnityTest]
        public IEnumerator TargetOnSeparatePlatform_IsReportedUnreachable()
        {
            yield return null;

            Assert.That(_walker.MoveTo(new Vector3(40, 0, 0)), Is.False);
            Assert.That(_walker.State, Is.EqualTo(WalkState.Unreachable));
        }

        private void AddPlatform(Vector3 center)
        {
            GameObject platform = GameObject.CreatePrimitive(PrimitiveType.Cube);
            platform.transform.SetParent(_ground.transform);
            platform.transform.position = center;
            platform.transform.localScale = new Vector3(20, 1, 20);
        }
    }
}
