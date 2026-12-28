using System;
using System.Diagnostics;
using Godot;

namespace FireCommand.Game.Settings;

/// <summary>Schreibt jede Minute die Bildrate ins Protokoll des Spiels, damit sich Ruckeln auf dem Rechner des Spielers nachvollziehen lässt.</summary>
public partial class FrameRateLog : Node
{
    private const double SecondsPerLine = 60;
    private const double HitchMilliseconds = 100;

    private readonly Stopwatch _watch = new();
    private readonly GameSettings _settings;
    private double _milliseconds;
    private double _longest;
    private int _frames;
    private int _hitches;

    // Godot verlangt einen Konstruktor ohne Parameter.
    public FrameRateLog()
    {
    }

    public FrameRateLog(GameSettings settings)
    {
        _settings = settings;
        Name = "Bildrate";
        ProcessMode = ProcessModeEnum.Always;
    }

    public override void _Process(double delta)
    {
        double last = _watch.Elapsed.TotalMilliseconds;
        bool isFirst = !_watch.IsRunning;
        _watch.Restart();
        if (isFirst)
            return;

        _milliseconds += last;
        _longest = Math.Max(_longest, last);
        _frames++;
        if (last > HitchMilliseconds)
            _hitches++;
        if (_milliseconds >= SecondsPerLine * 1000)
            Write();
    }

    public override void _ExitTree()
    {
        if (_frames > 0)
            Write();
    }

    private void Write()
    {
        Vector2I size = GetWindow().Size;
        GD.Print($"Bildrate: {_frames * 1000 / _milliseconds:0} Bilder/s, längstes Bild {_longest:0} ms, {_hitches} Aussetzer, "
            + $"Grafik {_settings.Quality}, {size.X}x{size.Y}, {RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalDrawCallsInFrame)} Zeichenaufrufe, "
            + $"{RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.VideoMemUsed) / 1048576} MB Grafikspeicher");
        (_milliseconds, _longest, _frames, _hitches) = (0, 0, 0, 0);
    }
}
