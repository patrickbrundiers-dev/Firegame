using System;
using System.Collections.Generic;
using System.Linq;
using FireCommand.Core;

namespace FireCommand.Domain.Fire
{
    public enum FireCellState
    {
        Intact,
        Burning,
        Extinguished,
        BurntOut
    }

    /// <summary>Schadensstufen einer Wohnung, eines Hallenabschnitts oder eines Autos.</summary>
    public enum DamageLevel
    {
        None,
        /// <summary>Verrußt, die Scheiben sind geplatzt.</summary>
        Sooted,
        /// <summary>Einrichtung zerstört, Fenster und Türen verbrannt.</summary>
        Burnt,
        /// <summary>Ausgebrannt, tragende Teile sind geschwächt.</summary>
        Gutted
    }

    /// <summary>Wohnung als kleinste Einheit des Brandes. Alle Werte liegen zwischen 0 und 1.</summary>
    public sealed class FireCell
    {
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
        public double Intensity { get; internal set; }
        public double Fuel { get; internal set; } = 1;
        public double Smoke { get; internal set; }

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

        internal double SecondsSmouldering { get; set; }
        internal double Heat { get; set; }
        internal double HeatResistance { get; }
    }

    /// <summary>
    /// Vereinfachter, reproduzierbarer Brandverlauf in einem Gebäude aus Wohnungen. Keine wissenschaftliche
    /// Brandsimulation. Feuer greift nach oben am schnellsten über, Wasser senkt die Intensität.
    /// </summary>
    public sealed class BuildingFire
    {
        private const double GrowthPerSecond = 0.007;
        private const double FuelPerSecond = 1.0 / 300;
        private const double BurntOutFuel = 0.02;
        private const double LitersToExtinguish = 260;
        private const double SmokePerSecond = 0.02;
        private const double SmokeExchangePerSecond = 0.008;
        private const double SmokeClearingPerSecond = 0.004;
        private const double SmokeClearingWithoutRoof = 0.03;

        private const double LeakThroughCurtain = 0.35;
        private const double SmokeClearingWithFan = 0.035;

        /// <summary>Der Lüfter führt auch dem Feuer Luft zu.</summary>
        private const double GrowthWithFan = 1.6;
        private const double SecondsToRekindle = 220;
        private const double RekindledIntensity = 0.1;
        private const double FuelToRekindle = 0.15;
        private const double LitersToCool = 200;

        private const double SecondsToIgniteAbove = 85;
        private const double SecondsToIgniteBeside = 140;
        private const double SecondsToIgniteBelow = 350;

        private readonly FireCell[] _cells;
        private readonly bool _leavesEmbers;

        /// <param name="leavesEmbers">Bleiben nach dem Löschen Glutnester zurück? In Gebäuden ja, an Autos nicht.</param>
        public BuildingFire(int floors, int columns, SeededRandom random, bool leavesEmbers = false)
        {
            _leavesEmbers = leavesEmbers;
            Floors = floors;
            Columns = columns;
            _cells = new FireCell[floors * columns];
            for (int i = 0; i < _cells.Length; i++)
                _cells[i] = new FireCell(i / columns, i % columns, 0.85 + 0.3 * random.NextDouble());
        }

        public int Floors { get; }
        public int Columns { get; }
        public IReadOnlyList<FireCell> Cells => _cells;
        public bool IsBurning => _cells.Any(cell => cell.State == FireCellState.Burning);

        /// <summary>Irgendwo glimmt nach dem Löschen noch etwas.</summary>
        public bool HasEmbers => _cells.Any(cell => cell.Embers > 0);

        /// <summary>So oft ist Feuer aus einem Glutnest wieder aufgeflammt.</summary>
        public int Rekindled { get; private set; }

        /// <summary>Ein Lüfter bläst Luft durch das Gebäude.</summary>
        public bool IsVentilated { get; set; }

        /// <summary>Dichtester Rauch im Gebäude, 0 bis 1.</summary>
        public double MaxSmoke => _cells.Max(cell => cell.Smoke);

        /// <summary>Das Dach ist eingestürzt.</summary>
        public bool HasCollapsed { get; private set; }

        /// <summary>
        /// Ausgebrannte Einheiten tragen das Dach nicht mehr. Ab einem Drittel ohne Halt droht der Einsturz.
        /// </summary>
        public bool IsUnstable => Columns > 1 && _cells.Count(cell => cell.Floor == Floors - 1 && cell.Damage >= DamageLevel.Gutted) * 3 >= Columns;

        /// <summary>Lässt das Dach einstürzen. Was darunter noch brennt, wird teilweise erstickt.</summary>
        public void Collapse()
        {
            HasCollapsed = true;
            foreach (FireCell cell in _cells.Where(cell => cell.Floor == Floors - 1))
                cell.Intensity *= 0.5;
        }

        /// <summary>Anteil des zerstörten Inventars, 0 bis 1.</summary>
        public double Damage => _cells.Average(cell => 1 - cell.Fuel);

        public FireCell CellAt(int floor, int column) => _cells[floor * Columns + column];

