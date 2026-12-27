using FireCommand.Application.CameraControl;
using FireCommand.Domain.World;
using FireCommand.Infrastructure.Navigation;
using FireCommand.Presentation;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;

namespace FireCommand.Bootstrap
{
    /// <summary>
    /// Setzt die Phase-1-Testszene zusammen: Stadtgebiet, NavMesh, Kamera und eine Testfigur.
    /// Rechtsklick schickt die Figur los, Leertaste pausiert.
    /// </summary>
    public sealed class DistrictTestScene : MonoBehaviour
    {
        [SerializeField] private Camera sceneCamera;
        [SerializeField] private Material baseMaterial;

        private NavMeshDataInstance _navMesh;
        private NavMeshWalker _walker;
        private float _smoothedFrameSeconds;

        private void Start()
        {
            CityLayout layout = StarterDistrict.Create();
            Transform city = new GreyboxCityBuilder(baseMaterial).Build(layout);

            var bounds = new Bounds(Vector3.zero, new Vector3((float)layout.Width, 60, (float)layout.Depth));
            _navMesh = RuntimeNavMesh.Build(city, bounds);

            MapPoint station = layout.Roads.PositionOf(layout.Station.RoadNodeId);
            var strategyCamera = new StrategyCamera(layout.Width, layout.Depth, 15, 160);
            strategyCamera.LookAt(station);
            sceneCamera.gameObject.AddComponent<StrategyCameraController>().Initialize(strategyCamera);

            _walker = CreateWalker(new Vector3((float)station.X, 0, (float)station.Z));
        }

        private void OnDestroy()
        {
            _navMesh.Remove();
            Time.timeScale = 1;
        }

        private void Update()
        {
            _smoothedFrameSeconds = _smoothedFrameSeconds <= 0
                ? Time.unscaledDeltaTime
                : Mathf.Lerp(_smoothedFrameSeconds, Time.unscaledDeltaTime, 0.05f);

            Keyboard keyboard = Keyboard.current;
            if (keyboard != null && keyboard.spaceKey.wasPressedThisFrame)
                Time.timeScale = Time.timeScale > 0 ? 0 : 1;

            Mouse mouse = Mouse.current;
            if (mouse != null && mouse.rightButton.wasPressedThisFrame
                && Physics.Raycast(sceneCamera.ScreenPointToRay(mouse.position.ReadValue()), out RaycastHit hit))
            {
                _walker.MoveTo(hit.point);
            }
        }

        private void OnGUI()
        {
            string pause = Time.timeScale > 0 ? "läuft" : "PAUSE";
            float framesPerSecond = _smoothedFrameSeconds > 0 ? 1f / _smoothedFrameSeconds : 0;
            GUI.Box(new Rect(10, 10, 420, 90),
                $"FIRE COMMAND – Testszene Phase 1 ({pause}, {framesPerSecond:0} Bilder/s)\n" +
                $"Testfigur: {Describe(_walker != null ? _walker.State : WalkState.Idle)}\n" +
                "Rechtsklick: gehen | Mausrad: Zoom | Mittlere Taste: drehen\n" +
                "Bildschirmrand oder WASD: verschieben | Leertaste: Pause");
        }

        private NavMeshWalker CreateWalker(Vector3 position)
        {
            GameObject figure = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            figure.name = "Testfigur";
            Destroy(figure.GetComponent<Collider>());
            figure.transform.position = position;
            figure.transform.localScale = new Vector3(0.6f, 0.9f, 0.6f);
            figure.GetComponent<Renderer>().sharedMaterial =
                new Material(baseMaterial) { color = new Color(0.95f, 0.80f, 0.10f) };

            NavMeshAgent agent = figure.AddComponent<NavMeshAgent>();
            agent.baseOffset = 1f;
            agent.speed = 4f;
            agent.acceleration = 12f;
            return figure.AddComponent<NavMeshWalker>();
        }

        private static string Describe(WalkState state)
        {
            switch (state)
            {
                case WalkState.Moving: return "unterwegs";
                case WalkState.Arrived: return "Ziel erreicht";
                case WalkState.Unreachable: return "Ziel nicht erreichbar";
                default: return "wartet";
            }
        }
    }
}
