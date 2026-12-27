using UnityEngine;
using UnityEngine.AI;

namespace FireCommand.Infrastructure.Navigation
{
    public enum WalkState
    {
        Idle,
        Moving,
        Arrived,
        Unreachable
    }

    /// <summary>Bewegt eine Person über das NavMesh und meldet, ob das Ziel erreichbar ist.</summary>
    [RequireComponent(typeof(NavMeshAgent))]
    public sealed class NavMeshWalker : MonoBehaviour
    {
        private const float SnapDistance = 1.5f;
        private const float StuckSeconds = 3f;
        private const float MinProgressMeters = 0.25f;

        private NavMeshAgent _agent;
        private Vector3 _lastProgressPosition;
        private float _secondsWithoutProgress;

        public WalkState State { get; private set; }

        private void Awake()
        {
            _agent = GetComponent<NavMeshAgent>();
        }

        /// <returns>false, wenn kein vollständiger Weg zum Ziel existiert.</returns>
        public bool MoveTo(Vector3 target)
        {
            var path = new NavMeshPath();
            bool reachable = _agent.isOnNavMesh
                && NavMesh.SamplePosition(target, out NavMeshHit hit, SnapDistance, _agent.areaMask)
                && _agent.CalculatePath(hit.position, path)
                && path.status == NavMeshPathStatus.PathComplete;

            if (!reachable)
            {
                Stop(WalkState.Unreachable);
                return false;
            }

            _agent.SetPath(path);
            _lastProgressPosition = transform.position;
            _secondsWithoutProgress = 0;
            State = WalkState.Moving;
            return true;
        }

        private void Update()
        {
            if (State != WalkState.Moving || _agent.pathPending)
                return;

            if (_agent.remainingDistance <= _agent.stoppingDistance + 0.1f)
            {
                Stop(WalkState.Arrived);
                return;
            }

            if (Vector3.Distance(transform.position, _lastProgressPosition) >= MinProgressMeters)
            {
                _lastProgressPosition = transform.position;
                _secondsWithoutProgress = 0;
                return;
            }

            _secondsWithoutProgress += Time.deltaTime;
            if (_secondsWithoutProgress >= StuckSeconds)
                Stop(WalkState.Unreachable);
        }

        private void Stop(WalkState state)
        {
            if (_agent.isOnNavMesh)
                _agent.ResetPath();
            State = state;
        }
    }
}
