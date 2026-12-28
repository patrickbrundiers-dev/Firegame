using System.Collections.Generic;
using Godot;

namespace FireCommand.Game.City;

/// <summary>
/// Veränderlicher Wert vieler Materialien. Der Name wird nur einmal angelegt und ein Wert nur übergeben, wenn er sich
/// sichtbar ändert. Sonst entstehen in jedem Bild Tausende Namen, und das Aufräumen lässt das Spiel stocken.
/// </summary>
public sealed class ShaderValue
{
    private const float SmallestChange = 0.002f;

    private readonly StringName _name;

    public ShaderValue(string name) => _name = name;

    /// <param name="last">Zuletzt übergebene Werte dieses Materials.</param>
    public void Set(ShaderMaterial material, Dictionary<ShaderValue, float> last, float value)
    {
        if (last.TryGetValue(this, out float before) && Mathf.Abs(before - value) < SmallestChange && (value != 0 || before == 0))
            return;

        last[this] = value;
        material.SetShaderParameter(_name, value);
    }
}
