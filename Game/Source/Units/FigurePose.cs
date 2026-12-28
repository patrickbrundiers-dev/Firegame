using Godot;

namespace FireCommand.Game.Units;

public enum FigureActivity
{
    Idle,
    /// <summary>Löscht mit dem Strahlrohr.</summary>
    Spray,
    /// <summary>Hält den Schlauch hinter dem Strahlrohrführer.</summary>
    BraceHose,
    /// <summary>Arbeitet kniend am Boden, etwa am Hydranten.</summary>
    Kneel,
    /// <summary>Löscht kniend, unter der Rauchschicht ist es kühler und die Sicht besser.</summary>
    KneelSpray,
    /// <summary>Hockt hinter dem Strahlrohrführer und führt den Schlauch nach.</summary>
    KneelBrace,
    /// <summary>Kniet an der Tür und hält das Rohr schräg nach oben in den Rauch.</summary>
    KneelCool,
    /// <summary>Arbeitet gebückt mit schwerem Gerät.</summary>
    UseTool,
    /// <summary>Steigt über Tritte in ein Fahrzeug oder heraus.</summary>
    Climb,
    /// <summary>Trägt eine Person auf den Armen.</summary>
    Carry,
    /// <summary>Wird getragen, der Rücken liegt auf fremden Armen.</summary>
    BeCarried,
    /// <summary>Sitzt mit angezogenen Beinen am Boden.</summary>
    Sit,
    /// <summary>Liegt ausgestreckt auf dem Rücken.</summary>
    Lie,
    /// <summary>Sitzt auf einem Stuhl oder Sofa.</summary>
    SitOnChair,
    /// <summary>Steht am Herd und rührt.</summary>
    Cook,
    /// <summary>Greift in das Fach eines Fahrzeugs und nimmt ein Gerät heraus.</summary>
    TakeOut,
    /// <summary>Zieht sich im Stehen um.</summary>
    Dress,
    /// <summary>Winkt aus einem Fenster um Hilfe, die andere Hand liegt auf der Fensterbank.</summary>
    Wave
}

/// <summary>
/// Gelenkwinkel einer Figur in Radiant, bezogen auf ihre Ruhehaltung. Die Figur blickt nach +Z, ihre linke Seite
/// liegt bei +X. Negative Drehung um X führt Arme und Beine nach vorn.
/// </summary>
public struct FigurePose
{
    public Vector3 Hips, Belly, Chest, Head;
    public Vector3 UpperArmLeft, LowerArmLeft, HandLeft, UpperArmRight, LowerArmRight, HandRight;
    public Vector3 ThighLeft, ShinLeft, FootLeft, ThighRight, ShinRight, FootRight;

