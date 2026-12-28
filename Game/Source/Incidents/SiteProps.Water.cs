using System.Linq;
using FireCommand.Domain.Incidents;
using FireCommand.Game.City;
using FireCommand.Game.Units;
using Godot;

namespace FireCommand.Game.Incidents;

/// <summary>Zustände am Fluss, am Bahngleis, im Wald und auf der Landstraße.</summary>
public partial class SiteProps
{
    /// <summary>Wasserspiegel des Flusses.</summary>
    private const float RiverLevel = Landscape.WaterLevel;

    /// <summary>Zeit, in der das Boot zur Person fährt und in der es zurückfährt.</summary>
    private const float WayOut = 0.4f;
    private const float WayBack = 0.62f;

    private const float DiveDown = 0.22f;
    private const float DiveUp = 0.72f;
    private const float WreckLength = 1.85f;

    /// <summary>Weg des Boots vom Ufer über das Podest und die Rampe ins Wasser, bezogen auf die Mitte des Einsatzorts.</summary>
    private static readonly Vector3[] Slide =
    {
        new(0, 0.35f, -1.4f), new(1.4f, 0.4f, -2.6f), new(6.6f, RiverLevel + 0.6f, -2.8f), new(8.6f, RiverLevel + 0.6f, -4.2f), Berth
    };

    private static readonly Vector3 Berth = new(9.4f, RiverLevel, -7.0f);
    private static readonly Vector3 Swimmer = new(-9.5f, RiverLevel, -17.5f);

    /// <summary>So viele Einsatzkräfte des arbeitenden Trupps sind gerade auf oder im Wasser und fehlen am Ufer.</summary>
    public static int CrewOnWater(Incident incident) => (incident.Scenario.Kind, incident.OpenWork?.Kind) switch
    {
        (IncidentKind.RiverRescue, WorkKind.RescueFromWater) => 2,
        (IncidentKind.CarInWater, WorkKind.DiveForPerson) => 1,
        _ => 0
    };

    /// <summary>Punkt auf einer Linie aus geraden Stücken.</summary>
    private static Vector3 Along(Vector3[] way, float share)
    {
        float at = Mathf.Clamp(share, 0, 1) * (way.Length - 1);
        int part = Mathf.Min((int)at, way.Length - 2);
        return way[part].Lerp(way[part + 1], at - part);
    }

    private void BuildRiverRescue()
    {
        FigureModel person = FigureModel.CreateCivilian(_incident.Scenario.Id.Length);
        AddChild(person);
        Node3D boat = SiteModels.CreateBoat();
        AddChild(boat);
        FigureModel[] crew = Enumerable.Range(0, 2).Select(i => FigureModel.CreateFirefighter(false, i * 1.3)).ToArray();
        for (int i = 0; i < crew.Length; i++)
        {
            crew[i].Position = new Vector3(i == 0 ? 0.3f : -0.35f, 0.38f - SeatOfFigure, i == 0 ? 0.75f : -0.55f);
            crew[i].Rotation = new Vector3(0, Mathf.Pi, 0);
            boat.AddChild(crew[i]);
        }

        CpuParticles3D wake = CreateSplash();
        wake.Position = new Vector3(0, 0.05f, SiteModels.BoatLength / 2 + 0.4f);
        boat.AddChild(wake);
        _show = delta =>
        {
            float launched = ProgressOf(WorkKind.LaunchBoat);
            float rescued = ProgressOf(WorkKind.RescueFromWater);
            float wave = 0.05f * Mathf.Sin((float)_seconds * 1.6f);
            boat.Visible = launched > 0;
            bool underway = rescued is > 0 and < 1;
            Vector3 beside = Swimmer + new Vector3(1.5f, 0, 0.4f);
            Vector3 place = launched < 1 ? Along(Slide, launched)
                : rescued < WayOut ? Berth.Lerp(beside, Mathf.SmoothStep(0, 1, rescued / WayOut))
                : rescued < WayBack ? beside
                : beside.Lerp(Berth, Mathf.SmoothStep(0, 1, (rescued - WayBack) / (1 - WayBack)));
            bool returns = rescued >= WayBack;
            Vector3 way = launched < 1 ? Along(Slide, launched + 0.1f) - Along(Slide, launched) : (beside - Berth) * (returns ? -1 : 1);
            boat.Position = place + (launched < 1 ? Vector3.Zero : Vector3.Up * wave);
            float heading = Mathf.Atan2(-way.X, -way.Z);
            boat.Rotation = new Vector3(0, Mathf.LerpAngle(boat.Rotation.Y, heading, delta == 0 ? 1 : 1 - Mathf.Exp(-2.5f * delta)), 0);
            wake.Emitting = underway && (rescued < WayOut || returns);
            foreach (FigureModel figure in crew)
            {
                figure.Visible = underway;
                if (underway)
                    figure.Animate(FigureActivity.SitOnChair, 0, delta);
            }

            // Bis das Boot da ist, hält sich die Person über Wasser. Danach liegt sie zwischen den Sitzbänken.
            person.Visible = rescued < 1 && _incident.Phase != IncidentPhase.Waiting;
            bool isAboard = rescued >= (WayOut + WayBack) / 2;
            if (isAboard)
            {
                person.GlobalTransform = boat.GlobalTransform * new Transform3D(new Basis(Vector3.Right, -Mathf.Pi / 2), new Vector3(0, 0.28f, 0.9f));
                person.Animate(FigureActivity.Lie, 0, delta);
            }
            else
            {
                person.Position = Swimmer + new Vector3(0.6f * Mathf.Sin((float)_seconds * 0.3f), -1.35f + wave, 0);
                person.Animate(FigureActivity.Wave, 0, delta);
            }
        };
    }

