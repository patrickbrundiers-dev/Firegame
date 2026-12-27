using System;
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
        AddChild(_list);
    }

    public void Open(Vector2 position, IEnumerable<(string Text, Action Run)> entries)
    {
        UiStyle.Clear(_list);

        foreach ((string text, Action run) in entries)
        {
            Button button = UiStyle.AddButton(_list, text, () =>
            {
                Close();
                run();
            });
            button.Alignment = HorizontalAlignment.Left;
        }

        Visible = true;
        Size = Vector2.Zero;
        Vector2 space = GetViewportRect().Size - GetCombinedMinimumSize();
        Position = position.Clamp(Vector2.Zero, space);
    }

    public void Close() => Visible = false;
}
