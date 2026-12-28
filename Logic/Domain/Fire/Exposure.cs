using System;
using System.Collections.Generic;
using System.Linq;
using FireCommand.Domain.World;

namespace FireCommand.Domain.Fire
{
    public enum ExposureKind
    {
        House,
        Tree,
        Car
    }

    public enum ExposureState
    {
        Safe,
        Burning,
        Extinguished,
        BurntOut
    }

    /// <summary>
    /// Etwas neben dem Brandobjekt, auf das Strahlungswärme überspringen kann: Nachbarhaus, Baum oder geparktes Auto.
    /// Beim Haus brennen Fassade und Dachüberstand, die Räume dahinter sind nicht einzeln abgebildet.
    /// </summary>
    public sealed class Exposure
    {
        private const double LitersToSoak = 40;
        private const double SecondsToDry = 60;
        private const double HeatPerLiter = 0.006;
        private const double ShieldOfMoisture = 0.9;
        private const double CoolingPerSecond = 0.004;
        private const double IntensityAtIgnition = 0.08;

        private readonly Material _material;

        public Exposure(string id, ExposureKind kind, MapArea area)
        {
            Id = id;
            Kind = kind;
            Area = area;
            _material = Materials[kind];
        }

        /// <summary>ID in der Stadt, bei Häusern die des Gebäudes.</summary>
        public string Id { get; }
        public ExposureKind Kind { get; }
        public MapArea Area { get; }
        public ExposureState State { get; private set; }

        /// <summary>Aufgenommene Wärme, bei 1 entzündet es sich.</summary>
        public double Heat { get; private set; }

        /// <summary>Nässe durch die Riegelstellung, 0 bis 1.</summary>
        public double Moisture { get; private set; }

        /// <summary>Stärke des eigenen Feuers, 0 bis 1.</summary>
        public double Intensity { get; private set; }

        /// <summary>Rest an Brennstoff, 0 bis 1.</summary>
        public double Fuel { get; private set; } = 1;

        /// <summary>Strahlung, die gerade ankommt, in kW je m².</summary>
        public double Radiation { get; internal set; }

        /// <summary>Brandleistung in Kilowatt.</summary>
        public double Kilowatts => Intensity * _material.Kilowatts;

        public bool IsBurning => State == ExposureState.Burning;

        /// <summary>Wie schwer der Verlust im Vergleich zum Brandobjekt wiegt.</summary>
        public double Weight => _material.Weight;

        /// <summary>Geschätzte Zeit bis zur Entzündung. Unendlich, wenn die Wärme dafür nicht reicht.</summary>
        public double SecondsToIgnite => State == ExposureState.Safe && Rate > 0 ? (1 - Heat) / Rate : double.PositiveInfinity;

        /// <summary>Wärme, die je Sekunde dazukommt. Unterhalb der Mindeststrahlung kühlt der Gegenstand schneller, als er sich aufheizt.</summary>
        private double Rate => Math.Max(0, Radiation * (1 - ShieldOfMoisture * Moisture) - _material.LeastRadiation) / _material.Dose;

        /// <summary>Löscht oder kühlt.</summary>
        public void ApplyWater(double liters)
        {
            Moisture = Math.Min(1, Moisture + liters / LitersToSoak);
            Heat = Math.Max(0, Heat - liters * HeatPerLiter);
            if (!IsBurning)
                return;

            Intensity -= liters / _material.LitersToExtinguish;
            if (Intensity > 0)
                return;

            Intensity = 0;
            Heat = 0;
            State = ExposureState.Extinguished;
        }

        internal void Tick(double seconds)
        {
            Moisture = Math.Max(0, Moisture - seconds / SecondsToDry);
            if (State == ExposureState.Safe)
            {
                double rate = Rate;
                Heat = Math.Max(0, Heat + (rate > 0 ? rate : -CoolingPerSecond) * seconds);
                if (Heat < 1)
                    return;

                State = ExposureState.Burning;
                Intensity = IntensityAtIgnition;
            }

            if (!IsBurning)
                return;

            Fuel = Math.Max(0, Fuel - Intensity * seconds / _material.SecondsOfFuel);
            Intensity = Math.Min(Math.Min(1, Fuel * 4), Intensity + _material.GrowthPerSecond * seconds);
            if (Fuel > 0.02)
                return;

            Intensity = 0;
            State = ExposureState.BurntOut;
        }

