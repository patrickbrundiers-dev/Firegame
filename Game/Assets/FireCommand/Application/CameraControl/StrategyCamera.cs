using System;
using FireCommand.Domain.World;

namespace FireCommand.Application.CameraControl
{
    /// <summary>
    /// Zustand der Strategiekamera: Blickpunkt am Boden, Drehung und Abstand.
    /// Der Blickpunkt bleibt immer innerhalb der Karte.
    /// </summary>
    public sealed class StrategyCamera
    {
        private readonly double _halfWidth;
        private readonly double _halfDepth;
        private readonly double _minDistance;
        private readonly double _maxDistance;

        public StrategyCamera(double mapWidth, double mapDepth, double minDistance, double maxDistance)
        {
            if (!(mapWidth > 0)) throw new ArgumentOutOfRangeException(nameof(mapWidth));
            if (!(mapDepth > 0)) throw new ArgumentOutOfRangeException(nameof(mapDepth));
            if (!(minDistance > 0)) throw new ArgumentOutOfRangeException(nameof(minDistance));
            if (!(maxDistance >= minDistance)) throw new ArgumentOutOfRangeException(nameof(maxDistance));

            _halfWidth = mapWidth / 2;
            _halfDepth = mapDepth / 2;
            _minDistance = minDistance;
            _maxDistance = maxDistance;
            Distance = maxDistance;
        }

        public MapPoint Focus { get; private set; }

        /// <summary>Blickrichtung in Grad von 0 bis unter 360. 0 blickt nach Norden, 90 nach Osten.</summary>
        public double YawDegrees { get; private set; }

        /// <summary>Abstand zum Blickpunkt in Metern.</summary>
        public double Distance { get; private set; }

        public void LookAt(MapPoint point)
        {
            Focus = new MapPoint(
                Math.Clamp(point.X, -_halfWidth, _halfWidth),
                Math.Clamp(point.Z, -_halfDepth, _halfDepth));
        }

        /// <summary>Verschiebt den Blickpunkt in Metern, bezogen auf die aktuelle Blickrichtung.</summary>
        public void Pan(double right, double forward)
        {
            double yaw = YawDegrees * Math.PI / 180;
            double sin = Math.Sin(yaw);
            double cos = Math.Cos(yaw);
            LookAt(new MapPoint(
                Focus.X + right * cos + forward * sin,
                Focus.Z - right * sin + forward * cos));
        }

        public void Rotate(double degrees)
        {
            double yaw = (YawDegrees + degrees) % 360;
            if (yaw < 0) yaw += 360;
            YawDegrees = yaw >= 360 ? 0 : yaw;
        }

        /// <summary>Positive Schritte zoomen heran, negative heraus.</summary>
        public void Zoom(double steps)
        {
            Distance = Math.Clamp(Distance * Math.Pow(0.9, steps), _minDistance, _maxDistance);
        }
    }
}
