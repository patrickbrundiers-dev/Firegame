using System;
using System.Collections.Generic;
using FireCommand.Domain.Vehicles;
using FireCommand.Domain.World;

namespace FireCommand.Application.Vehicles
{
    /// <summary>
    /// Fahrphysik eines Fahrzeugs: Es zieht je nach Gewicht an, bremst mit begrenzter Kraft und rollt auf seiner
    /// Hinterachse, ohne seitlich zu rutschen.
    /// </summary>
    public sealed class VehicleMotion
    {
        /// <summary>Stärkste Bremsung, etwa wenn plötzlich jemand im Weg steht.</summary>
        public const double HardestBraking = 7;

        private const double TruckLength = 7;
        private const double VanLength = 5.5;

        /// <summary>So schnell baut sich der Schub auf, in m/s³. Sonst ruckt das Fahrzeug beim Anfahren.</summary>
        private const double Jerk = 5;

        /// <summary>Anteil des Schubs, der bei Höchstgeschwindigkeit fehlt.</summary>
        private const double LossAtTopSpeed = 0.7;

        /// <summary>Abstand der Hinterachse von der Fahrzeugmitte als Anteil der Länge.</summary>
        private const double RearAxle = 0.25;

        /// <summary>Größter Winkel zwischen Fahrtrichtung und Fahrzeug bei vollem Lenkeinschlag.</summary>
        private const double MostSlip = 26;
        private const double TightTurnPerMeter = 70;

        private const double SecondsToShift = 0.5;
        private const double BrakeLightThreshold = 0.6;
        private const double RollStep = 0.25;

        /// <summary>Erst auf den letzten Metern stellt sich ein Fahrzeug auf eine feste Richtung ein. Davor rollt es seinem Weg nach.</summary>
        internal const double ManoeuvreMeters = 4;

        /// <summary>Erst ab dieser Richtungsänderung blinkt das Fahrzeug.</summary>
        private const double SignalDegrees = 35;
        private const double SignalMeters = 28;

        private readonly List<double> _reverseHeadings = new List<double>();
        private bool _isReversing;
        private double _shifting;
        private int _reverseEnd = -1;
        private object _reversePath;

        public double Speed { get; private set; }

        /// <summary>Beschleunigung in Fahrtrichtung, negativ beim Bremsen.</summary>
        public double Acceleration { get; private set; }

        /// <summary>Fährt es rückwärts?</summary>
        public bool IsReversing => _isReversing && Speed > 0;

        public bool IsBraking => Acceleration < -BrakeLightThreshold;

        /// <summary>Drehung im letzten Schritt in Grad, nach rechts positiv.</summary>
        public double TurnPerStep { get; private set; }

        /// <summary>-1 blinkt links, 1 rechts, 0 gar nicht.</summary>
        public int Signal { get; private set; }

        /// <summary>Schub aus dem Stand. Ein volles Löschfahrzeug zieht viel träger an als ein Streifenwagen.</summary>
        public static double Pull(VehicleType type) => type.Length > TruckLength ? 2.4 : type.Length > VanLength ? 2.9 : 3.6;

        /// <summary>Abstand der Hinterachse von der Fahrzeugmitte.</summary>
        internal static double RearAxleOf(VehicleType type) => type.Length * RearAxle;

        /// <summary>Hält das Fahrzeug sofort an oder setzt eine feste Geschwindigkeit.</summary>
        internal void Set(double speed)
        {
            Speed = speed;
            Acceleration = 0;
            TurnPerStep = 0;
        }

        /// <summary>Gibt Gas oder bremst, bis die erlaubte Geschwindigkeit erreicht ist.</summary>
        internal void Approach(double allowed, VehicleType type, double grip, double seconds)
        {
            double before = Speed;
            if (allowed >= Speed)
            {
                double share = Speed / type.MaxSpeed;
                double pull = Pull(type) * (1 - LossAtTopSpeed * share * share);
                double gain = Math.Min(pull, Math.Max(0, Acceleration) + Jerk * seconds);
                Speed = Math.Min(allowed, Speed + gain * seconds);
            }
            else
            {
                Speed = Math.Max(allowed, Speed - HardestBraking * grip * seconds);
            }

            Acceleration = (Speed - before) / seconds;
        }

        /// <summary>Zwischen vorwärts und rückwärts steht das Fahrzeug kurz, bis der Gang eingelegt ist.</summary>
        internal bool IsShifting(bool reverse, double seconds)
        {
            if (reverse != _isReversing)
            {
                _isReversing = reverse;
                _shifting = SecondsToShift;
            }

            if (_shifting <= 0)
                return false;
            _shifting -= seconds;
            Set(0);
            return true;
        }

