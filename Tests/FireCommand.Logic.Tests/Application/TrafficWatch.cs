using System;
using System.Collections.Generic;
using System.Linq;
using FireCommand.Application.Vehicles;
using FireCommand.Domain.World;

namespace FireCommand.Application.Tests
{
    /// <summary>Misst über einen ganzen Dienst, wie lange Fahrzeuge ineinander stehen oder quer zur eigenen Richtung fahren.</summary>
    internal sealed class TrafficWatch
    {
        /// <summary>Mehr als das ist in keiner Kurve möglich, das Fahrzeug würde seitwärts rutschen.</summary>
        private const double LargestSlip = 30;

        private readonly RoadTraffic _traffic;

        public TrafficWatch(RoadTraffic traffic)
        {
            _traffic = traffic;
        }

        public double SecondsTouching { get; private set; }
        public double SecondsSliding { get; private set; }

        /// <summary>Auffällige Fahrzeuge mit Ort, damit ein fehlgeschlagener Test die Stelle nennt.</summary>
        public HashSet<string> Findings { get; } = new HashSet<string>();

        public void Tick(double seconds)
        {
            List<string> ids = _traffic.Vehicles.Concat(_traffic.PrivateCars).Select(vehicle => vehicle.Id).ToList();
            for (int i = 0; i < ids.Count; i++)
            {
                if (IsSliding(ids[i]))
                {
                    SecondsSliding += seconds;
                    Findings.Add("quer: " + Describe(ids[i]));
                }

                string touched = ids.Skip(i + 1).FirstOrDefault(other => Touch(ids[i], other));
                if (touched != null)
                {
                    SecondsTouching += seconds;
                    Findings.Add($"berührt: {Describe(ids[i])} und {Describe(touched)}");
                }
            }
        }

        private string Describe(string id)
        {
            VehiclePose pose = _traffic.PoseOf(id);
            return $"{id} bei {pose.Position.X:0}/{pose.Position.Z:0}, {pose.HeadingDegrees:0} Grad";
        }

        private bool IsSliding(string id)
        {
            VehiclePose now = _traffic.PoseOf(id);
            VehiclePose before = _traffic.PreviousPoseOf(id);
            if (now.Position.DistanceTo(before.Position) < 0.02)
                return false;
            double course = Math.Atan2(now.Position.X - before.Position.X, now.Position.Z - before.Position.Z);
            double slip = Math.Asin(Math.Abs(Math.Sin(course - now.HeadingDegrees * Math.PI / 180))) * 180 / Math.PI;
            return slip > LargestSlip;
        }

        private bool Touch(string a, string b)
        {
            List<MapPoint> cornersA = CornersOf(a);
            List<MapPoint> cornersB = CornersOf(b);
            foreach (double degrees in new[] { a, b }.SelectMany(id => new[] { 0.0, 90 }.Select(turn => _traffic.PoseOf(id).HeadingDegrees + turn)))
            {
                double angle = degrees * Math.PI / 180;
                double Along(MapPoint point) => point.X * Math.Sin(angle) + point.Z * Math.Cos(angle);
                if (cornersA.Max(Along) <= cornersB.Min(Along) || cornersB.Max(Along) <= cornersA.Min(Along))
                    return false;
            }

            return true;
        }

        private List<MapPoint> CornersOf(string id)
        {
            double length = _traffic.VehicleOf(id).Type.Length / 2;
            double width = _traffic.VehicleOf(id).Type.Width / 2;
            VehiclePose pose = _traffic.PoseOf(id);
            return new List<MapPoint> { pose.Local(length, width), pose.Local(length, -width), pose.Local(-length, width), pose.Local(-length, -width) };
        }
    }
}
