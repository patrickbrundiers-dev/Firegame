using System;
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
        AddChild(_list);
    }

    public void Open(Vector2 position, params (string Text, Action Run)[] entries)
    {
        foreach (Node old in _list.GetChildren())
        {
            _list.RemoveChild(old);
            old.QueueFree();
        }

        foreach ((string text, Action run) in entries)
        {
            var button = new Button { Text = text, FocusMode = FocusModeEnum.None, Alignment = HorizontalAlignment.Left };
            button.Pressed += () =>
            {
                Close();
                run();
            };
            _list.AddChild(button);
        }

        Visible = true;
        Size = Vector2.Zero;
        Vector2 space = GetViewportRect().Size - GetCombinedMinimumSize();
        Position = position.Clamp(Vector2.Zero, space);
    }

    public void Close() => Visible = false;
}