    public static FigurePose Of(FigureActivity activity, double seconds)
    {
        var time = (float)seconds;
        float breath = Mathf.Sin(time * 1.7f) * 0.012f;
        float sway = Mathf.Sin(time * 0.6f) * 0.03f;
        switch (activity)
        {
            case FigureActivity.Spray:
                float push = Mathf.Sin(time * 9) * 0.008f;
                return new FigurePose
                {
                    Belly = new Vector3(0.10f, 0.15f, 0), Chest = new Vector3(0.10f + breath + push, 0.12f, 0), Head = new Vector3(-0.12f, -0.2f, 0),
                    UpperArmRight = new Vector3(0.15f, 0, 0), LowerArmRight = new Vector3(-0.75f + push, 0, 0), HandRight = new Vector3(0.45f, 0.1f, 0),
                    UpperArmLeft = new Vector3(-0.75f, 0, 0.12f), LowerArmLeft = new Vector3(-0.55f, -0.55f, 0), HandLeft = new Vector3(0, 0, 0.3f),
                    ThighLeft = new Vector3(-0.55f, 0, 0.05f), ShinLeft = new Vector3(0.60f, 0, 0), FootLeft = new Vector3(-0.05f, 0, 0),
                    ThighRight = new Vector3(0.32f, 0, -0.08f), ShinRight = new Vector3(0.25f, 0, 0), FootRight = new Vector3(-0.35f, 0, 0)
                };
            case FigureActivity.BraceHose:
                return new FigurePose
                {
                    Belly = new Vector3(0.22f, 0, 0), Chest = new Vector3(0.18f + breath, sway, 0), Head = new Vector3(-0.3f, 0, 0),
                    UpperArmRight = new Vector3(-0.35f, 0, 0), LowerArmRight = new Vector3(-0.6f, 0.15f, 0),
                    UpperArmLeft = new Vector3(-0.55f, 0, 0), LowerArmLeft = new Vector3(-0.65f, -0.35f, 0),
                    ThighLeft = new Vector3(-0.75f, 0, 0.08f), ShinLeft = new Vector3(0.95f, 0, 0), FootLeft = new Vector3(-0.2f, 0, 0),
                    ThighRight = new Vector3(0.15f, 0, -0.08f), ShinRight = new Vector3(0.55f, 0, 0), FootRight = new Vector3(-0.35f, 0, 0)
                };
            case FigureActivity.Kneel:
                float turn = Mathf.Sin(time * 3.2f) * 0.16f;
                return new FigurePose
                {
                    Belly = new Vector3(0.28f, 0, 0), Chest = new Vector3(0.25f + breath, turn * 0.4f, 0), Head = new Vector3(0.1f, 0, 0),
                    UpperArmRight = new Vector3(-0.55f + turn, 0, 0), LowerArmRight = new Vector3(-0.35f, 0.15f, 0),
                    UpperArmLeft = new Vector3(-0.60f - turn, 0, 0), LowerArmLeft = new Vector3(-0.40f, -0.25f, 0),
                    ThighLeft = new Vector3(-1.45f, 0.1f, 0.12f), ShinLeft = new Vector3(1.55f, 0, 0), FootLeft = new Vector3(-0.1f, 0, 0),
                    ThighRight = new Vector3(0.05f, 0, -0.08f), ShinRight = new Vector3(1.55f, 0, 0), FootRight = new Vector3(0.5f, 0, 0)
                };
            case FigureActivity.KneelSpray:
                return Of(FigureActivity.Kneel, seconds).WithUpperBodyOf(Of(FigureActivity.Spray, seconds));
            case FigureActivity.KneelBrace:
                return Of(FigureActivity.Kneel, seconds).WithUpperBodyOf(Of(FigureActivity.BraceHose, seconds));
            case FigureActivity.KneelCool:
                FigurePose cooling = Of(FigureActivity.KneelSpray, seconds);
                cooling.Belly.X -= 0.12f;
                cooling.Chest.X -= 0.22f;
                cooling.UpperArmRight.X -= 0.25f;
                cooling.LowerArmRight.X -= 0.25f;
                cooling.UpperArmLeft.X -= 0.30f;
                return cooling;
            case FigureActivity.UseTool:
                float strain = Mathf.Sin(time * 5) * 0.03f;
                return new FigurePose
                {
                    Belly = new Vector3(0.35f, 0, 0), Chest = new Vector3(0.28f + strain, 0, 0), Head = new Vector3(-0.15f, 0, 0),
                    UpperArmRight = new Vector3(-0.45f, 0, 0), LowerArmRight = new Vector3(-0.70f + strain, 0.1f, 0), HandRight = new Vector3(0.2f, 0, 0),
                    UpperArmLeft = new Vector3(-0.75f, 0, 0), LowerArmLeft = new Vector3(-0.40f + strain, -0.45f, 0),
                    ThighLeft = new Vector3(-0.75f, 0, 0.12f), ShinLeft = new Vector3(0.85f, 0, 0), FootLeft = new Vector3(-0.1f, 0, 0),
                    ThighRight = new Vector3(-0.10f, 0, -0.12f), ShinRight = new Vector3(0.65f, 0, 0), FootRight = new Vector3(-0.25f, 0, 0)
                };
            case FigureActivity.Climb:
                float step = Mathf.Sin(time * 6.5f);
                float up = Mathf.Max(0, step);
                float down = Mathf.Max(0, -step);
                return new FigurePose
                {
                    Belly = new Vector3(0.12f, 0, 0), Chest = new Vector3(0.08f, step * 0.08f, 0), Head = new Vector3(-0.15f, 0, 0),
                    UpperArmLeft = new Vector3(-1.5f - 0.5f * down, 0, 0), LowerArmLeft = new Vector3(-0.7f + 0.3f * down, 0, 0),
                    UpperArmRight = new Vector3(-1.5f - 0.5f * up, 0, 0), LowerArmRight = new Vector3(-0.7f + 0.3f * up, 0, 0),
                    ThighLeft = new Vector3(-0.15f - 1.05f * up, 0, 0), ShinLeft = new Vector3(0.2f + 1.2f * up, 0, 0), FootLeft = new Vector3(-0.1f * up, 0, 0),
                    ThighRight = new Vector3(-0.15f - 1.05f * down, 0, 0), ShinRight = new Vector3(0.2f + 1.2f * down, 0, 0), FootRight = new Vector3(-0.1f * down, 0, 0)
                };
            case FigureActivity.Carry:
                return new FigurePose
                {
                    Belly = new Vector3(-0.08f, 0, 0), Chest = new Vector3(-0.06f + breath, 0, 0), Head = new Vector3(0.15f, 0, 0),
                    UpperArmLeft = new Vector3(-0.45f, 0, 0.15f), LowerArmLeft = new Vector3(-1.05f, 0, 0),
                    UpperArmRight = new Vector3(-0.45f, 0, -0.15f), LowerArmRight = new Vector3(-1.05f, 0, 0),
                    ThighLeft = new Vector3(-0.12f, 0, 0.06f), ShinLeft = new Vector3(0.15f, 0, 0), ThighRight = new Vector3(0.05f, 0, -0.06f), ShinRight = new Vector3(0.1f, 0, 0)
                };
            case FigureActivity.BeCarried:
                return new FigurePose
                {
                    Belly = new Vector3(0.25f, 0, 0), Chest = new Vector3(0.2f, 0, 0), Head = new Vector3(-0.1f, 0.2f, 0),
                    UpperArmLeft = new Vector3(-0.5f, 0, 0), LowerArmLeft = new Vector3(-1.2f, -0.5f, 0), UpperArmRight = new Vector3(-0.4f, 0, 0), LowerArmRight = new Vector3(-1.1f, 0.5f, 0),
                    ThighLeft = new Vector3(-0.95f, 0, 0), ShinLeft = new Vector3(1.35f, 0, 0), ThighRight = new Vector3(-0.85f, 0, 0), ShinRight = new Vector3(1.25f, 0, 0)
                };
            case FigureActivity.Sit:
                return new FigurePose
                {
                    Belly = new Vector3(0.18f, 0, 0), Chest = new Vector3(0.2f + breath, 0, 0), Head = new Vector3(0.1f + sway, sway * 2, 0),
                    UpperArmLeft = new Vector3(-0.95f, 0, 0.1f), LowerArmLeft = new Vector3(-0.45f, -0.2f, 0), UpperArmRight = new Vector3(-0.95f, 0, -0.1f), LowerArmRight = new Vector3(-0.45f, 0.2f, 0),
                    ThighLeft = new Vector3(-2.2f, 0, 0.1f), ShinLeft = new Vector3(1.38f, 0, 0), FootLeft = new Vector3(0.75f, 0, 0),
                    ThighRight = new Vector3(-2.1f, 0, -0.1f), ShinRight = new Vector3(1.28f, 0, 0), FootRight = new Vector3(0.75f, 0, 0)
                };
            case FigureActivity.SitOnChair:
                float nod = Mathf.Sin(time * 0.45f) * 0.05f;
                return new FigurePose
                {
                    Belly = new Vector3(0.02f, 0, 0), Chest = new Vector3(0.05f + breath, sway, 0), Head = new Vector3(0.08f + nod, sway * 4, 0),
                    UpperArmLeft = new Vector3(-0.45f, 0, 0.06f), LowerArmLeft = new Vector3(-0.95f, -0.25f, 0),
                    UpperArmRight = new Vector3(-0.45f, 0, -0.06f), LowerArmRight = new Vector3(-0.95f + nod, 0.25f, 0),
                    ThighLeft = new Vector3(-1.5f, 0, 0.08f), ShinLeft = new Vector3(1.45f, 0, 0), FootLeft = new Vector3(0.05f, 0, 0),
                    ThighRight = new Vector3(-1.45f, 0, -0.08f), ShinRight = new Vector3(1.35f, 0, 0), FootRight = new Vector3(0.10f, 0, 0)
                };
            case FigureActivity.Cook:
                return new FigurePose
                {
                    Belly = new Vector3(0.06f, 0, 0), Chest = new Vector3(0.10f + breath, 0, 0), Head = new Vector3(0.28f, sway * 2, 0),
                    UpperArmRight = new Vector3(-0.60f + Mathf.Sin(time * 3) * 0.10f, 0, Mathf.Cos(time * 3) * 0.10f), LowerArmRight = new Vector3(-0.95f, 0.1f, 0),
                    UpperArmLeft = new Vector3(-0.40f, 0, 0.08f), LowerArmLeft = new Vector3(-0.80f, -0.2f, 0)
                };
            case FigureActivity.TakeOut:
                float draw = Mathf.Sin(time * 2.6f) * 0.22f;
                return new FigurePose
                {
                    Belly = new Vector3(0.10f - draw * 0.2f, 0, 0), Chest = new Vector3(0.12f, 0, 0), Head = new Vector3(0.02f, 0, 0),
                    UpperArmLeft = new Vector3(-1.15f + draw, 0, 0.05f), LowerArmLeft = new Vector3(-0.45f - draw, -0.1f, 0),
                    UpperArmRight = new Vector3(-1.15f + draw, 0, -0.05f), LowerArmRight = new Vector3(-0.45f - draw, 0.1f, 0),
                    ThighLeft = new Vector3(-0.25f, 0, 0.04f), ShinLeft = new Vector3(0.25f, 0, 0), ThighRight = new Vector3(0.12f, 0, -0.04f), ShinRight = new Vector3(0.10f, 0, 0)
                };
            case FigureActivity.Dress:
                // Abwechselnd ein Bein in die Hose, dann die Arme in die Jacke.
                float pull = Mathf.Sin(time * 3.4f);
                float leg = Mathf.Max(0, Mathf.Sin(time * 1.1f));
                return new FigurePose
                {
                    Belly = new Vector3(0.12f + 0.38f * leg, 0, 0), Chest = new Vector3(0.10f + 0.25f * leg, pull * 0.12f, 0), Head = new Vector3(0.2f, 0, 0),
                    UpperArmLeft = new Vector3(-0.75f - 0.25f * pull, 0, 0.20f), LowerArmLeft = new Vector3(-0.85f + 0.35f * pull, -0.3f, 0),
                    UpperArmRight = new Vector3(-0.75f + 0.25f * pull, 0, -0.20f), LowerArmRight = new Vector3(-0.85f - 0.35f * pull, 0.3f, 0),
                    ThighLeft = new Vector3(-1.15f * leg, 0, 0.05f), ShinLeft = new Vector3(1.35f * leg, 0, 0), ThighRight = new Vector3(-0.08f * leg, 0, -0.05f), ShinRight = new Vector3(0.12f * leg, 0, 0)
                };
            case FigureActivity.Wave:
                float wave = Mathf.Sin(time * 5.5f);
                return new FigurePose
                {
                    Belly = new Vector3(0.16f, 0, 0), Chest = new Vector3(0.10f + breath, sway, 0), Head = new Vector3(0.05f, sway * 3, 0),
                    UpperArmRight = new Vector3(-2.55f, 0, -0.25f + wave * 0.18f), LowerArmRight = new Vector3(-0.45f, 0, wave * 0.35f),
                    UpperArmLeft = new Vector3(-0.35f, 0, 0.12f), LowerArmLeft = new Vector3(-1.0f, -0.3f, 0)
                };
            case FigureActivity.Lie:
                return new FigurePose
                {
                    Chest = new Vector3(breath * 2, 0, 0), Head = new Vector3(0, sway * 2, 0),
                    UpperArmLeft = new Vector3(-0.15f, 0, 0), LowerArmLeft = new Vector3(-0.5f, -0.6f, 0), UpperArmRight = new Vector3(0.02f, 0, -0.05f),
                    ThighLeft = new Vector3(0, 0, 0.06f), ThighRight = new Vector3(-0.12f, 0, -0.08f), ShinRight = new Vector3(0.22f, 0, 0)
                };
            default:
                return new FigurePose
                {
                    Chest = new Vector3(breath, sway * 0.5f, 0), Head = new Vector3(0, sway * 3, 0),
                    UpperArmLeft = new Vector3(breath, 0, 0), UpperArmRight = new Vector3(-breath, 0, 0)
                };
        }
    }