    /// <summary>Hüfthöhe einer sitzenden Figur über ihrem Nullpunkt.</summary>
    private const float SeatOfFigure = 0.12f;

    /// <summary>Weiße Gischt hinter dem Boot und über dem Taucher.</summary>
    private static CpuParticles3D CreateSplash()
    {
        CpuParticles3D splash = ParticleFactory.CreateSteam();
        splash.Amount = 24;
        splash.Lifetime = 0.7f;
        splash.InitialVelocityMin = 0.4f;
        splash.InitialVelocityMax = 1.1f;
        splash.EmissionBoxExtents = new Vector3(0.4f, 0.02f, 0.2f);
        splash.ScaleAmountMin = 0.25f;
        splash.ScaleAmountMax = 0.5f;
        return splash;
    }

    /// <summary>Böschung des Flusses, bezogen auf die Mitte des Einsatzorts. Sie fällt vom Ufer bis unter Wasser gleichmäßig ab.</summary>
    private static float BankAt(float z, float edge) => Mathf.Clamp((edge - z) / Landscape.BankWidth, 0, 1.6f) * (RiverLevel - 0.3f);

    private void BuildSunkenCar(float depth)
    {
        float edge = -depth / 2 - 1.2f;
        Vector3 deep = new(0, 0, edge - 7.2f);
        Vector3 ashore = new(0, 0, edge + 0.4f);
        CarModel car = CarModel.Create(CarModel.Paint(new Color(0.42f, 0.44f, 0.46f)), 2);
        AddChild(car);
        Node3D winch = SiteModels.CreateWinch();
        winch.Position = new Vector3(0, 0, depth / 2 + 2.2f);
        AddChild(winch);
        MeshInstance3D rope = SiteModels.CreateRope();
        AddChild(rope);

        FigureModel diver = FigureModel.CreateDiver();
        diver.AddChild(SiteModels.CreateDivingGear());
        AddChild(diver);
        FigureModel driver = FigureModel.CreateCivilian(_incident.Scenario.Id.Length);
        AddChild(driver);
        CpuParticles3D bubbles = CreateSplash();
        AddChild(bubbles);
        _show = delta =>
        {
            float pulled = ProgressOf(WorkKind.PullOutCar);
            Vector3 at = deep.Lerp(ashore, pulled);
            // Vorder- und Hinterachse folgen der Böschung, deshalb kippt der Wagen beim Herausziehen.
            float front = BankAt(at.Z - 1.4f, edge);
            float rear = BankAt(at.Z + 1.4f, edge);
            car.Position = new Vector3(at.X, (front + rear) / 2, at.Z);
            car.Rotation = new Vector3(Mathf.Atan2(front - rear, 2.8f), 0, 0);
            car.Position += Vector3.Up * Mathf.Lerp(FloatingRoof, 0, Mathf.Min(1, pulled * 2));

            Vector3 hook = car.Transform * new Vector3(0, 0.4f, WreckLength);
            Vector3 way = hook - (winch.Position + new Vector3(0, 0.26f, -0.35f));
            winch.Visible = rope.Visible = ProgressOf(WorkKind.DiveForPerson) >= 1;
            rope.Transform = new Transform3D(Basis.LookingAt(way, Vector3.Up).Scaled(new Vector3(1, 1, 1)), hook - way);
            rope.Scale = new Vector3(1, 1, way.Length());

            ShowDiver(diver, driver, bubbles, deep, edge, delta);
        };
    }