        /// <summary>Richtung nach einem gerollten Stück. Nur die Vorderachse lenkt, das Heck läuft hinterher.</summary>
        internal static double HeadingAfter(double heading, double course, double meters, VehicleType type)
        {
            double axle = RearAxleOf(type);
            for (double left = meters; left > 0.0001; left -= RollStep)
            {
                double off = RoadTraffic.AngleBetween(heading, course);
                double step = Math.Min(left, RollStep);
                double turn = Math.Sign(off) * Math.Min(Math.Abs(Math.Sin(off * Math.PI / 180)) * step / axle * 180 / Math.PI, Math.Abs(off));
                // Weiter lässt sich die Vorderachse nicht einschlagen. Enger geht es nur mit etwas Schlupf am Heck.
                double beyond = Math.Abs(off) - MostSlip;
                if (beyond > 0)
                    turn = Math.Sign(off) * Math.Max(Math.Abs(turn), Math.Min(beyond, TightTurnPerMeter * step));
                heading += turn;
            }

            return (heading % 360 + 360) % 360;
        }

        /// <summary>Richtung auf dem Weg zu einem Punkt, an dem sie feststeht.</summary>
        internal static double HeadingTowards(double heading, double goal, double meters, double distance, VehicleType type)
        {
            double most = meters / RearAxleOf(type) * 180 / Math.PI;
            double turn = RoadTraffic.AngleBetween(heading, goal) * Math.Min(1, meters / Math.Max(0.01, distance));
            return ((heading + Math.Max(-most, Math.Min(most, turn))) % 360 + 360) % 360;
        }

        /// <summary>
        /// Rückwärts führt das Heck. Die Richtung ergibt sich, wenn man den Weg vom Ende her vorwärts fährt.
        /// </summary>
        internal double HeadingInReverse(RoadTraffic.Driver driver, MapPoint position, double heading, double meters)
        {
            if (_reversePath != driver.Path || driver.NextPoint > _reverseEnd)
                PlanReverse(driver, position);
            int index = driver.NextPoint - (_reverseEnd - _reverseHeadings.Count + 1);
            MapPoint next = driver.Path[driver.NextPoint].Position;
            double before = index > 0 ? _reverseHeadings[index - 1] : heading;
            double length = index > 0 ? driver.Path[driver.NextPoint - 1].Position.DistanceTo(next) : position.DistanceTo(next);
            double share = length < 0.01 ? 1 : 1 - Math.Max(0, position.DistanceTo(next) - meters) / length;
            double planned = before + RoadTraffic.AngleBetween(before, _reverseHeadings[index]) * Math.Min(1, Math.Max(0, share));
            double axle = RearAxleOf(driver.Vehicle.Type);
            double most = meters / axle * 180 / Math.PI;
            double turned = heading + Math.Max(-most, Math.Min(most, RoadTraffic.AngleBetween(heading, planned)));
            return (turned % 360 + 360) % 360;
        }

        private void PlanReverse(RoadTraffic.Driver driver, MapPoint position)
        {
            _reversePath = driver.Path;
            _reverseEnd = driver.NextPoint;
            while (_reverseEnd + 1 < driver.Path.Count && driver.Path[_reverseEnd + 1].Reverse)
                _reverseEnd++;
            _reverseHeadings.Clear();
            double heading = driver.Path[_reverseEnd].Heading;
            for (int i = _reverseEnd; i >= driver.NextPoint; i--)
            {
                MapPoint from = driver.Path[i].Position;
                MapPoint to = i > driver.NextPoint ? driver.Path[i - 1].Position : position;
                double length = from.DistanceTo(to);
                if (!double.IsNaN(driver.Path[i].Heading))
                    heading = driver.Path[i].Heading;
                if (double.IsNaN(heading))
                    heading = length < 0.01 ? driver.Pose.HeadingDegrees : RoadTraffic.Course(from, to);
                _reverseHeadings.Add(heading);
                if (length > 0.01)
                    heading = HeadingAfter(heading, RoadTraffic.Course(from, to), length, driver.Vehicle.Type);
            }

            _reverseHeadings.Reverse();
        }

        internal void Turned(double degrees) => TurnPerStep = degrees;

        /// <summary>Setzt den Blinker nach dem Weg, der vor dem Fahrzeug liegt.</summary>
        internal void LookAhead(VehiclePose pose, IReadOnlyList<DrivingPoint> path, int nextPoint)
        {
            Signal = 0;
            double meters = 0;
            MapPoint from = pose.Position;
            for (int i = nextPoint; i < path.Count && meters < SignalMeters; i++)
            {
                DrivingPoint next = path[i];
                double length = from.DistanceTo(next.Position);
                if (length > 0.05)
                {
                    double off = RoadTraffic.AngleBetween(pose.HeadingDegrees, RoadTraffic.Course(from, next.Position) + (next.Reverse ? 180 : 0));
                    if (Math.Abs(off) > SignalDegrees)
                    {
                        Signal = Math.Sign(off) * (next.Reverse ? -1 : 1);
                        return;
                    }
                }

                meters += length;
                from = next.Position;
            }
        }
    }
}
