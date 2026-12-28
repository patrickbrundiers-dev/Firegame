using System.Collections.Generic;
using Godot;

namespace FireCommand.Game.Presentation;

/// <summary>Kleines Menü an der Mausposition mit den möglichen Aufträgen für ein Ziel.</summary>
public partial class ContextMenu : PanelContainer
{
    private readonly VBoxContainer _list = new();

    public ContextMenu()
    {
        Visible = false;
        ProcessMode = ProcessModeEnum.Always;
        Theme = UiStyle.CreateTooltipTheme();
        AddChild(_list);
    }

    public void Open(Vector2 position, IEnumerable<CommandEntry> entries)
    {
        UiStyle.Clear(_list);

        foreach (CommandEntry entry in entries)
        {
            Button button = UiStyle.AddButton(_list, entry.Text, () =>
            {
                Close();
                entry.Run();
            });
            button.Alignment = HorizontalAlignment.Left;
            button.Disabled = !entry.IsPossible;
            if (entry.Obstacle is { } reason)
                button.TooltipText = CommandHud.Describe(reason);
        }

        Visible = true;
        Size = Vector2.Zero;
        Vector2 space = GetViewportRect().Size - GetCombinedMinimumSize();
        Position = position.Clamp(Vector2.Zero, space);
    }

    public void Close() => Visible = false;
}
