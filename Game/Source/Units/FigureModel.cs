using System;
using System.Linq;
using FireCommand.Domain.Units;
using FireCommand.Domain.Vehicles;
using FireCommand.Game.City;
using Godot;

namespace FireCommand.Game.Units;

/// <summary>Bewegliche Personenfigur mit Skelett. Haltung und Schritte werden zur Laufzeit berechnet.</summary>
public partial class FigureModel : Node3D
{
    private const float VestThickness = 0.012f;
    private const string Folder = "res://Assets/Figuren/";
    private static readonly StringName LowerEdge = "unterkante";
    private const float BlendPerSecond = 9f;
    private const float WalkSpeed = 1.4f;
    private const float RunSpeed = 4f;
    private const float WalkStride = 1.45f;
    private const float RunStride = 2.7f;

    /// <summary>Höhe des Kniegelenks über dem Boden, wenn die Figur kniet.</summary>
    private const float KneeRadius = 0.07f;
    private const float AnkleHeight = 0.10f;
    private const float PalmBelowWrist = 0.09f;

    /// <summary>Platz neben dem Knie, an dem eine Tasche bei der Arbeit steht, und Platz am Gürtel für die Axt.</summary>
    private static readonly Vector3 BesideKnee = new(-0.48f, 0, 0.42f);
    private static readonly Transform3D OnBelt = new(new Basis(Vector3.Right, Mathf.Pi / 2), new Vector3(0.25f, 0.86f, -0.10f));

    private static ShaderMaterial _clothing;
    private static ShaderMaterial _equipment;

    private Skeleton3D _skeleton;
    private Bone _hips, _belly, _chest, _head;
    private Bone _upperArmLeft, _lowerArmLeft, _handLeft, _upperArmRight, _lowerArmRight, _handRight;
    private Bone _thighLeft, _shinLeft, _footLeft, _thighRight, _shinRight, _footRight;
    private Node3D _nozzle;
    private ShaderMaterial _person;
    private Node3D _mask;
    private Vector3 _nozzleTip;
    private (Tool? Tool, bool IsSecond, SetupGear? Gear)? _carried;
    private HandTool _tool;
    private MeshInstance3D _toolNode;
    private Vector3 _palmLeft;
    private Vector3 _palmRight;
    private Vector3 _nozzleRear;
    private FigurePose _pose;
    private float _cycle;
    private double _seconds;
    private float _thighLength;
    private float _shinLength;

    public bool HoldsNozzle
    {
        get => _nozzle?.Visible ?? false;
        set => SetVisible(_nozzle, value);
    }

    /// <summary>Mündung und Schlauchanschluss des Strahlrohrs in der Welt. Sie folgen der Hand.</summary>
    public (Vector3 Tip, Vector3 Rear) NozzleEnds
    {
        get
        {
            Transform3D hand = _skeleton.GlobalTransform * _handRight.FromRest;
            return (hand * _nozzleTip, hand * _nozzleRear);
        }
    }

    /// <summary>Wie tief sich die Figur im Gehen duckt, 0 aufrecht, 1 tief unter dem Rauch.</summary>
    public float Crouch { get; set; }

    public bool WearsMask
    {
        get => _mask?.Visible ?? false;
        set => SetVisible(_mask, value);
    }

    /// <summary>Gibt der Figur ein Gerät in die Hand oder nimmt es ihr weg.</summary>
    /// <param name="isSecond">Der zweite im Trupp trägt das Gegenstück, etwa das Schneidgerät zum Spreizer.</param>
    public void Carry(Tool? tool, bool isSecond, SetupGear? gear = null)
    {
        (Tool?, bool, SetupGear?)? wanted = tool == null && gear == null ? null : (tool, isSecond, gear);
        if (wanted == _carried)
            return;

        _carried = wanted;
        _toolNode?.QueueFree();
        _tool = gear is { } material ? HandTool.Of(material) : tool is { } chosen ? HandTool.Of(chosen, isSecond) : null;
        _toolNode = _tool?.CreateNode();
        if (_toolNode == null)
            return;

        AddChild(_toolNode);
        PlaceTool(FigureActivity.Idle);
    }

    /// <param name="vest">Farbe der Weste über der Jacke, null ohne Weste.</param>
    public static FigureModel CreateFirefighter(bool withApparatus, double phase, Color? vest = null)
    {
        _clothing ??= CreateClothing();
        _equipment ??= new ShaderMaterial { Shader = GD.Load<Shader>("res://Assets/Shader/geraet.gdshader") };
        FigureModel figure = Load("einsatzkraft", phase);
        foreach (Node child in figure._skeleton.GetChildren())
        {
            if (child is MeshInstance3D mesh)
                mesh.MaterialOverride = mesh.Name == "Einsatzkraft" ? _clothing : _equipment;
        }

        if (vest is { } color)
            figure.AddVest(color);
        figure._nozzle = figure._skeleton.GetNode<Node3D>("Strahlrohr");
        figure.MeasureNozzle();
        figure._mask = figure._skeleton.GetNode<Node3D>("Maske");
        figure._skeleton.GetNode<Node3D>("Atemschutz").Visible = withApparatus;
        figure.HoldsNozzle = false;
        figure.WearsMask = false;
        return figure;
    }

