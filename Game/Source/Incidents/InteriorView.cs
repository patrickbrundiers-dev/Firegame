using System.Collections.Generic;
using System.Linq;
using FireCommand.Application;
using FireCommand.Application.Incidents;
using FireCommand.Domain.Fire;
using FireCommand.Domain.Incidents;
using FireCommand.Domain.World;
using FireCommand.Game.City;
using FireCommand.Game.Presentation;
using FireCommand.Game.Units;
using Godot;

namespace FireCommand.Game.Incidents;

/// <summary>
/// Öffnet ein Gebäude, solange Trupps darin arbeiten. Das Geschoss des Trupps ist im Schnitt zu sehen, alles darüber
/// ausgeblendet. Zeigt nur an, was die Simulation vorgibt.
/// </summary>
public partial class InteriorView : Node3D
{
    private const float LaneWidth = 1.3f;
    private const float JetSeconds = 0.35f;
    private const float DistanceToSeat = 2.6f;
    private const float DistanceToCasualty = 0.8f;

    /// <summary>Ein Sprühstoß dauert eine gute halbe Sekunde, danach beobachtet der Trupp die Wirkung.</summary>
    private const float PulseEvery = 1.6f;
    private const float PulseLength = 0.55f;
    private const float SecondsBetweenParts = 0.2f;
    private const float SecondsToLayReserve = 2.5f;
    private const float LowSmoke = 1.9f;

    private static readonly Transform3D InArms = new(new Basis(Vector3.Back, Vector3.Right, Vector3.Up), new Vector3(-0.95f, 1.12f, 0.36f));
    private static readonly Basis OnBack = new(Vector3.Left, Vector3.Forward, Vector3.Up);

    private readonly Dictionary<string, Person> _people = new();
    private readonly Dictionary<string, SquadWalk> _walks = new();
    private readonly Dictionary<string, NozzleWater> _water = new();
    /// <summary>Wie weit die Schlauchreserve vor der Wohnungstür ausgelegt ist.</summary>
    private readonly Dictionary<string, float> _reserves = new();
    private readonly Stack<NozzleWater> _spareWater = new();
    private float _untilNextPart;
    private double _seconds;
    private readonly Dictionary<int, InteriorFloor> _floors = new();
    private readonly Dictionary<int, Node3D> _shells = new();
    /// <summary>Höhe der Schlauchmitte über dem Fußboden.</summary>
    public const float HoseGround = 0.07f;

    private readonly HoseView _hoses = new() { Name = "SchlaeucheInnen", TopLevel = true };

    private TacticalCommands _commands;
    private IncidentOperations _operations;
    private InteriorPlan _plan;
    private Node3D _shell;
    private FigureModel _casualty;
    private Building _building;

    /// <summary>Gezeigtes Geschoss, null bei geschlossenem Haus.</summary>
    public int? OpenFloor { get; private set; }

    /// <summary>Hier übernimmt der Schlauch im Haus die Leitung von draußen, in Weltkoordinaten.</summary>
    public Vector3 Threshold => GlobalPosition + _plan.Threshold;

    /// <summary>Sind die Figuren eines Trupps gerade im Haus zu sehen?</summary>
    public bool Shows(string unitId) => OpenFloor != null && _people.TryGetValue(unitId, out Person person) && person.Figure.Visible;

    /// <summary>Platz der sichtbaren Figur in der Welt.</summary>
    public Vector3 PlaceOf(string unitId) => _people[unitId].Figure.GlobalPosition;

    public static InteriorView Create(TacticalCommands commands, IncidentOperations operations, Building building, FacadePlan facade, Node3D shell)
    {
        var view = new InteriorView
        {
            Name = "Innenansicht",
            Position = building.Center.ToWorld(),
            _commands = commands,
            _operations = operations,
            _shell = shell,
            _building = building,
            _plan = new InteriorPlan((float)building.Width, (float)building.Depth, facade)
        };
        view.AddChild(view._hoses);
        return view;
    }

