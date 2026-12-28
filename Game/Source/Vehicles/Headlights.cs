using Godot;

namespace FireCommand.Game.Vehicles;

/// <summary>Abblendlicht eines Fahrzeugs: ein Kegel auf der Straße und zwei helle Punkte an der Front.</summary>
public partial class Headlights : Node3D
{
    private static readonly Color Light = new(1f, 0.95f, 0.84f);

    private static readonly StandardMaterial3D Glow = new()
    {
        AlbedoColor = Light, EmissionEnabled = true, Emission = Light, EmissionEnergyMultiplier = 6
    };

    /// <param name="front">Abstand der Front von der Fahrzeugmitte. Fahrzeuge blicken nach -Z.</param>
    public static Headlights Create(float front, float height)
    {
        var lights = new Headlights { Visible = false };
        lights.AddChild(new SpotLight3D
        {
            Position = new Vector3(0, height + 0.5f, -front),
            RotationDegrees = new Vector3(-9, 0, 0),
            LightColor = Light,
            LightEnergy = 7,
            SpotRange = 26,
            SpotAngle = 33,
            SpotAngleAttenuation = 0.8f,
            SpotAttenuation = 0.9f
        });
        foreach (float side in new[] { -0.72f, 0.72f })
        {
            lights.AddChild(new MeshInstance3D
            {
                Mesh = new SphereMesh { Radius = 0.09f, Height = 0.18f, RadialSegments = 8, Rings = 4, Material = Glow },
                Position = new Vector3(side, height, -front),
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            });
        }

        return lights;
    }
}
