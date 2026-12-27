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
    private const float SecondBehind = 1.15f;
    private const float LaneWidth = 1.3f;
    private const float FastestWalk = 7;
    private const float JetSeconds = 0.35f;
    private const float AdvanceSpeed = 1.1f;
    private const float RetreatSpeed = 3;
    private const float DistanceToSeat = 2.6f;
    private const float DistanceToCasualty = 0.8f;

    /// <summary>Ein Sprühstoß dauert eine gute halbe Sekunde, danach beobachtet der Trupp die Wirkung.</summary>
    private const float PulseEvery = 1.6f;
    private const float PulseLength = 0.55f;
    private const float LowSmoke = 1.9f;

    private static readonly Transform3D InArms = new(new Basis(Vector3.Back, Vector3.Right, Vector3.Up), new Vector3(-0.95f, 1.12f, 0.36f));
    private static readonly Basis OnBack = new(Vector3.Left, Vector3.Forward, Vector3.Up);

    private readonly Dictionary<string, Person> _people = new();
    private readonly Dictionary<string, Advance> _advances = new();
    private readonly Dictionary<string, NozzleWater> _water = new();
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
    private bool _isShop;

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
            _isShop = building.Kind == BuildingKind.Commercial,
            _plan = new InteriorPlan((float)building.Width, (float)building.Depth, facade)
        };
        view.AddChild(view._hoses);
        return view;
    }

    /// <param name="isEnabled">Einstellung des Spielers.</param>
    public void Show(bool isEnabled, float delta)
    {
        _seconds += delta;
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

        foreach (string gone in _advances.Keys.Where(squad => inside.All(task => task.SquadId != squad)).ToList())
            _advances.Remove(gone);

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
        ShowWater(inside, floor);
        ShowCasualty(inside, floor, delta);
    }

    private void Move(CrewTask task, int lane, float delta)
    {
        bool leaves = task.Phase == CrewTaskPhase.Leaving;
        List<Vector3> way = leaves
            ? _plan.Route(task.Cell, null, SideOf(lane))
            : _plan.Route(task.CameFrom, task.Cell, SideOf(lane));
        float length = InteriorPlan.LengthOf(way);
        float done = (task.Phase == CrewTaskPhase.Working ? 1 : (float)task.WayShare) * length;
        List<Vector3> advance = AdvanceOf(task, lane, delta);
        for (int i = 0; i < task.UnitIds.Count; i++)
        {
            string id = task.UnitIds[i];
            Vector3 target = advance == null
                ? InteriorPlan.Along(way, Mathf.Max(0, done - i * SecondBehind))
                : PlaceOnAdvance(way, advance, _advances[task.SquadId].Done, i);
            if (!_people.TryGetValue(id, out Person person))
            {
                person = new Person { Figure = FigureModel.CreateFirefighter(_operations.Units.First(unit => unit.Id == id).HasBreathingApparatus, i * 1.7), Place = target };
                AddChild(person.Figure);
                _people.Add(id, person);
            }

            Vector3 before = person.Place;
            person.Place = target.DistanceTo(before) > 12 ? target : before.MoveToward(target, FastestWalk * delta);
            Vector3 step = (person.Place - before) with { Y = 0 };
            float speed = delta > 0 ? step.Length() / delta : 0;
            Vector3 look = speed > 0.2f ? step : (FocusOf(task) - person.Place) with { Y = 0 };
            if (look.LengthSquared() > 0.00001f)
                person.Heading = Mathf.LerpAngle(person.Heading, Mathf.Atan2(look.X, look.Z), 1 - Mathf.Exp(-9 * delta));
            FigureActivity activity = ActivityOf(task, i);
            person.Figure.Crouch = Mathf.MoveToward(person.Figure.Crouch, IsLowSmokeAt(person.Place) ? 1 : 0, delta * 2);
            person.Figure.HoldsNozzle = i == 0 && task.UsesNozzle;
            person.Figure.WearsMask = true;
            person.Figure.Position = person.Place;
            person.Figure.Rotation = new Vector3(0, person.Heading, 0);
            person.Figure.Animate(activity, speed, delta);
        }
    }

    private static float SideOf(int lane) => lane == 0 ? 0 : lane % 2 == 1 ? LaneWidth : -LaneWidth;

    /// <summary>Weg des Trupps im Brandraum. Er rückt mit den abgelöschten Brandstellen Stück für Stück vor.</summary>
    /// <returns>null, solange der Trupp noch zum Raum unterwegs ist oder ihn schon verlassen hat.</returns>
    private List<Vector3> AdvanceOf(CrewTask task, int lane, float delta)
    {
        _advances.TryGetValue(task.SquadId, out Advance current);
        bool works = task.Phase == CrewTaskPhase.Working;
        if (works && (current == null || current.Cell != task.Cell))
            _advances[task.SquadId] = current = new Advance { Cell = task.Cell, Way = WayTo(task, lane), Index = TargetIndexOf(task) };
        if (current == null)
            return null;

        int wanted = works ? TargetIndexOf(task) : -1;
        bool holds = task.IsCoolingSmoke;
        if (wanted == current.Index && !holds)
        {
            current.Done = Mathf.Min(InteriorPlan.LengthOf(current.Way), current.Done + AdvanceSpeed * delta);
            return current.Way;
        }

        // Zu einer anderen Brandstelle geht es über die Tür, im selben Zimmer sind das nur wenige Schritte.
        current.Done = Mathf.Max(0, current.Done - RetreatSpeed * delta);
        if (current.Done > 0)
            return current.Way;
        if (!works)
        {
            _advances.Remove(task.SquadId);
            return null;
        }

        current.Way = WayTo(task, lane);
        current.Index = wanted;
        return current.Way;
    }

    /// <summary>Nummer der Brandstelle, nach denen kommt die gesuchte Person.</summary>
    private static int TargetIndexOf(CrewTask task) =>
        task.Kind == CrewTaskKind.RescueInside ? task.Cell.Seats.Count : SeatFor(task).Index;

    /// <summary>Solange es brennt die nächste Brandstelle, danach die mit der meisten Glut.</summary>
    private static FireSeat SeatFor(CrewTask task) =>
        task.Cell.NextSeat ?? task.Cell.Seats.MaxBy(seat => seat.Char);

    private List<Vector3> WayTo(CrewTask task, int lane) => task.Kind == CrewTaskKind.RescueInside
        ? _plan.Advance(task.Cell, _plan.CasualtyPlaceOf(task.Cell), DistanceToCasualty, SideOf(lane))
        : _plan.Advance(task.Cell, FocusOf(task), task.UsesNozzle ? DistanceToSeat : DistanceToCasualty, SideOf(lane));

    /// <summary>Der zweite folgt mit Abstand, am Anfang steht er noch auf dem Weg zur Tür.</summary>
    private static Vector3 PlaceOnAdvance(List<Vector3> way, List<Vector3> advance, float done, int index)
    {
        float place = done - index * SecondBehind;
        return place >= 0 ? InteriorPlan.Along(advance, place) : InteriorPlan.Along(way, Mathf.Max(0, InteriorPlan.LengthOf(way) + place));
    }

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

        if (!_floors.ContainsKey(shown))
        {
            InteriorFloor opened = InteriorFloor.Create(_plan, shown, _operations.Incident.Fire, _isShop);
            _floors.Add(shown, opened);
            AddChild(opened);
            _shell.Visible = true;
            Node3D shell = ShellCut.Below(_shell, _plan.HeightOf(shown) + 0.02f);
            _shell.Visible = false;
            _shells.Add(shown, shell);
            AddChild(shell);
        }

        _floors[shown].Visible = true;
        _shells[shown].Visible = true;
    }

    private void ShowWater(List<CrewTask> inside, int floor)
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
            List<Vector3> way = _plan.HoseWay(floor, first.Place, task.Cell.Column).Select(point => point + GlobalPosition).ToList();
            var start = new HosePort(way[0] + Vector3.Up * HoseGround, Vector3.Forward);
            if (InteriorPlan.LengthOf(way) > 1)
                lines.Add(new HoseLine(task.SquadId, HosePath.Create(start, way, new HosePort(rear, (rear - tip).Normalized()), HoseGround, 1, climbs: true), false, true));

            if (!task.IsSpraying)
                continue;
            active.Add(task.SquadId);
            if (!_water.TryGetValue(task.SquadId, out NozzleWater water))
            {
                _water.Add(task.SquadId, water = NozzleWater.Create());
                AddChild(water);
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

    /// <summary>Wie weit ein Trupp im Brandraum vorgegangen ist.</summary>
    private sealed class Advance
    {
        public FireCell Cell { get; init; }
        public List<Vector3> Way { get; set; }
        public int Index { get; set; }
        public float Done { get; set; }
    }

    private sealed class Person
    {
        public FigureModel Figure { get; init; }

        /// <summary>Lage im Gebäude, bezogen auf seine Mitte.</summary>
        public Vector3 Place { get; set; }

        public float Heading { get; set; }
    }
}