    /// <param name="variant">Wählt eine der vorhandenen Zivilpersonen.</param>
    public static FigureModel CreateCivilian(int variant) => CreatePerson(variant, "person", 0);

    /// <summary>Rettungskraft in Schutzkleidung ohne Helm.</summary>
    public static FigureModel CreateMedic(int variant, double phase) => CreatePerson(variant, "rettungskraft", phase);

    /// <summary>Streife in dunkelblauer Uniform mit gelber Warnweste.</summary>
    public static FigureModel CreatePoliceOfficer(int variant, double phase) => CreatePerson(variant, "polizei", phase);

    /// <summary>Dienstkleidung, wie sie das Personal in der Wache trägt.</summary>
    public static FigureModel CreateOffDuty(Firefighter unit, double phase) =>
        CreatePerson(unit.Id[^1], unit.IsMedical ? "wache_rettung" : unit.IsPolice ? "wache_polizei" : "wache_feuerwehr", phase);

    private static FigureModel CreatePerson(int variant, string clothing, double phase)
    {
        string build = Math.Abs(variant) % 2 == 0 ? "a" : "b";
        FigureModel figure = Load($"person_{build}", phase);
        var material = new ShaderMaterial { Shader = GD.Load<Shader>("res://Assets/Shader/person.gdshader") };
        material.SetShaderParameter("farbe", GD.Load<Texture2D>($"{Folder}{clothing}_{build}.png"));
        figure._person = material;
        figure._skeleton.GetNode<MeshInstance3D>("Person").MaterialOverride = material;
        return figure;
    }

    /// <summary>Taucher im schwarzen Anzug.</summary>
    public static FigureModel CreateDiver()
    {
        FigureModel diver = CreateFirefighter(withApparatus: false, phase: 0);
        diver._skeleton.GetNode<MeshInstance3D>("Einsatzkraft").MaterialOverride = CityMaterials.Plain("neopren", new Color(0.035f, 0.04f, 0.045f), 0.55f);
        return diver;
    }

    /// <summary>Verdeckt eine Zivilperson unterhalb einer Höhe in der Welt, etwa hinter der Brüstung eines Fensters.</summary>
    public void HideBelow(float? height) => _person.SetShaderParameter(LowerEdge, height ?? -1000f);

    /// <param name="metersPerSecond">Tatsächliche Geschwindigkeit, damit die Schritte zum Weg passen.</param>
    public void Animate(FigureActivity activity, float metersPerSecond, float delta)
    {
        _seconds += delta;
        FigurePose target;
        if (metersPerSecond > 0.2f)
        {
            float effort = Mathf.Clamp((metersPerSecond - WalkSpeed) / (RunSpeed - WalkSpeed), 0, 1);
            _cycle = Mathf.PosMod(_cycle + metersPerSecond / Mathf.Lerp(WalkStride, RunStride, effort) * Mathf.Tau * delta, Mathf.Tau);
            target = FigurePose.Stride(_cycle, effort);
            if (activity == FigureActivity.Carry)
                target = target.WithUpperBodyOf(FigurePose.Of(activity, _seconds));
            target = target.Crouched(Crouch);
        }
        else
        {
            target = FigurePose.Of(activity, _seconds);
        }

        // Im Lauf muss die Haltung den Schritten rasch folgen, sonst schleifen die Füße.
        float rate = metersPerSecond > 0.2f ? BlendPerSecond * 3 : BlendPerSecond;
        _pose = _pose.Lerp(target, 1 - Mathf.Exp(-rate * delta));
        Apply(touchesGround: activity is not (FigureActivity.BeCarried or FigureActivity.Lie));
        if (_toolNode != null)
            PlaceTool(metersPerSecond > 0.2f ? FigureActivity.Idle : activity);
    }