    /// <param name="cycle">Schrittzyklus in Radiant, 2π entspricht zwei Schritten.</param>
    /// <param name="effort">0 langsames Gehen, 1 zügiges Laufen in Schutzkleidung.</param>
    public static FigurePose Stride(float cycle, float effort)
    {
        float swing = Mathf.Lerp(0.42f, 0.72f, effort);
        float left = Mathf.Sin(cycle);
        float arm = Mathf.Lerp(0.30f, 0.62f, effort);
        float elbow = Mathf.Lerp(0.15f, 1.0f, effort);
        var pose = new FigurePose
        {
            Hips = new Vector3(0, -left * 0.10f, 0),
            Belly = new Vector3(Mathf.Lerp(0.02f, 0.10f, effort), left * 0.08f, 0),
            Chest = new Vector3(Mathf.Lerp(0.02f, 0.10f, effort), left * 0.12f, 0),
            Head = new Vector3(Mathf.Lerp(0, -0.14f, effort), -left * 0.08f, 0),
            UpperArmLeft = new Vector3(left * arm + 0.12f * effort, 0, 0),
            UpperArmRight = new Vector3(-left * arm + 0.12f * effort, 0, 0),
            LowerArmLeft = new Vector3(-elbow + left * 0.2f, 0, 0),
            LowerArmRight = new Vector3(-elbow * 0.9f - left * 0.2f, 0, 0)
        };
        (pose.ThighLeft, pose.ShinLeft, pose.FootLeft) = Leg(cycle, swing, effort);
        (pose.ThighRight, pose.ShinRight, pose.FootRight) = Leg(cycle + Mathf.Pi, swing, effort);
        return pose;
    }

