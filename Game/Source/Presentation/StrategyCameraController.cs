using FireCommand.Application.CameraControl;
using FireCommand.Game.Settings;
using Godot;

namespace FireCommand.Game.Presentation;

/// <summary>Überträgt Maus und Tastatur auf die Strategiekamera, auch während der Pause.</summary>
public partial class StrategyCameraController : Camera3D
{
    private const float PitchDegrees = 50;
    private const float DegreesPerPixel = 0.25f;
    private const float EdgePixels = 12;

    private StrategyCamera _camera;
    private GameSettings _settings;
    private bool _pointerInWindow;

    public void Initialize(StrategyCamera camera, GameSettings settings)
    {
        _settings = settings;
        _camera = camera;
        Fov = 60;
        Near = 1;
        Far = 600;
        ProcessMode = ProcessModeEnum.Always;
        ApplyTransform();
    }

    public override void _Notification(int what)
    {
        if (what == NotificationWMMouseEnter) _pointerInWindow = true;
        if (what == NotificationWMMouseExit) _pointerInWindow = false;
    }

    public override void _UnhandledInput(InputEvent input)
    {
        switch (input)
        {
            case InputEventMouseMotion motion when (motion.ButtonMask & MouseButtonMask.Middle) != 0:
                _camera.Rotate(motion.Relative.X * DegreesPerPixel);
                break;
            case InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.WheelUp }:
                _camera.Zoom(1);
                break;
            case InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.WheelDown }:
                _camera.Zoom(-1);
                break;
        }
    }

    public override void _Process(double delta)
    {
        Vector2 pan = KeyboardPan();
        if (_settings.EdgeScrolling && _pointerInWindow && !Input.IsMouseButtonPressed(MouseButton.Middle))
            pan += EdgePan();

        pan = pan.LimitLength();
        double step = _camera.Distance * delta;
        _camera.Pan(pan.X * step, pan.Y * step);
        ApplyTransform();
    }

    private static Vector2 KeyboardPan()
    {
        var pan = Vector2.Zero;
        if (Input.IsPhysicalKeyPressed(Key.W) || Input.IsPhysicalKeyPressed(Key.Up)) pan.Y += 1;
        if (Input.IsPhysicalKeyPressed(Key.S) || Input.IsPhysicalKeyPressed(Key.Down)) pan.Y -= 1;
        if (Input.IsPhysicalKeyPressed(Key.D) || Input.IsPhysicalKeyPressed(Key.Right)) pan.X += 1;
        if (Input.IsPhysicalKeyPressed(Key.A) || Input.IsPhysicalKeyPressed(Key.Left)) pan.X -= 1;
        return pan;
    }

    private Vector2 EdgePan()
    {
        Vector2 pointer = GetViewport().GetMousePosition();
        Vector2 size = GetViewport().GetVisibleRect().Size;
        var pan = Vector2.Zero;
        if (pointer.X <= EdgePixels) pan.X -= 1;
        if (pointer.X >= size.X - EdgePixels) pan.X += 1;
        if (pointer.Y <= EdgePixels) pan.Y += 1;
        if (pointer.Y >= size.Y - EdgePixels) pan.Y -= 1;
        return pan;
    }

    private void ApplyTransform()
    {
        Basis basis = Basis.FromEuler(new Vector3(
            -Mathf.DegToRad(PitchDegrees), -Mathf.DegToRad((float)_camera.YawDegrees), 0));
        Transform = new Transform3D(basis, _camera.Focus.ToWorld() + basis.Z * (float)_camera.Distance);
    }
}
