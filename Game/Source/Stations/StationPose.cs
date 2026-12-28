using FireCommand.Application.Units;
using FireCommand.Domain.World;
using FireCommand.Game.Units;

namespace FireCommand.Game.Stations;

/// <summary>Übersetzt, was jemand in der Wache tut, in Haltung und Schritte der Figur.</summary>
public static class StationPose
{
    private const float TreadmillSpeed = 2.8f;

    public static (FigureActivity Activity, float Speed) Of(StationLife life, string unitId) => life.ActivityOf(unitId) switch
    {
        StationActivity.Dressing or StationActivity.Undressing => (FigureActivity.Dress, 0),
        StationActivity.Resting => life.PastimeOf(unitId) switch
        {
            StationPastime.Sit => (FigureActivity.SitOnChair, 0),
            StationPastime.Cook => (FigureActivity.Cook, 0),
            StationPastime.Lie => (FigureActivity.Lie, 0),
            StationPastime.Run => (FigureActivity.Idle, TreadmillSpeed),
            _ => (FigureActivity.Idle, 0)
        },
        _ => (FigureActivity.Idle, (float)life.SpeedOf(unitId))
    };
}