    /// <param name="isEnabled">Einstellung des Spielers.</param>
    public void Show(bool isEnabled, float delta)
    {
        _seconds += delta;
        if (isEnabled)
            PrepareAhead(delta);
        List<CrewTask> inside = isEnabled && !_operations.Incident.Fire.HasCollapsed
            ? _operations.Tasks.Where(task => task.IsInside && task.Cell != null).ToList()
            : new List<CrewTask>();
        foreach (CrewTask task in inside)
            Move(task, inside.IndexOf(task), delta);
        foreach (string gone in _people.Keys.Where(id => inside.All(task => !task.UnitIds.Contains(id))).ToList())
        {
            _people[gone].Figure.QueueFree();
            _people.Remove(gone);
        }

        foreach (string gone in _walks.Keys.Where(squad => inside.All(task => task.SquadId != squad)).ToList())
        {
            _walks.Remove(gone);
            _reserves.Remove(gone);
        }

        // Ausgewählte Trupps gehen vor, sonst zählt der oberste.
        CrewTask followed = inside.OrderByDescending(task => task.UnitIds.Any(_commands.Selection.Contains))
            .ThenByDescending(task => _people[task.UnitIds[0]].Place.Y).FirstOrDefault();
        Open(followed == null ? null : _plan.FloorAt(_people[followed.UnitIds[0]].Place.Y));
        if (OpenFloor is not { } floor)
            return;

        Camera3D camera = GetViewport().GetCamera3D();
        _floors[floor].Show(camera == null ? Vector3.Back : camera.GlobalPosition - GlobalPosition, delta);
        foreach (Person person in _people.Values)
            person.Figure.Visible = _plan.FloorAt(person.Place.Y) == floor;
        ShowWater(inside, floor, delta);
        ShowCasualty(inside, floor, delta);
    }

    private void Move(CrewTask task, int lane, float delta)
    {
        if (!_walks.TryGetValue(task.SquadId, out SquadWalk walk))
            _walks.Add(task.SquadId, walk = new SquadWalk(_plan, SideOf(lane)));
        bool isToPerson = task.Kind == CrewTaskKind.RescueInside;
        Vector3 focus = FocusOf(task);
        walk.Follow(task, focus, TargetIndexOf(task), task.UsesNozzle && !isToPerson ? DistanceToSeat : DistanceToCasualty, delta);
        for (int i = 0; i < task.UnitIds.Count; i++)
        {
            string id = task.UnitIds[i];
            Vector3 target = walk.PlaceOf(i);
            if (!_people.TryGetValue(id, out Person person))
            {
                person = new Person { Figure = FigureModel.CreateFirefighter(_operations.Units.First(unit => unit.Id == id).HasBreathingApparatus, i * 1.7), Place = target };
                AddChild(person.Figure);
                _people.Add(id, person);
            }

            person.MoveTo(target, focus, delta);
            FigureActivity activity = ActivityOf(task, i);
            person.Figure.Crouch = Mathf.MoveToward(person.Figure.Crouch, IsLowSmokeAt(person.Place) ? 1 : 0, delta * 2);
            person.Figure.HoldsNozzle = i == 0 && task.UsesNozzle;
            person.Figure.WearsMask = true;
            person.Figure.Carry(_commands.Center.Roster.ToolOf(id), i > 0);
            person.Figure.Position = person.Place;
            person.Figure.Rotation = new Vector3(0, person.Heading, 0);
            person.Figure.Animate(activity, person.Speed, delta);
        }
    }

    private static float SideOf(int lane) => lane == 0 ? 0 : lane % 2 == 1 ? LaneWidth : -LaneWidth;

    /// <summary>Nummer der Brandstelle, nach denen kommt die gesuchte Person.</summary>
    private static int TargetIndexOf(CrewTask task) =>
        task.Kind == CrewTaskKind.RescueInside ? task.Cell.Seats.Count : SeatFor(task).Index;

    /// <summary>Solange es brennt die nächste Brandstelle, danach die mit der meisten Glut.</summary>
    private static FireSeat SeatFor(CrewTask task) =>
        task.Cell.NextSeat ?? task.Cell.Seats.MaxBy(seat => seat.Char);

    private bool IsLowSmokeAt(Vector3 place)
    {
        if (!_plan.IsHall && Mathf.Abs(place.X) < InteriorPlan.StairHalf)
            return false;
        int column = Mathf.Clamp(Mathf.FloorToInt((place.X + _plan.Width / 2) / (_plan.Width / _plan.Columns)), 0, _plan.Columns - 1);
        return _operations.Incident.Fire.CellAt(_plan.FloorAt(place.Y), column).SmokeBase < LowSmoke;
    }

