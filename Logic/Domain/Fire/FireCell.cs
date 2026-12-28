using System;
using System.Collections.Generic;
using System.Linq;

namespace FireCommand.Domain.Fire
{
    /// <summary>
    /// Wohnung oder Hallenabschnitt als kleinste Einheit des Brandes. Anteile liegen zwischen 0 und 1, dazu kommen
    /// Temperatur, Rauchgrenze und Brandleistung in ihren üblichen Einheiten.
    /// </summary>
    public sealed class FireCell
    {
        /// <summary>Brandleistung, bei der alles in der Einheit brennt.</summary>
        public const double FullHeatRelease = 5;

        public const double RoomHeight = 2.5;
        public const double OutsideTemperature = 20;

        private const double SightInClearAir = 20;
        private const double SightInDenseSmoke = 0.5;
        private const double DepthOfDenseSmoke = 2.3;
        private const double DepthOfSteam = 0.6;
        private const double SmokeAboveFire = 0.75;

        private static readonly double[] Shares = { 0.30, 0.15, 0.20, 0.15, 0.20 };

        /// <summary>Von innen löscht der Trupp vom Brandherd aus nach hinten, durchs Fenster trifft Wasser zuerst, was dort steht.</summary>
        private static readonly int[] FromWindow = { 3, 0, 1, 2, 4 };

        private readonly FireSeat[] _seats = Shares.Select((share, index) => new FireSeat(index, share)).ToArray();

        public FireCell(int floor, int column, double heatResistance)
        {
            Floor = floor;
            Column = column;
            HeatResistance = heatResistance;
        }

        /// <summary>0 ist das Erdgeschoss.</summary>
        public int Floor { get; }

        /// <summary>0 ist die westlichste Wohnung.</summary>
        public int Column { get; }

        public FireCellState State { get; internal set; }

        /// <summary>Brandleistung als Anteil von <see cref="FullHeatRelease"/>, Summe über alle Brandstellen.</summary>
        public double Intensity { get; private set; }

        public double Fuel { get; internal set; } = 1;

        /// <summary>Füllung mit Rauch, 1 bis fast zum Boden.</summary>
        public double Smoke { get; internal set; }

        /// <summary>Brandstellen der Einheit, die erste ist der Ausgangspunkt.</summary>
        public IReadOnlyList<FireSeat> Seats => _seats;

        /// <summary>Brandstelle, die der Trupp als nächste ablöscht, null ohne Flammen.</summary>
        public FireSeat NextSeat => Array.Find(_seats, seat => seat.Burn > 0);

        /// <summary>Brandleistung in Megawatt.</summary>
        public double HeatRelease => Intensity * FullHeatRelease;

        /// <summary>Temperatur der Rauchschicht unter der Decke in °C.</summary>
        public double Temperature { get; internal set; } = OutsideTemperature;

        /// <summary>Höhe der Rauchgrenze über dem Boden in Metern. Darunter ist die Sicht besser.</summary>
        public double SmokeBase => Math.Clamp(RoomHeight - DepthOfDenseSmoke * Filling - DepthOfSteam * Steam, 0.1, RoomHeight);

        /// <summary>Sichtweite im Rauch in Metern.</summary>
        public double Sight => SightInDenseSmoke + (SightInClearAir - SightInDenseSmoke) * Math.Pow(1 - Filling, 3) * (1 - Steam / 2);

        /// <summary>Über einem Feuer steht der Rauch schon dicht unter der Decke, bevor er die ganze Wohnung füllt.</summary>
        private double Filling => Math.Max(Smoke, Math.Min(SmokeAboveFire, Intensity * 2));

        /// <summary>Wasserdampf in der Raumluft, 0 bis 1.</summary>
        public double Steam { get; internal set; }

        /// <summary>Unverbrannte, zündfähige Rauchgase. Sie sammeln sich, wenn dem Feuer Luft fehlt.</summary>
        public double UnburntGas { get; internal set; }

        /// <summary>Die Hitze hat die Scheiben platzen lassen, das Feuer bekommt Luft und schlägt heraus.</summary>
        public bool HasBrokenWindows { get; internal set; }

        /// <summary>Ein Trupp hat die Tür zum Brandraum geöffnet.</summary>
        public bool HasOpenDoor { get; internal set; }