        /// <param name="LeastRadiation">Darunter entzündet sich nichts, in kW/m².</param>
        /// <param name="Dose">Nötige Wärmemenge oberhalb davon, in kJ/m². Verkürzt wie der übrige Brandverlauf, Funkenflug ist eingerechnet.</param>
        private sealed record Material(
            double LeastRadiation, double Dose, double GrowthPerSecond, double SecondsOfFuel, double Kilowatts, double LitersToExtinguish, double Weight);

        private static readonly Dictionary<ExposureKind, Material> Materials = new Dictionary<ExposureKind, Material>
        {
            { ExposureKind.House, new Material(2.5, 300, 0.006, 400, 8000, 260, 0.5) },
            { ExposureKind.Tree, new Material(2, 150, 0.03, 60, 3000, 60, 0.04) },
            { ExposureKind.Car, new Material(2.5, 250, 0.008, 240, 4000, 80, 0.12) }
        };
    }

    /// <summary>Alles, worauf ein Brand übergreifen kann. Die Wärme kommt als Strahlung von einer Punktquelle je Brandstelle.</summary>
    public sealed class Surroundings
    {
        /// <summary>Weiter weg reicht die Strahlung auch bei Vollbrand nicht.</summary>
        public const double Reach = 14;

        /// <summary>Anteil der Brandleistung, den Flammen abstrahlen.</summary>
        private const double RadiantShare = 0.35;

        /// <summary>Hinter heilen Scheiben kommt kaum Wärme heraus, durch geplatzte etwa die Hälfte.</summary>
        private const double ShareThroughGlass = 0.04;
        private const double ShareThroughWindows = 0.5;
        private const double LeastDistance = 2;

        private readonly List<Exposure> _all = new List<Exposure>();

        public IReadOnlyList<Exposure> All => _all;

        public bool IsBurning => _all.Exists(exposure => exposure.IsBurning);

        /// <summary>Gewichteter Schaden, bezogen auf das Brandobjekt.</summary>
        public double Damage => _all.Sum(exposure => (1 - exposure.Fuel) * exposure.Weight);

        /// <summary>Nimmt auf, was nah genug steht.</summary>
        /// <returns>false, wenn es zu weit weg ist oder Wand an Wand steht. Dann hält eine Brandwand das Feuer auf.</returns>
        public bool Add(MapArea site, Exposure exposure)
        {
            double distance = Distance(site, exposure.Area);
            bool sharesWall = exposure.Kind == ExposureKind.House && distance < 0.5;
            if (distance > Reach || sharesWall)
                return false;

            _all.Add(exposure);
            return true;
        }

        internal void Tick(BuildingFire fire, MapArea site, bool isEnclosed, double seconds)
        {
            if (_all.Count == 0)
                return;

            foreach (Exposure exposure in _all)
                exposure.Radiation = exposure.State == ExposureState.Safe ? RadiationAt(exposure, fire, site, isEnclosed) : 0;
            foreach (Exposure exposure in _all)
                exposure.Tick(seconds);
        }

        private double RadiationAt(Exposure exposure, BuildingFire fire, MapArea site, bool isEnclosed)
        {
            double width = site.Width / fire.Columns;
            double sum = 0;
            foreach (FireCell cell in fire.Cells)
            {
                if (cell.Intensity <= 0)
                    continue;

                double share = !isEnclosed || (fire.HasCollapsed && cell.Floor == fire.Floors - 1) ? 1
                    : cell.HasBrokenWindows ? ShareThroughWindows : ShareThroughGlass;
                var room = new MapArea(new MapPoint(site.West + (cell.Column + 0.5) * width, site.Center.Z), width, site.Depth);
                sum += Radiation(cell.HeatRelease * 1000 * share, Distance(room, exposure.Area));
            }

            return sum + _all.Where(other => other != exposure && other.IsBurning).Sum(other => Radiation(other.Kilowatts, Distance(other.Area, exposure.Area)));
        }

        private static double Radiation(double kilowatts, double distance)
        {
            double meters = Math.Max(LeastDistance, distance);
            return RadiantShare * kilowatts / (4 * Math.PI * meters * meters);
        }

        private static double Distance(MapArea a, MapArea b)
        {
            double x = Math.Max(0, Math.Max(b.West - a.East, a.West - b.East));
            double z = Math.Max(0, Math.Max(b.South - a.North, a.South - b.North));
            return Math.Sqrt(x * x + z * z);
        }
    }
}