    /// <summary>In der Hand, bei der Arbeit vor dem Körper oder am Boden neben dem Knie.</summary>
    private void PlaceTool(FigureActivity activity)
    {
        Transform3D toFigure = GlobalTransform.AffineInverse() * _skeleton.GlobalTransform;
        Vector3 right = toFigure * (_handRight.FromRest * _palmRight);
        bool needsHands = HoldsNozzle || activity is not (FigureActivity.Idle or FigureActivity.UseTool);
        _toolNode.Visible = activity is not (FigureActivity.Carry or FigureActivity.Climb) || _tool.IsLong;
        if (needsHands && _tool.IsLong)
            _toolNode.Transform = OnBelt;
        else if (needsHands)
            _toolNode.Transform = new Transform3D(Basis.Identity, BesideKnee + Vector3.Up * _tool.Drop);
        else if (activity == FigureActivity.UseTool)
            _toolNode.Transform = new Transform3D(new Basis(Vector3.Right, 0.25f), (right + toFigure * (_handLeft.FromRest * _palmLeft)) / 2);
        else
            _toolNode.Transform = new Transform3D(Basis.Identity, right);
    }

    private static FigureModel Load(string name, double phase)
    {
        var figure = new FigureModel { Name = "Figur", _seconds = phase };
        var scene = GD.Load<PackedScene>($"{Folder}{name}.glb").Instantiate<Node3D>();
        figure.AddChild(scene);
        figure._skeleton = (Skeleton3D)scene.FindChild("Skeleton3D", owned: false);
        figure.FindBones();
        figure.Apply(touchesGround: true);
        return figure;
    }

