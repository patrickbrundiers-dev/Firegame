using FireCommand.Application.CameraControl;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FireCommand.Presentation
{
    /// <summary>
    /// Überträgt Maus und Tastatur auf die Strategiekamera. Nutzt unskalierte Zeit,
    /// damit die Kamera auch während der Pause bedienbar bleibt.
    /// </summary>
    public sealed class StrategyCameraController : MonoBehaviour
    {
        [SerializeField] private float pitchDegrees = 50f;
        [SerializeField] private float rotateDegreesPerPixel = 0.25f;
        [SerializeField] private float edgePixels = 12f;

        private StrategyCamera _camera;

        public void Initialize(StrategyCamera strategyCamera)
        {
            _camera = strategyCamera;
            ApplyTransform();
        }

        private void LateUpdate()
        {
            if (_camera == null)
                return;

            Mouse mouse = Mouse.current;
            Vector2 pan = KeyboardPan();

            if (mouse != null && UnityEngine.Application.isFocused)
            {
                if (mouse.middleButton.isPressed)
                    _camera.Rotate(mouse.delta.ReadValue().x * rotateDegreesPerPixel);
                else
                    pan += EdgePan(mouse.position.ReadValue());

                float scroll = mouse.scroll.ReadValue().y;
                if (scroll != 0)
                    _camera.Zoom(Mathf.Sign(scroll));
            }

            pan = Vector2.ClampMagnitude(pan, 1f);
            float metersPerSecond = (float)_camera.Distance;
            float step = metersPerSecond * Time.unscaledDeltaTime;
            _camera.Pan(pan.x * step, pan.y * step);
            ApplyTransform();
        }

        private static Vector2 KeyboardPan()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null)
                return Vector2.zero;

            var pan = Vector2.zero;
            if (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed) pan.y += 1;
            if (keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed) pan.y -= 1;
            if (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed) pan.x += 1;
            if (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed) pan.x -= 1;
            return pan;
        }

        private Vector2 EdgePan(Vector2 pointer)
        {
            bool outside = pointer.x < 0 || pointer.y < 0 || pointer.x > Screen.width || pointer.y > Screen.height;
            if (outside)
                return Vector2.zero;

            var pan = Vector2.zero;
            if (pointer.x <= edgePixels) pan.x -= 1;
            if (pointer.x >= Screen.width - edgePixels) pan.x += 1;
            if (pointer.y <= edgePixels) pan.y -= 1;
            if (pointer.y >= Screen.height - edgePixels) pan.y += 1;
            return pan;
        }

        private void ApplyTransform()
        {
            var focus = new Vector3((float)_camera.Focus.X, 0, (float)_camera.Focus.Z);
            Quaternion rotation = Quaternion.Euler(pitchDegrees, (float)_camera.YawDegrees, 0);
            transform.SetPositionAndRotation(
                focus - rotation * Vector3.forward * (float)_camera.Distance, rotation);
        }
    }
}