    /// <summary>Übernimmt Arme und Rücken der Haltung und behält die Schritte bei.</summary>
    public readonly FigurePose WithUpperBodyOf(in FigurePose other)
    {
        FigurePose pose = this;
        (pose.Belly, pose.Chest, pose.Head) = (other.Belly, other.Chest, other.Head);
        (pose.UpperArmLeft, pose.LowerArmLeft, pose.HandLeft) = (other.UpperArmLeft, other.LowerArmLeft, other.HandLeft);
        (pose.UpperArmRight, pose.LowerArmRight, pose.HandRight) = (other.UpperArmRight, other.LowerArmRight, other.HandRight);
        return pose;
    }

    /// <summary>Geduckt unter dem Rauch: Knie gebeugt, Rücken vorgeneigt, Blick nach vorn.</summary>
    public readonly FigurePose Crouched(float share)
    {
        FigurePose pose = this;
        pose.Belly.X += 0.38f * share;
        pose.Chest.X += 0.22f * share;
        pose.Head.X -= 0.50f * share;
        pose.ThighLeft.X -= 0.62f * share;
        pose.ThighRight.X -= 0.62f * share;
        pose.ShinLeft.X += 0.95f * share;
        pose.ShinRight.X += 0.95f * share;
        pose.FootLeft.X -= 0.33f * share;
        pose.FootRight.X -= 0.33f * share;
        return pose;
    }

