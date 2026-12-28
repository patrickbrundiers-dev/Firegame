using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace FireCommand.Game.Tests;

/// <summary>Kontrollbilder der Menüs. Aufruf mit -- --bild=Pfad.</summary>
public partial class MenuPreview : SceneTest
{
    private MainScene _main;
    private int _count;

    protected override async Task Prepare()
    {
        _main = new MainScene { SaveDirectory = "user://vorschau", SettingsPath = "user://vorschau.cfg" };
        AddChild(_main);
        await Frames(4);
    }

    protected override async Task Run()
    {
        await Shot();
        foreach (string page in new[] { "Einstellungen", "Hilfe" })
        {
            await PressMenu(page);
            await Shot();
            await Press(Key.Escape);
        }

        await PressMenu("Neue Feuerwehr");
        await Shot();
        await PressMenu("Menü");
        await Shot();
    }

    private async Task PressMenu(string text)
    {
        Button button = _main.FindChildren("*", nameof(Button), true, false).Cast<Button>().First(b => b.IsVisibleInTree() && b.Text == text);
        await Click(button.GetGlobalRect().GetCenter(), MouseButton.Left);
    }

    private async Task Shot()
    {
        await Frames(3);
        string path = OS.GetCmdlineUserArgs().First(a => a.StartsWith("--bild=")).Split('=')[1];
        GetViewport().GetTexture().GetImage().SavePng($"{path}{_count++}.png");
    }
}