        /// <summary>Ein verschlossenes Tor hält Wasser und Luft ab. Von außen lässt sich nur das Tor kühlen.</summary>
        public bool HasLockedGate { get; internal set; }

        /// <summary>Der ganze Raum hat durchgezündet.</summary>
        public bool HasFlashedOver { get; internal set; }

        /// <summary>Angesammelte Rauchgase brennen gerade schlagartig ab.</summary>
        public bool IsFlashing { get; internal set; }

        /// <summary>Dem Feuer fehlt Luft, es brennt schwächer, als der Brennstoff zuließe.</summary>
        public bool IsStarvedOfAir { get; internal set; }

        /// <summary>Sichtbarer Schaden, den auch gelöschte Einheiten behalten.</summary>
        public DamageLevel Damage => Fuel switch
        {
            > 0.97 => DamageLevel.None,
            > 0.75 => DamageLevel.Sooted,
            > 0.35 => DamageLevel.Burnt,
            _ => DamageLevel.Gutted
        };

        /// <summary>Glut nach dem Löschen, 1 unberührt, 0 abgelöscht oder erkaltet.</summary>
        public double Embers { get; internal set; }

        /// <summary>Ein Rauchvorhang in der Tür hält den Rauch zurück.</summary>
        public bool HasSmokeCurtain { get; internal set; }

        /// <summary>Nässe einer noch unversehrten Einheit durch eine Riegelstellung, 1 durchnässt. Sie hält die Hitze ab.</summary>
        public double Moisture { get; internal set; }

        internal double SecondsSmouldering { get; set; }
        internal double Heat { get; set; }
        internal double HeatResistance { get; }

        /// <summary>Belastung der Scheiben durch heißen Rauch.</summary>
        internal double WindowStress { get; set; }

        /// <summary>Lässt das Feuer wachsen: erst wachsen brennende Stellen, dann springt es auf die nächste trockene über.</summary>
        internal void Grow(double amount)
        {
            const double burnToSpread = 0.55;
            const double dry = 0.3;
            while (amount > 1e-9)
            {
                List<FireSeat> growing = _seats.Where(seat => seat.Burn > 0 && seat.Burn < 1).ToList();
                if (growing.All(seat => seat.Burn >= burnToSpread) || HasFlashedOver)
                {
                    // Bei durchgezündetem Raum brennt alles Trockene zugleich, sonst folgt eine Stelle der anderen.
                    IEnumerable<FireSeat> next = _seats.Where(seat => seat.Burn <= 0 && seat.Wetness < dry);
                    growing.AddRange(HasFlashedOver ? next : next.Take(1));
                }

                if (growing.Count == 0)
                    growing = _seats.Where(seat => seat.Burn < 1).ToList();
                if (growing.Count == 0)
                    break;

                double part = amount / growing.Count;
                foreach (FireSeat seat in growing)
                {
                    double added = Math.Min(part, (1 - seat.Burn) * seat.Share);
                    seat.Burn = Math.Min(1, seat.Burn + added / seat.Share);
                    amount -= added;
                }
            }

            Intensity = Math.Min(1, _seats.Sum(seat => seat.Burn * seat.Share));
        }

        /// <summary>Schwächt alle Brandstellen gleichmäßig.</summary>
        internal void ScaleTo(double intensity)
        {
            if (Intensity <= 0)
                return;

            double factor = Math.Max(0, intensity) / Intensity;
            foreach (FireSeat seat in _seats)
                seat.Burn = Math.Min(1, seat.Burn * factor);
            Intensity = Math.Max(0, intensity);
        }

        /// <summary>Löscht eine Brandstelle nach der anderen ab.</summary>
        internal void Extinguish(double amount, bool throughWindow)
        {
            Intensity = Math.Max(0, Intensity - amount);
            foreach (FireSeat seat in throughWindow ? FromWindow.Select(index => _seats[index]) : _seats)
            {
                if (seat.Burn <= 0)
                    continue;

                double taken = Math.Min(amount, seat.Burn * seat.Share);
                seat.Burn = Math.Max(0, seat.Burn - taken / seat.Share);
                seat.Wetness = Math.Min(1, seat.Wetness + taken / seat.Share * 2);
                amount -= taken;
                if (amount <= 1e-9)
                    break;
            }

            if (Intensity > 1e-6)
                return;
            foreach (FireSeat seat in _seats)
                seat.Burn = 0;
            Intensity = 0;
        }
    }
}