    /// <summary>Das Dach des gesunkenen Autos ragt noch knapp aus dem Wasser.</summary>
    private const float FloatingRoof = 0.35f;

    private void ShowDiver(FigureModel diver, FigureModel driver, CpuParticles3D bubbles, Vector3 car, float edge, float delta)
    {
        float dive = ProgressOf(WorkKind.DiveForPerson);
        diver.Visible = dive is > 0 and < DiveDown or > DiveUp and < 1;
        driver.Visible = dive is > DiveUp and < 1;
        bubbles.Emitting = dive is >= DiveDown and <= DiveUp;
        bubbles.Position = new Vector3(1.4f + 0.3f * Mathf.Sin((float)_seconds * 0.7f), RiverLevel + 0.05f, car.Z);
        if (!diver.Visible)
            return;

        var shore = new Vector3(1.5f, 0, edge + 0.8f);
        var beside = new Vector3(1.5f, 0, car.Z);
        bool returns = dive > DiveUp;
        float share = returns ? 1 - (dive - DiveUp) / (1 - DiveUp) : dive / DiveDown;
        Vector3 place = shore.Lerp(beside, share);
        // Am Ufer watet der Taucher, weiter draußen schwimmt er bis zu den Schultern im Wasser.
        place.Y = Mathf.Max(BankAt(place.Z, edge), RiverLevel - 1.3f);
        diver.Position = place;
        diver.Rotation = new Vector3(0, returns ? 0 : Mathf.Pi, 0);
        diver.Animate(returns ? FigureActivity.Carry : FigureActivity.Idle, returns ? 0 : 0.8f, delta);
        if (!returns)
            return;

        driver.GlobalTransform = diver.GlobalTransform * IncidentView.InArms;
        driver.Animate(FigureActivity.BeCarried, 0, delta);
    }

    /// <summary>Zwei Stangen verbinden Fahrdraht und Schiene, eine vor und eine hinter der Lok.</summary>
    private void BuildEarthing(float width)
    {
        Node3D[] rods = { SiteModels.CreateEarthingRod(), SiteModels.CreateEarthingRod() };
        for (int i = 0; i < rods.Length; i++)
        {
            rods[i].Position = new Vector3((i == 0 ? -1 : 1) * (width / 2 + 1.6f), 0, 0);
            AddChild(rods[i]);
        }

        _show = _ =>
        {
            float earthed = ProgressOf(WorkKind.EarthLine);
            for (int i = 0; i < rods.Length; i++)
            {
                // Die Stange wird vom Boden aus aufgerichtet und dann eingehängt.
                float raised = Mathf.Clamp(earthed * 2 - i, 0, 1);
                rods[i].Visible = raised > 0;
                rods[i].Rotation = new Vector3((1 - raised) * 1.35f, 0, 0);
            }
        };
    }

    private void BuildSearch(float width, float depth)
    {
        foreach (float x in new[] { -0.5f, 0, 0.5f })
        {
            foreach (float z in new[] { -0.5f, 0.5f })
            {
                Node3D pole = SiteModels.CreateSearchPole();
                pole.Position = new Vector3(x * width, 0, z * depth);
                AddChild(pole);
                float at = x + 0.5f;
                _show += _ => pole.Visible = ProgressOf(WorkKind.SearchArea) > at * 0.96f;
            }
        }
    }

    /// <summary>Kraftstoff und Kühlwasser laufen unter der Zugmaschine auf die Fahrbahn.</summary>
    private void BuildTruckSpill(float width, float depth)
    {
        BuildOilSpill(width * 0.62f, depth * 1.5f);
        foreach (Node3D trail in GetChildren().OfType<Node3D>().Where(node => node.Name.ToString().StartsWith("Spur", System.StringComparison.Ordinal)))
            trail.Position += new Vector3(-width * 0.12f, 0, depth * 0.75f);
    }

    /// <summary>Die Straßenbahn steht quer vor dem Auto, das sie gerammt hat.</summary>
    private void BuildTramCrash(float width, float depth)
    {
        Node3D tram = Tram.BuildModel();
        tram.Position = new Vector3(TramNose + Tram.HalfLength, 0, 0);
        AddChild(tram);
        BuildSecuredVehicle(width, -depth);
    }

    /// <summary>Abstand der Wagenfront von der Mitte des Einsatzorts.</summary>
    private const float TramNose = 1.05f;
}
