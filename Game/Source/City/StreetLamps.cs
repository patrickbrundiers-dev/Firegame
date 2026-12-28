using System.Collections.Generic;
using System.Linq;
using Godot;

namespace FireCommand.Game.City;

/// <summary>Licht aller Straßenlaternen. Es brennt nur im Dunkeln und nur in der Nähe der Kamera.</summary>
public partial class StreetLamps : Node3D
{
    private const string NodeName = "Laternenlicht";
    private const float FullEnergy = 5.5f;
    private const float VisibleDistance = 190;

    private static readonly Color Warm = new(1f, 0.74f, 0.46f);

    /// <summary>Leuchte am Ende des Auslegers.</summary>
    private static readonly Vector3 Head = new(0, 6.6f, -1.45f);

    private readonly List<SpotLight3D> _lights = new();
    private StandardMaterial3D _glow;

    /// <param name="places">Fuß und Drehung jeder Laterne.</param>
    public static StreetLamps Create(IEnumerable<Transform3D> places)
    {
        List<Transform3D> all = places.ToList();
        var lamps = new StreetLamps { Name = NodeName, Visible = false };
        foreach (Transform3D place in all)
        {
            var light = new SpotLight3D
            {
                Transform = new Transform3D(new Basis(Vector3.Right, -Mathf.Pi / 2), place * Head),
                LightColor = Warm,
                SpotRange = 17,
                SpotAngle = 66,
                SpotAngleAttenuation = 0.7f,
                SpotAttenuation = 0.8f,
                LightSpecular = 0.5f,
                DistanceFadeEnabled = true,
                DistanceFadeBegin = VisibleDistance * 0.75f,
                DistanceFadeLength = VisibleDistance * 0.25f
            };
            lamps._lights.Add(light);
            lamps.AddChild(light);
        }

        lamps.AddGlow(all);
        return lamps;
    }

    public static StreetLamps In(Node3D city) => (StreetLamps)city.FindChild(NodeName, true, false);

    /// <param name="night">0 aus, 1 volle Helligkeit.</param>
    public void Show(float night)
    {
        Visible = night > 0.02f;
        if (!Visible)
            return;

        foreach (SpotLight3D light in _lights)
            light.LightEnergy = FullEnergy * night;
        _glow.EmissionEnergyMultiplier = 5 * night;
    }

    /// <summary>Leuchtende Scheibe unter jeder Leuchte, denn die Modelle selbst leuchten nur schwach.</summary>
    private void AddGlow(IReadOnlyList<Transform3D> places)
    {
        _glow = new StandardMaterial3D { AlbedoColor = Warm, EmissionEnabled = true, Emission = Warm };
        var multi = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            Mesh = new BoxMesh { Size = new Vector3(0.24f, 0.14f, 0.52f), Material = _glow },
            InstanceCount = places.Count
        };
        for (int i = 0; i < places.Count; i++)
            multi.SetInstanceTransform(i, places[i].TranslatedLocal(Head + Vector3.Up * 0.09f));
        AddChild(new MultiMeshInstance3D { Multimesh = multi, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
    }
}
