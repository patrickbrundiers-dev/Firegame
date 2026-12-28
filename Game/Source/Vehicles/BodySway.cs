using FireCommand.Application.Vehicles;
using Godot;

namespace FireCommand.Game.Vehicles;

/// <summary>Federung: Der Aufbau taucht beim Bremsen ein, hebt sich beim Anfahren und neigt sich in Kurven nach außen.</summary>
public sealed class BodySway
{
    /// <summary>Neigung in Bogenmaß je m/s².</summary>
    private const float PitchPerAcceleration = 0.0075f;
    private const float RollPerAcceleration = 0.011f;
    private const float MostTilt = 0.05f;
    private const float Damping = 0.4f;
    private const float LongestStep = 1f / 30;

    private readonly float _stiffness;
    private readonly float _softness;
    private Vector2 _tilt;
    private Vector2 _rate;

    /// <param name="isHeavy">Lastwagen schaukeln langsamer und weiter als Autos.</param>
    public BodySway(bool isHeavy)
    {
        _stiffness = isHeavy ? 5.5f : 8.5f;
        _softness = isHeavy ? 1 : 0.8f;
    }

    /// <summary>Drehung des Aufbaus nach dem vergangenen Zeitstück.</summary>
    public Vector3 Advance(VehicleMotion motion, double simulationStep, double delta)
    {
        float direction = motion.IsReversing ? -1 : 1;
        float sideways = (float)(motion.Speed * Mathf.DegToRad(motion.TurnPerStep) / simulationStep) * direction;
        var wanted = new Vector2(
            Mathf.Clamp((float)motion.Acceleration * direction * PitchPerAcceleration * _softness, -MostTilt, MostTilt),
            Mathf.Clamp(sideways * RollPerAcceleration * _softness, -MostTilt, MostTilt));
        for (float left = Mathf.Min((float)delta, 0.5f); left > 0; left -= LongestStep)
        {
            float step = Mathf.Min(left, LongestStep);
            _rate += ((wanted - _tilt) * _stiffness * _stiffness - _rate * 2 * Damping * _stiffness) * step;
            _tilt += _rate * step;
        }

        return new Vector3(_tilt.X, 0, _tilt.Y);
    }
}