    /// <summary>
    /// Führungskräfte tragen eine farbige Weste. Sie entsteht aus den Flächen der Jacke, die an Brust und Bauch hängen,
    /// liegt etwas darüber und macht deshalb jede Bewegung mit.
    /// </summary>
    private void AddVest(Color color)
    {
        var body = _skeleton.GetNode<MeshInstance3D>("Einsatzkraft");
        Godot.Collections.Array surface = body.Mesh.SurfaceGetArrays(0);
        Vector3[] points = surface[(int)Mesh.ArrayType.Vertex].AsVector3Array();
        Vector3[] normals = surface[(int)Mesh.ArrayType.Normal].AsVector3Array();
        int[] bones = surface[(int)Mesh.ArrayType.Bones].AsInt32Array();
        float[] weights = surface[(int)Mesh.ArrayType.Weights].AsFloat32Array();
        int[] indices = surface[(int)Mesh.ArrayType.Index].AsInt32Array();
        int perPoint = bones.Length / points.Length;
        string[] torso = { "Brust", "Bauch" };

        // Welcher Knochen gemeint ist, steht in der Haut des Modells, nicht im Netz.
        bool IsTorso(int point)
        {
            float share = 0;
            for (int i = point * perPoint; i < (point + 1) * perPoint; i++)
            {
                int bone = body.Skin.GetBindBone(bones[i]);
                string name = bone >= 0 ? _skeleton.GetBoneName(bone) : body.Skin.GetBindName(bones[i]);
                if (torso.Contains(name))
                    share += weights[i];
            }

            return share > 0.6f;
        }

        bool[] covered = Enumerable.Range(0, points.Length).Select(IsTorso).ToArray();
        for (int i = 0; i < points.Length; i++)
            points[i] += normals[i] * VestThickness;
        int[] faces = indices.Chunk(3).Where(face => face.All(point => covered[point])).SelectMany(face => face).ToArray();

        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = points;
        arrays[(int)Mesh.ArrayType.Normal] = normals;
        arrays[(int)Mesh.ArrayType.Bones] = bones;
        arrays[(int)Mesh.ArrayType.Weights] = weights;
        arrays[(int)Mesh.ArrayType.Index] = faces;
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays,
            flags: perPoint == 8 ? Mesh.ArrayFormat.FlagUse8BoneWeights : 0);
        var vest = new MeshInstance3D
        {
            Name = "Weste",
            Mesh = mesh,
            Skin = body.Skin,
            Transform = body.Transform,
            MaterialOverride = new StandardMaterial3D { AlbedoColor = color, Roughness = 0.8f, CullMode = BaseMaterial3D.CullModeEnum.Disabled }
        };
        _skeleton.AddChild(vest);
        vest.Skeleton = vest.GetPathTo(_skeleton);
    }

    private static ShaderMaterial CreateClothing()
    {
        var material = new ShaderMaterial { Shader = GD.Load<Shader>("res://Assets/Shader/einsatzkraft.gdshader") };
        foreach (string map in new[] { "farbe", "material", "normalen" })
            material.SetShaderParameter(map, GD.Load<Texture2D>($"{Folder}einsatzkraft_{map}.png"));
        return material;
    }

    private static void SetVisible(Node3D node, bool visible)
    {
        if (node != null)
            node.Visible = visible;
    }

    /// <summary>Das Strahlrohr zeigt im Modell nach vorn (+Z), der Schlauch kommt hinten an.</summary>
    private void MeasureNozzle()
    {
        var mesh = (MeshInstance3D)_nozzle;
        Vector3[] points = mesh.Mesh.SurfaceGetArrays(0)[(int)Mesh.ArrayType.Vertex].AsVector3Array();
        _nozzleTip = points.MaxBy(point => point.Z);
        _nozzleRear = points.MaxBy(point => point.DistanceSquaredTo(_nozzleTip));
    }

    private void FindBones()
    {
        Bone Find(string name) => new(_skeleton, name);
        (_hips, _belly, _chest, _head) = (Find("Hueften"), Find("Bauch"), Find("Brust"), Find("Kopf"));
        (_upperArmLeft, _lowerArmLeft, _handLeft) = (Find("OberarmL"), Find("UnterarmL"), Find("HandL"));
        (_upperArmRight, _lowerArmRight, _handRight) = (Find("OberarmR"), Find("UnterarmR"), Find("HandR"));
        (_thighLeft, _shinLeft, _footLeft) = (Find("OberschenkelL"), Find("UnterschenkelL"), Find("FussL"));
        (_thighRight, _shinRight, _footRight) = (Find("OberschenkelR"), Find("UnterschenkelR"), Find("FussR"));
        _thighLength = _thighLeft.Height - _shinLeft.Height;
        _shinLength = _shinLeft.Height - _footLeft.Height;
        _palmLeft = _handLeft.Beyond(_lowerArmLeft, PalmBelowWrist);
        _palmRight = _handRight.Beyond(_lowerArmRight, PalmBelowWrist);
    }

    private void Apply(bool touchesGround)
    {
        _hips.Turn(_pose.Hips);
        _belly.Turn(_pose.Belly);
        _chest.Turn(_pose.Chest);
        _head.Turn(_pose.Head);
        _upperArmLeft.Turn(_pose.UpperArmLeft);
        _lowerArmLeft.Turn(_pose.LowerArmLeft);
        _handLeft.Turn(_pose.HandLeft);
        _upperArmRight.Turn(_pose.UpperArmRight);
        _lowerArmRight.Turn(_pose.LowerArmRight);
        _handRight.Turn(_pose.HandRight);
        _thighLeft.Turn(_pose.ThighLeft);
        _shinLeft.Turn(_pose.ShinLeft);
        _footLeft.Turn(_pose.FootLeft);
        _thighRight.Turn(_pose.ThighRight);
        _shinRight.Turn(_pose.ShinRight);
        _footRight.Turn(_pose.FootRight);

        // Die Hüfte sinkt so weit ab, dass das tiefere Bein den Boden berührt.
        float reach = Mathf.Max(ReachOf(_pose.ThighLeft.X, _pose.ShinLeft.X), ReachOf(_pose.ThighRight.X, _pose.ShinRight.X));
        _hips.Lower(touchesGround ? _thighLength + _shinLength + AnkleHeight - reach : 0);
    }

    private float ReachOf(float thigh, float knee)
    {
        float toKnee = _thighLength * Mathf.Cos(thigh);
        return Mathf.Max(toKnee + KneeRadius, toKnee + _shinLength * Mathf.Cos(thigh + knee) + AnkleHeight);
    }

    /// <summary>Knochen, der sich um die Achsen der ganzen Figur drehen lässt, gleich wie er im Modell ausgerichtet ist.</summary>
    private sealed class Bone
    {
        private readonly Skeleton3D _skeleton;
        private readonly int _index;
        private readonly Quaternion _toParent;
        private readonly Quaternion _own;
        private readonly Vector3 _restPosition;
        private readonly Vector3 _restPlace;

        public Bone(Skeleton3D skeleton, string name)
        {
            _skeleton = skeleton;
            _index = skeleton.FindBone(name);
            int parent = skeleton.GetBoneParent(_index);
            Transform3D rest = skeleton.GetBoneGlobalRest(_index);
            _own = rest.Basis.GetRotationQuaternion();
            _toParent = parent < 0 ? Quaternion.Identity : skeleton.GetBoneGlobalRest(parent).Basis.GetRotationQuaternion().Inverse();
            _restPosition = skeleton.GetBoneRest(_index).Origin;
            _restPlace = rest.Origin;
        }

        public float Height => _restPlace.Y;

        /// <summary>Punkt der Grundhaltung hinter diesem Gelenk, in Verlängerung des vorigen Knochens.</summary>
        public Vector3 Beyond(Bone previous, float distance) => _restPlace + (_restPlace - previous._restPlace).Normalized() * distance;

        /// <summary>Bringt einen Punkt aus der Grundhaltung an seinen jetzigen Platz.</summary>
        public Transform3D FromRest => _skeleton.GetBoneGlobalPose(_index) * _skeleton.GetBoneGlobalRest(_index).AffineInverse();

        public void Turn(Vector3 angles) =>
            _skeleton.SetBonePoseRotation(_index, _toParent * Quaternion.FromEuler(angles) * _own);

        public void Lower(float distance) => _skeleton.SetBonePosePosition(_index, _restPosition + Vector3.Down * distance);
    }
}
