using System.Collections.Generic;
using FireCommand.Application.Incidents;
using FireCommand.Game.City;
using FireCommand.Game.Units;
using Godot;

namespace FireCommand.Game.Incidents;

/// <summary>
/// Steckleiter und Sprungpolster an einem Fenster: Aufrichten oder Aufblasen, der Aufstieg der Einsatzkraft und wie die
/// Person herunterkommt. Verändert die Simulation nie.
/// </summary>
public partial class WindowRescueView : Node3D
{
    /// <summary>Eine angelegte Leiter steht um ein Viertel ihrer Höhe von der Wand entfernt.</summary>
    private const float FootShare = 0.27f;
    private const float FirstRung = 0.28f;
    private const float RungSpacing = 0.28f;
    private const float HalfWidth = 0.21f;
    private const float LengthOfPart = 2.7f;

    /// <summary>Flach liegt die Leiter mit der Spitze vom Haus weg, so tragen die Trupps sie an.</summary>
    private const float LyingAngle = 1.45f;

    /// <summary>Körpermitte hinter den Sprossen, Füße auf der Sprosse.</summary>
    private const float BodyBehindRungs = 0.32f;
    private const float HelperBelow = 1.9f;

    private const float CushionSize = 3.8f;
    private const float CushionHeight = 1.7f;
    private const float CushionFromWall = 2.7f;
    private const float FlatShare = 0.08f;
    private const float HeightOfJump = 0.5f;

    private readonly Node3D _ladder = new() { Name = "Steckleiter", Visible = false };
    private readonly Node3D _cushion = new() { Name = "Sprungpolster", Visible = false };
    private readonly Node3D _parts = new() { Name = "Leiterteile", Visible = false };
    private readonly Node3D _bag = new() { Name = "Packsack", Visible = false };
    private MeshInstance3D _ladderMesh;
    private float _length;
    private Vector3 _foot;
    private Vector3 _top;
    private FirefighterNode _climber;
    private bool _isDone;

    /// <summary>Lage der Person auf dem Weg nach unten, sonst null.</summary>
    public Transform3D? Person { get; private set; }

    /// <summary>Springt die Person, oder steigt sie die Leiter herunter?</summary>
    public bool IsJumping { get; private set; }

    /// <summary>Wo die Person nach der Rettung sitzt. null, solange niemand durch das Fenster gerettet wurde.</summary>
    public Vector3? Landing { get; private set; }

    public static WindowRescueView Create()
    {
        var view = new WindowRescueView { Name = "Fensterrettung" };
        view.AddChild(view._ladder);
        view.AddChild(view._cushion);
        view.AddChild(view._parts);
        view.AddChild(view._bag);
        view._cushion.AddChild(CreateCushion());
        for (int i = 0; i < 2; i++)
        {
            MeshInstance3D part = CreateLadder(LengthOfPart);
            part.Position = new Vector3(0.10f * i, 0, 0);
            view._parts.AddChild(part);
        }

        var bag = new SurfaceBuilder();
        bag.Box(CityMaterials.Red, Vector3.Zero, new Vector3(0.95f, 0.45f, 0.45f));
        bag.Box(CityMaterials.White, Vector3.Zero, new Vector3(0.12f, 0.46f, 0.46f));
        view._bag.AddChild(bag.Build("Sack"));
        return view;
    }

    /// <param name="task">Laufende Rettung oder null.</param>
    /// <param name="window">Mitte des Fensters, +Z zeigt nach draußen.</param>
    public void Show(CrewTask task, Transform3D window, FacadePlan plan, IReadOnlyDictionary<string, FirefighterNode> units, bool isOver)
    {
        Person = null;
        if (_climber != null)
            _climber.OnLadder = null;
        bool isWorking = task is { Phase: CrewTaskPhase.Working } && task.RescueStage != WindowRescueStage.None;
        ShowCarried(isWorking ? null : task, units);
        if (!isWorking)
        {
            // Leiter und Polster bleiben nach der Rettung stehen, bis die Einsatzstelle aufgeräumt wird.
            _ladder.Visible &= _isDone && !isOver;
            _cushion.Visible &= _isDone && !isOver;
            if (_cushion.Visible)
                _cushion.Scale = Vector3.One;
            return;
        }

        var share = (float)task.WayShare;
        _isDone = task.RescueStage == WindowRescueStage.ComingDown;
        IsJumping = task.Kind == CrewTaskKind.RescueByCushion;
        Vector3 outward = window.Basis.Z.Normalized();
        Vector3 sill = window.Origin + Vector3.Down * plan.WindowSize.Y / 2;
        if (IsJumping)
            ShowCushion(task.RescueStage, share, sill, outward);
        else
            ShowLadder(task, share, sill, outward, units);
    }