    private Vector3 FocusOf(CrewTask task)
    {
        if (task.Kind == CrewTaskKind.RescueInside)
            return _plan.CasualtyPlaceOf(task.Cell);
        return _floors.TryGetValue(task.Cell.Floor, out InteriorFloor floor) ? floor.SeatOf(task.Cell, SeatFor(task)) : _plan.SeatOf(task.Cell);
    }

    private static FigureActivity ActivityOf(CrewTask task, int index)
    {
        if (task.CarriesCasualty)
            return index == 0 ? FigureActivity.Carry : FigureActivity.Idle;
        if (task.Phase != CrewTaskPhase.Working)
            return FigureActivity.Idle;
        if (task.Kind == CrewTaskKind.RescueInside)
            return FigureActivity.Kneel;
        if (task.IsMoppingUp && !task.UsesNozzle)
            return index == 0 ? FigureActivity.UseTool : FigureActivity.Kneel;
        if (task.IsCoolingSmoke)
            return index == 0 ? FigureActivity.KneelCool : FigureActivity.KneelBrace;
        if (task.IsMoppingUp)
            return index == 0 ? FigureActivity.Spray : FigureActivity.UseTool;
        return index == 0 ? FigureActivity.KneelSpray : FigureActivity.KneelBrace;
    }

    /// <summary>
    /// Baut Geschosse und Wasserstrahlen, solange der Trupp noch auf dem Weg zum Haus ist. Immer nur ein Teil auf einmal,
    /// damit das Bild beim Betreten und beim Wechsel des Geschosses nicht stockt.
    /// </summary>
    private void PrepareAhead(float delta)
    {
        if (!_operations.Tasks.Any(task => task.LeadsInside) || (_untilNextPart -= delta) > 0)
            return;

        _untilNextPart = SecondsBetweenParts;
        if (_spareWater.Count + _water.Count < 2)
            _spareWater.Push(CreateWater());
        else if (Enumerable.Range(0, _plan.Floors).FirstOrDefault(floor => !_shells.ContainsKey(floor), -1) is var next and >= 0)
            Prepare(next);
    }

    /// <summary>Baut den nächsten fehlenden Teil eines Geschosses.</summary>
    /// <returns>true, wenn dabei etwas zu bauen war.</returns>
    private bool Prepare(int floor)
    {
        if (!_floors.ContainsKey(floor))
        {
            InteriorFloor opened = InteriorFloor.Create(_plan, floor, _operations.Incident.Fire, _building);
            opened.Visible = false;
            _floors.Add(floor, opened);
            AddChild(opened);
            return true;
        }

        if (_shells.ContainsKey(floor))
            return false;
        bool wasVisible = _shell.Visible;
        _shell.Visible = true;
        Node3D shell = ShellCut.Below(_shell, _plan.HeightOf(floor) + 0.02f);
        _shell.Visible = wasVisible;
        shell.Visible = false;
        _shells.Add(floor, shell);
        AddChild(shell);
        return true;
    }

    private NozzleWater CreateWater()
    {
        NozzleWater water = NozzleWater.Create();
        AddChild(water);
        water.Stop();
        return water;
    }

    private void Open(int? floor)
    {
        if (floor == OpenFloor)
            return;

        if (OpenFloor is { } old)
        {
            _floors[old].Visible = false;
            _shells[old].Visible = false;
        }

        OpenFloor = floor;
        _shell.Visible = floor == null;
        Visible = floor != null;
        if (floor is not { } shown)
        {
            _hoses.Show(Enumerable.Empty<HoseLine>());
            foreach (NozzleWater water in _water.Values)
                water.Stop();
            return;
        }

        while (Prepare(shown))
        {
        }

        _floors[shown].Visible = true;
        _shells[shown].Visible = true;
    }

