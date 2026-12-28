using Godot;

namespace FireCommand.Game.City;

/// <summary>Rußschicht über allen Teilen eines Modells. Sie wächst fleckig mit der Stärke des Schadens.</summary>
public static class SootOverlay
{
    private static readonly StringName Strength = "staerke";

    /// <summary>Legt die Schicht über alle Netze unter <paramref name="model"/>.</summary>
    public static ShaderMaterial Cover(Node3D model)
    {
        ShaderMaterial material = Create();
        if (model is MeshInstance3D self)
            self.MaterialOverlay = material;
        foreach (Node node in model.FindChildren("*", nameof(MeshInstance3D), true, false))
            ((MeshInstance3D)node).MaterialOverlay = material;
        return material;
    }

    /// <summary>Legt die Schicht nur über die Wände eines Hauses, ohne Lackblasen und Rost.</summary>
    public static ShaderMaterial CoverWalls(MeshInstance3D shell)
    {
        ShaderMaterial material = Create();
        material.SetShaderParameter("lack", 0f);
        shell.MaterialOverlay = material;
        return material;
    }

    private static ShaderMaterial Create()
    {
        var material = new ShaderMaterial { Shader = GD.Load<Shader>("res://Assets/Shader/russ.gdshader") };
        material.SetShaderParameter("rauschen", GD.Load<Texture2D>("res://Assets/Stadt/rauschen.png"));
        return material;
    }

    /// <param name="strength">0 sauber, 1 vollständig verrußt.</param>
    public static void SetStrength(ShaderMaterial material, float strength) => material.SetShaderParameter(Strength, strength);
}