    private void ShowCarried(CrewTask task, IReadOnlyDictionary<string, FirefighterNode> units)
    {
        bool isCarrying = task is { HasEquipment: true };
        _parts.Visible = isCarrying && task.Kind == CrewTaskKind.RescueByLadder;
        _bag.Visible = isCarrying && task.Kind == CrewTaskKind.RescueByCushion;
        if (!isCarrying)
            return;

        Transform3D bearer = units[task.UnitIds[0]].FigureTransform;
        // Hochkant an der Hüfte getragen, die Sprossen zeigen nach oben.
        _parts.GlobalTransform = bearer * new Transform3D(new Basis(Vector3.Up, Vector3.Back, Vector3.Right), new Vector3(-0.42f, 0.82f, -LengthOfPart * 0.65f));
        _bag.GlobalTransform = bearer.TranslatedLocal(new Vector3(0, 0.95f, 0.45f));
    }

    private void ShowLadder(CrewTask task, float share, Vector3 sill, Vector3 outward, IReadOnlyDictionary<string, FirefighterNode> units)
    {
        _top = sill + Vector3.Up * 0.12f + outward * 0.10f;
        _foot = (sill + outward * (sill.Y * FootShare + 0.10f)) with { Y = 0 };
        float length = _foot.DistanceTo(_top);
        if (_ladderMesh == null || !Mathf.IsEqualApprox(length, _length))
        {
            _ladderMesh?.QueueFree();
            _ladderMesh = CreateLadder(length);
            _ladder.AddChild(_ladderMesh);
            _length = length;
        }

        Vector3 leaning = (_top - _foot).Normalized();
        Vector3 along = outward.Cross(Vector3.Up);
        float raised = task.RescueStage == WindowRescueStage.SettingUp ? Mathf.SmoothStep(0, 1, share) : 1;
        // Aus der flachen Lage über die Senkrechte bis an die Wand.
        float lean = Mathf.Lerp(LyingAngle, -Mathf.Acos(leaning.Y), raised);
        Vector3 up = Vector3.Up * Mathf.Cos(lean) + outward * Mathf.Sin(lean);
        _ladder.GlobalTransform = new Transform3D(new Basis(along, up, along.Cross(up)), _foot);
        _ladder.Visible = true;
        if (task.RescueStage == WindowRescueStage.SettingUp)
            return;

        _climber = units[task.UnitIds[0]];
        float highest = length - HelperBelow;
        if (task.RescueStage == WindowRescueStage.Climbing)
        {
            _climber.OnLadder = OnRungs(FirstRung + (highest - FirstRung) * share, outward);
            return;
        }

        // Die Einsatzkraft bleibt dicht unter der Person und sichert sie beim Absteigen.
        float height = Mathf.Lerp(length - 0.5f, FirstRung, share);
        Person = OnRungs(height, outward);
        Landing = _foot + outward * 1.6f + along * 1.2f;
        if (height > HelperBelow)
            _climber.OnLadder = OnRungs(height - HelperBelow, outward);
    }

    /// <summary>Aufrecht auf der Leiter, Gesicht zur Wand.</summary>
    private Transform3D OnRungs(float height, Vector3 outward) =>
        new(new Basis(Vector3.Up, Mathf.Atan2(-outward.X, -outward.Z)), _foot.MoveToward(_top, height) + outward * BodyBehindRungs);