        public void Ignite(FireCell cell, double intensity)
        {
            if (cell.State != FireCellState.Intact)
                return;

            cell.State = FireCellState.Burning;
            cell.Intensity = intensity;
        }

        /// <param name="liters">Wasser, das den Brand tatsächlich erreicht.</param>
        public void ApplyWater(FireCell cell, double liters)
        {
            if (cell.State != FireCellState.Burning)
            {
                Cool(cell, liters / LitersToCool);
                return;
            }

            cell.Intensity -= liters / LitersToExtinguish;
            if (cell.Intensity > 0)
                return;

            cell.Intensity = 0;
            cell.State = FireCellState.Extinguished;
            cell.SecondsSmouldering = 0;
            cell.Embers = _leavesEmbers ? 1 : 0;
        }

        /// <summary>Hängt einen Rauchvorhang in die Tür. Der Rauch bleibt in der Einheit, das Treppenhaus länger frei.</summary>
        public void HangSmokeCurtain(FireCell cell) => cell.HasSmokeCurtain = true;

        /// <summary>Löscht Glut ab.</summary>
        /// <param name="amount">Anteil des Glutnests, 1 für das ganze.</param>
        public void Cool(FireCell cell, double amount) => cell.Embers = Math.Max(0, cell.Embers - amount);

        public void Tick(double seconds)
        {
            foreach (FireCell cell in _cells)
                Burn(cell, seconds);
            foreach (FireCell cell in _cells)
                Smoulder(cell, seconds);
            foreach (FireCell cell in _cells)
                HeatUp(cell, seconds);
            SpreadSmoke(seconds);
        }

        private void Burn(FireCell cell, double seconds)
        {
            if (cell.State != FireCellState.Burning)
                return;

            cell.Fuel = Math.Max(0, cell.Fuel - cell.Intensity * FuelPerSecond * seconds);
            // Gegen Ende fehlt Brennstoff, das Feuer wird von selbst schwächer.
            cell.Intensity = Math.Min(cell.Intensity + GrowthPerSecond * (IsVentilated ? GrowthWithFan : 1) * seconds, Math.Min(1, cell.Fuel * 4));
            if (cell.Fuel > BurntOutFuel)
                return;

            cell.Intensity = 0;
            cell.State = FireCellState.BurntOut;
        }

        /// <summary>Ein Glutnest flammt nach einiger Zeit wieder auf oder erkaltet, wenn nichts Brennbares mehr da ist.</summary>
        private void Smoulder(FireCell cell, double seconds)
        {
            if (cell.Embers <= 0 || (cell.SecondsSmouldering += seconds) < SecondsToRekindle * cell.HeatResistance)
                return;

            cell.Embers = 0;
            if (cell.Fuel < FuelToRekindle)
                return;

            cell.State = FireCellState.Burning;
            cell.Intensity = RekindledIntensity;
            Rekindled++;
        }

        private void HeatUp(FireCell cell, double seconds)
        {
            if (cell.State != FireCellState.Intact)
                return;

            double heat = IntensityAt(cell.Floor - 1, cell.Column) / SecondsToIgniteAbove
                + IntensityAt(cell.Floor + 1, cell.Column) / SecondsToIgniteBelow
                + (IntensityAt(cell.Floor, cell.Column - 1) + IntensityAt(cell.Floor, cell.Column + 1)) / SecondsToIgniteBeside;
            cell.Heat += heat * seconds;
            if (cell.Heat >= cell.HeatResistance)
                Ignite(cell, 0.1);
        }

        private void SpreadSmoke(double seconds)
        {
            double clearing = HasCollapsed ? SmokeClearingWithoutRoof : IsVentilated ? SmokeClearingWithFan : SmokeClearingPerSecond;
            var before = _cells.Select(cell => cell.Smoke).ToArray();
            for (int i = 0; i < _cells.Length; i++)
            {
                FireCell cell = _cells[i];
                double change = cell.Intensity * SmokePerSecond - before[i] * clearing;
                // Rauch steigt auf: Von unten kommt mehr als von der Seite, nach unten zieht nichts.
                change += Inflow(before, i, cell.Floor - 1, cell.Column, 2);
                change += Inflow(before, i, cell.Floor, cell.Column - 1, 1);
                change += Inflow(before, i, cell.Floor, cell.Column + 1, 1);
                cell.Smoke = Math.Clamp(before[i] + change * seconds, 0, 1);
            }
        }

        private double Inflow(double[] smoke, int index, int floor, int column, double factor)
        {
            if (!Exists(floor, column))
                return 0;
            return Math.Max(0, smoke[floor * Columns + column] - smoke[index]) * SmokeExchangePerSecond * factor
                * (CellAt(floor, column).HasSmokeCurtain ? LeakThroughCurtain : 1);
        }

        private double IntensityAt(int floor, int column) => Exists(floor, column) ? CellAt(floor, column).Intensity : 0;

        private bool Exists(int floor, int column) => floor >= 0 && floor < Floors && column >= 0 && column < Columns;
    }
}