    private void ShowWater(List<CrewTask> inside, int floor, float delta)
    {
        var lines = new List<HoseLine>();
        var active = new HashSet<string>();
        foreach (CrewTask task in inside.Where(task => task.UsesNozzle))
        {
            Person first = _people[task.UnitIds[0]];
            if (!first.Figure.Visible)
                continue;

            (Vector3 tip, Vector3 rear) = first.Figure.NozzleEnds;
            // Die Punkte liegen in Weltkoordinaten, der Grundriss dagegen um die Hausmitte.
            float reserve = Mathf.MoveToward(_reserves.GetValueOrDefault(task.SquadId), task.Phase == CrewTaskPhase.Working ? 1 : 0, delta / SecondsToLayReserve);
            _reserves[task.SquadId] = reserve;
            List<Vector3> way = _plan.HoseWay(floor, first.Place, task.Cell.Column, reserve).Select(point => point + GlobalPosition).ToList();
            var start = new HosePort(way[0] + Vector3.Up * HoseGround, Vector3.Forward);
            if (InteriorPlan.LengthOf(way) > 1)
                lines.Add(new HoseLine(task.SquadId, HosePath.Create(start, way, new HosePort(rear, (rear - tip).Normalized()), HoseGround, 1, climbs: true), false, _operations.Water.HasPressure(task.SupplierId)));

            if (!task.IsSpraying)
                continue;
            active.Add(task.SquadId);
            if (!_water.TryGetValue(task.SquadId, out NozzleWater water))
            {
                water = _spareWater.Count > 0 ? _spareWater.Pop() : CreateWater();
                _water.Add(task.SquadId, water);
            }

            if (task.IsCoolingSmoke)
                water.Pulse(tip, first.Figure.GlobalBasis.Z.Normalized(), _seconds % PulseEvery < PulseLength);
            else
                water.Extinguish(tip, GlobalPosition + FocusOf(task), (float)_seconds, JetSeconds);
        }

        foreach ((string _, NozzleWater water) in _water.Where(entry => !active.Contains(entry.Key)))
            water.Stop();
        _hoses.Show(lines);
    }

    /// <summary>Wer vermisst wurde und gefunden ist, liegt im Raum oder wird schon getragen.</summary>
    private void ShowCasualty(List<CrewTask> inside, int floor, float delta)
    {
        Casualty person = _operations.Incident.Casualty;
        CrewTask carrying = inside.Find(task => task.CarriesCasualty);
        bool lies = person?.State == CasualtyState.Located && person.Cell.Floor == floor;
        bool carried = carrying != null && _people[carrying.UnitIds[0]].Figure.Visible;
        if (_casualty == null && (lies || carried))
        {
            _casualty = FigureModel.CreateCivilian(_operations.Incident.Scenario.Id.Length);
            AddChild(_casualty);
        }

        if (_casualty == null)
            return;
        _casualty.Visible = lies || carried;
        if (carried)
        {
            _casualty.GlobalTransform = _people[carrying.UnitIds[0]].Figure.GlobalTransform * InArms;
            _casualty.Animate(FigureActivity.BeCarried, 0, delta);
        }
        else if (lies)
        {
            _casualty.Transform = new Transform3D(new Basis(Vector3.Up, 1.1f) * OnBack, _plan.CasualtyPlaceOf(person.Cell) + Vector3.Up * 0.16f);
            _casualty.Animate(FigureActivity.Lie, 0, delta);
        }
    }

    private sealed class Person
    {
        private const float SecondsToTurn = 0.16f;
        private const float SecondsToAlign = 0.08f;
        private const float FarAway = 12;
        private const float Fastest = 4;
        private const float Standing = 0.25f;

        public FigureModel Figure { get; init; }

        /// <summary>Lage im Gebäude, bezogen auf seine Mitte.</summary>
        public Vector3 Place { get; set; }

        public float Heading { get; private set; }

        /// <summary>Geglättete Geschwindigkeit, nach ihr richten sich die Schritte.</summary>
        public float Speed { get; private set; }

        private Vector3 _way;

        /// <param name="focus">Dorthin blickt, wer steht.</param>
        public void MoveTo(Vector3 target, Vector3 focus, float delta)
        {
            if (delta <= 0)
                return;

            // Ecken im Weg werden rund gelaufen.
            Vector3 before = Place;
            Place = target.DistanceTo(before) > FarAway
                ? target
                : before.MoveToward(target, Mathf.Min(target.DistanceTo(before) * (1 - Mathf.Exp(-delta / SecondsToAlign)), Fastest * delta));
            Vector3 speed = (Place - before) with { Y = 0 } / delta;
            _way = _way.Lerp(speed, 1 - Mathf.Exp(-delta / SecondsToTurn));
            Speed = _way.Length();
            Vector3 look = Speed > Standing ? _way : (focus - Place) with { Y = 0 };
            if (look.LengthSquared() > 0.0001f)
                Heading = Mathf.LerpAngle(Heading, Mathf.Atan2(look.X, look.Z), 1 - Mathf.Exp(-delta / SecondsToTurn));
        }
    }
}