    private void ShowCushion(WindowRescueStage stage, float share, Vector3 sill, Vector3 outward)
    {
        Vector3 middle = (sill + outward * CushionFromWall) with { Y = 0 };
        _cushion.Visible = true;
        _cushion.GlobalTransform = new Transform3D(new Basis(Vector3.Up, Mathf.Atan2(outward.X, outward.Z)), middle);
        _cushion.Scale = new Vector3(1, stage == WindowRescueStage.SettingUp ? Mathf.Lerp(FlatShare, 1, Mathf.SmoothStep(0, 1, share)) : 1, 1);
        if (stage != WindowRescueStage.ComingDown)
            return;

        Vector3 start = sill + outward * 0.3f;
        Vector3 end = middle + Vector3.Up * (CushionHeight * 0.8f);
        Vector3 place = start.Lerp(end, share) with
        {
            Y = Mathf.Lerp(start.Y, end.Y, share * share) + HeightOfJump * 4 * share * (1 - share)
        };
        // Im Flug legt sich die Person auf den Rücken, so soll sie im Polster landen.
        var facing = new Basis(Vector3.Up, Mathf.Atan2(outward.X, outward.Z));
        Person = new Transform3D(facing * new Basis(Vector3.Right, -1.2f * share), place);
        Landing = middle + outward * (CushionSize / 2 + 0.9f);
    }

    /// <summary>Steckleiter aus Leichtmetall entlang +Y mit dem Fuß im Ursprung.</summary>
    private static MeshInstance3D CreateLadder(float length)
    {
        var ladder = new SurfaceBuilder();
        foreach (float side in new[] { -HalfWidth, HalfWidth })
        {
            ladder.Box(CityMaterials.Metal, new Vector3(side, length / 2, 0), new Vector3(0.035f, length, 0.075f));
            ladder.Box(CityMaterials.Dark, new Vector3(side, 0.04f, 0), new Vector3(0.05f, 0.08f, 0.09f));
            // Steckkästen, an denen die Leiterteile ineinandergreifen
            for (float joint = LengthOfPart; joint < length - 0.5f; joint += LengthOfPart - 0.3f)
                ladder.Box(CityMaterials.Red, new Vector3(side, joint, 0), new Vector3(0.05f, 0.32f, 0.09f));
        }

        for (float height = FirstRung; height < length - 0.05f; height += RungSpacing)
            ladder.Box(CityMaterials.Metal, new Vector3(0, height, 0), new Vector3(HalfWidth * 2, 0.03f, 0.035f));
        return ladder.Build("Leiter");
    }

    /// <summary>Sprungpolster aus Luftschläuchen mit gespanntem Tuch und Zielkreuz.</summary>
    private static MeshInstance3D CreateCushion()
    {
        const float tube = 0.24f;
        const float edge = CushionSize / 2 - tube;
        const float top = CushionHeight - tube;
        var cushion = new SurfaceBuilder();
        foreach (float x in new[] { -edge, edge })
        {
            foreach (float z in new[] { -edge, edge })
                Tube(cushion, CityMaterials.Red, new Vector3(x, 0, z), new Vector3(x, CushionHeight, z), tube);
            foreach (float y in new[] { tube, top })
            {
                Tube(cushion, CityMaterials.Red, new Vector3(x, y, -edge), new Vector3(x, y, edge), tube);
                Tube(cushion, CityMaterials.Red, new Vector3(-edge, y, x), new Vector3(edge, y, x), tube);
            }
        }

        cushion.Box(CityMaterials.CraneYellow, new Vector3(0, CushionHeight / 2, 0), new Vector3(edge * 2, CushionHeight - 0.35f, edge * 2));
        cushion.Box(CityMaterials.White, new Vector3(0, CushionHeight - 0.17f, 0), new Vector3(edge * 1.5f, 0.02f, 0.28f));
        cushion.Box(CityMaterials.White, new Vector3(0, CushionHeight - 0.165f, 0), new Vector3(0.28f, 0.02f, edge * 1.5f));
        return cushion.Build("Polster");
    }

    private static void Tube(SurfaceBuilder surfaces, Material material, Vector3 from, Vector3 to, float radius) =>
        surfaces.Lathe(material, from, to - from, 14, true, new(0.001f, 0), new(radius, 0.02f), new(radius, from.DistanceTo(to) - 0.02f), new(0.001f, from.DistanceTo(to)));
}