    public readonly FigurePose Lerp(in FigurePose to, float weight) => new()
    {
        Hips = Hips.Lerp(to.Hips, weight), Belly = Belly.Lerp(to.Belly, weight), Chest = Chest.Lerp(to.Chest, weight), Head = Head.Lerp(to.Head, weight),
        UpperArmLeft = UpperArmLeft.Lerp(to.UpperArmLeft, weight), LowerArmLeft = LowerArmLeft.Lerp(to.LowerArmLeft, weight),
        HandLeft = HandLeft.Lerp(to.HandLeft, weight), UpperArmRight = UpperArmRight.Lerp(to.UpperArmRight, weight),
        LowerArmRight = LowerArmRight.Lerp(to.LowerArmRight, weight), HandRight = HandRight.Lerp(to.HandRight, weight),
        ThighLeft = ThighLeft.Lerp(to.ThighLeft, weight), ShinLeft = ShinLeft.Lerp(to.ShinLeft, weight), FootLeft = FootLeft.Lerp(to.FootLeft, weight),
        ThighRight = ThighRight.Lerp(to.ThighRight, weight), ShinRight = ShinRight.Lerp(to.ShinRight, weight), FootRight = FootRight.Lerp(to.FootRight, weight)
    };

    private static (Vector3 Thigh, Vector3 Shin, Vector3 Foot) Leg(float cycle, float swing, float effort)
    {
        float thigh = -Mathf.Sin(cycle) * swing - 0.12f * effort;
        float lift = Mathf.Max(0, Mathf.Cos(cycle + 0.45f));
        float knee = 0.10f + 0.15f * effort + lift * Mathf.Lerp(0.85f, 1.45f, effort);
        // Der Fuß bleibt am Boden flach und hängt nur beim Vorschwingen etwas nach.
        float foot = Mathf.Clamp(-(thigh + knee), -0.35f, 0.25f) * (1 - lift) + lift * 0.25f;
        return (new Vector3(thigh, 0, 0), new Vector3(knee, 0, 0), new Vector3(foot, 0, 0));
    }
}
