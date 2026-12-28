using System;
using System.Collections.Generic;
using System.Linq;
using FireCommand.Application.Dispatch;
using FireCommand.Application.Vehicles;
using FireCommand.Domain.Incidents;
using FireCommand.Domain.World;
using FireCommand.Game.City;
using FireCommand.Game.Settings;
using Godot;

namespace FireCommand.Game.Vehicles;

/// <summary>Autos der Anwohner auf den Straßen, mit ihrer Fahrweise aus <see cref="CivilTraffic"/>.</summary>
public partial class CivilTrafficView : Node3D
{
    private const ulong Seed = 20270;

    private readonly List<PrivateCarNode> _cars = new();
    private ControlCenter _center;
    private RoadTraffic _vehicles;
    private TrafficSignals _signals;
    private double _step;

    public CivilTraffic Traffic { get; private set; }

    /// <summary>Ampeln vor den Feuerwachen.</summary>
    public IReadOnlyList<StationSignal> StationSignals { get; private set; }

    /// <param name="signals">Ampeln der Stadt.</param>
    /// <param name="people">Einsatzkräfte, vor denen Autos anhalten.</param>
    /// <param name="step">Sekunden je Schritt der Simulation.</param>
    public static CivilTrafficView Create(
        CityLayout layout, RoadTraffic traffic, ControlCenter center, TrafficSignals signals, Func<IEnumerable<MapPoint>> people, GraphicsQuality quality, double step)
    {
        var civil = new CivilTraffic(layout.Roads, traffic, CountFor(quality), Seed) { MayEnter = signals.MayEnter, People = people };
        traffic.SpeedLimitOf = civil.SpeedBehindCars;
        var view = new CivilTrafficView { Name = "Zivilverkehr", Traffic = civil, _center = center, _step = step, _vehicles = traffic, _signals = signals, StationSignals = StationSignal.CreateAll(layout) };
        civil.Holds = () => view.StationSignals.Where(signal => signal.Phase != StationSignalPhase.Dark).SelectMany(signal => signal.StopLines);
        for (int i = 0; i < civil.Count; i++)
        {
            PrivateCarNode car = PrivateCarNode.Create("civil." + i, i * 7 + i / 5);
            car.DropLightCone();
            view._cars.Add(car);
            view.AddChild(car);
        }

        return view;
    }

    /// <summary>Ein Schritt der Simulation.</summary>
    public void Advance()
    {
        foreach (StationSignal signal in StationSignals)
        {
            signal.Advance(_vehicles, _step);
            _signals.ShowStation(signal.StationId, signal.Phase);
        }

        // Bei einem Notfall im Haus bleibt die Straße offen, bei allen anderen Einsätzen ist sie dicht.
        Traffic.Close(_center.Reported.Select(operations => operations.Incident)
            .Where(incident => incident.Phase == IncidentPhase.Active && !incident.Scenario.IsMedical)
            .Select(incident => incident.Entrance).ToList());
        Traffic.Advance(_step);
    }

    /// <param name="fraction">Anteil zwischen vorheriger und aktueller Lage.</param>
    public void Show(double fraction, bool isDark, double delta)
    {
        for (int i = 0; i < _cars.Count; i++)
        {
            _cars[i].ShowPose(Traffic.PreviousPoseOf(i), Traffic.PoseOf(i), fraction);
            _cars[i].ShowMotion(Traffic.MotionOf(i), _step, isDark, delta);
            _cars[i].ShowHeadlights(isDark);
        }
    }

    private static int CountFor(GraphicsQuality quality) => quality switch
    {
        GraphicsQuality.High => 18,
        GraphicsQuality.Medium => 13,
        _ => 8
    };
}
