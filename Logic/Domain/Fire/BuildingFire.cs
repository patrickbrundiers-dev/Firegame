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

    /// <summary>
    /// Reproduzierbarer Brandverlauf in einem Gebäude aus Wohnungen nach einfachen Ingenieurformeln: Das Feuer wächst
    /// quadratisch mit der Zeit, die Luft durch Türen und Fenster begrenzt es, heißer Rauch lässt den Raum
    /// durchzünden, Wasser bindet Wärme beim Verdampfen. Ausbreitung zwischen Wohnungen und Abbrand laufen
    /// schneller als in Wirklichkeit. Herleitung und Quellen in Docs/BRANDMODELL.md.
    /// </summary>
    public sealed class BuildingFire
    {
        private const double GrowthPerSecond = 0.007;
        private const double FuelPerSecond = 1.0 / 300;
        private const double BurntOutFuel = 0.02;

        /// <summary>
        /// Wasser für eine Einheit in Vollbrand. Bei 2,6 MJ je Liter und knapp der Hälfte Wirkung sind das rund 120 MJ.
        /// </summary>
        private const double LitersToExtinguish = 100;

        /// <summary>Sehr schnelle Brandentwicklung durch Polstermöbel, 0,19 kW/s².</summary>
        private const double GrowthRate = 0.00019;
        private const double LeastIntensity = 0.02;

        /// <summary>Durchgezündete Räume steigern sich fast doppelt so schnell.</summary>
        private const double GrowthAfterFlashover = 1.7;

        /// <summary>Megawatt je m^2,5 Öffnung: 1,5 MW * Fläche * Wurzel der Höhe.</summary>
        private const double HeatPerOpening = 1.5;

        /// <summary>Angelehnte Wohnungstür und gekippte Fenster.</summary>
        private const double OpeningAtFirst = 1.4;

        /// <summary>Zusätzliche Luft durch den Überdrucklüfter.</summary>
        private const double OpeningOfFan = 1;
        private const double OpeningOfDoor = 2.5;
        private const double OpeningOfWindows = 5.1;

        /// <summary>Ritzen und Lüftungsschlitze eines geschlossenen Garagentors.</summary>
        private const double OpeningOfGaps = 0.5;

        /// <summary>So viel der Kühlung kommt durch das Blech eines geschlossenen Tors an.</summary>
        private const double CoolingThroughGate = 0.3;
        private const double StarvingPerSecond = 0.06;

        /// <summary>Faktor der Formel von McCaffrey, Quintiere und Harkleroad für die Heißgasschicht, Leistung in kW.</summary>
        private const double LayerFactor = 6.85;

        /// <summary>Wärmeverlust an Wände und Decke in kW je Kelvin.</summary>
        private const double WallLoss = 3;
        private const double HottestLayer = 1100;
        private const double FlashoverTemperature = 600;
        private const double SecondsToHeatLayer = 8;
        private const double SecondsToCoolLayer = 45;
        private const double SecondsToCoolLayerWithFan = 12;
        private const double WarmthOfSmoke = 90;
        private const double DegreesPerLiter = 8;
        private const double DegreesPerLiterOfFog = 40;
        private const double SteamTemperature = 100;
        private const double SteamPerLiter = 0.012;
        private const double SecondsOfSteam = 14;
        private const double GasPerSecond = 0.02;
        private const double GasTemperature = 250;
        private const double GasPerLiterOfFog = 0.08;
        private const double SecondsOfFlash = 4;
        private const double IntensityOfFlash = 0.35;
        private const double DegreesOfFlash = 60;
        private const double GasToFlash = 0.15;
        private const double WindowTemperature = 300;
        private const double WindowLimit = 70;
        private const double SecondsToChar = 70;
        private const double SecondsToDry = 90;

        /// <summary>Solange die Scheiben halten, schlagen keine Flammen zum nächsten Geschoss hoch.</summary>
        private const double SpreadBehindWindows = 0.6;
        private const double SmokePerSecond = 0.02;
        private const double SmokeExchangePerSecond = 0.008;
        private const double SmokeClearingPerSecond = 0.004;
        private const double SmokeClearingWithoutRoof = 0.03;

        private const double LeakThroughCurtain = 0.35;
        private const double SmokeClearingWithFan = 0.035;

        /// <summary>Ohne Abluftöffnung drückt der Lüfter den Rauch nur umher.</summary>
        private const double SmokeClearingWithoutExhaust = 0.012;

        /// <summary>Der Lüfter führt auch dem Feuer Luft zu.</summary>
        private const double GrowthWithFan = 1.6;
        private const double SecondsToRekindle = 220;
        private const double RekindledIntensity = 0.1;
        private const double FuelToRekindle = 0.15;
        private const double LitersToCool = 100;

        private const double LitersToSoak = 25;
        private const double SecondsToDryFacade = 60;
        private const double HeatPerLiterOfShield = 0.004;

        /// <summary>So viel Hitze hält eine durchnässte Fassade ab.</summary>
        private const double ShieldOfMoisture = 0.9;

        /// <summary>Ab diesem Rest an Brennstoff gilt eine Einheit als ausgebrannt, siehe <see cref="FireCell.Damage"/>.</summary>
        private const double GuttedFuel = 0.35;

        private const double SecondsToIgniteAbove = 85;
        private const double SecondsToIgniteBeside = 140;
        private const double SecondsToIgniteBelow = 350;

        /// <summary>So stark ändert Sturm die Ausbreitung zur Seite, im Freien und im Gebäude.</summary>
        private const double WindOutside = 0.7;
        private const double WindInside = 0.25;
        private const double SlowdownInRain = 0.45;

        private double _pushEast;
        private double _rain;
        private readonly FireCell[] _cells;
        private readonly bool _isEnclosed;
        private readonly bool _hasGates;

        /// <param name="isEnclosed">Brennt es in Räumen? Dort begrenzt die Luft das Feuer, Rauch heizt den Raum auf und Glutnester bleiben zurück. An Autos nicht.</param>
        /// <param name="hasGates">Jede Einheit ist mit einem Tor verschlossen und hat keine Fenster, wie eine Garage.</param>
        public BuildingFire(int floors, int columns, SeededRandom random, bool isEnclosed = false, bool hasGates = false)
        {
            _hasGates = hasGates;
            _isEnclosed = isEnclosed;
            Floors = floors;
            Columns = columns;
            _cells = new FireCell[floors * columns];
            for (int i = 0; i < _cells.Length; i++)
                _cells[i] = new FireCell(i / columns, i % columns, 0.85 + 0.3 * random.NextDouble()) { HasLockedGate = hasGates };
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
        /// Ausgebrannte Einheiten tragen das Dach nicht mehr. Ab einem Drittel ohne Halt droht der Einsturz,
        /// ein einzelner Raum allein bringt das Dach aber nicht zu Fall.
        /// </summary>
        public bool IsUnstable => Columns > 1 && _cells.Count(cell => cell.Floor == Floors - 1 && cell.Damage >= DamageLevel.Gutted) >= CriticalUnits;

        private int CriticalUnits => Math.Max(2, (Columns + 2) / 3);

        /// <summary>Unter dem Dach brennt es, die Hitze greift die Balken weiter an.</summary>
        public bool IsBurningBelowRoof => _cells.Any(cell => cell.Floor == Floors - 1 && cell.State == FireCellState.Burning);

        /// <summary>
        /// Geschätzte Zeit, bis das Dach nicht mehr sicher trägt, wenn das Feuer so weiterbrennt. Unendlich, solange nichts
        /// darauf hindeutet.
        /// </summary>
        public double SecondsToUnstable
        {
            get
            {
                if (Columns <= 1)
                    return double.PositiveInfinity;

                // Der Reihe nach brennen die Einheiten unter dem Dach aus, ab einem Drittel wird es kritisch.
                return _cells.Where(cell => cell.Floor == Floors - 1).Select(SecondsToGutted).OrderBy(seconds => seconds).ElementAt(CriticalUnits - 1);
            }
        }

        private static double SecondsToGutted(FireCell cell)
        {
            if (cell.Damage >= DamageLevel.Gutted)
                return 0;
            return cell.Intensity <= 0 ? double.PositiveInfinity : (cell.Fuel - GuttedFuel) / (cell.Intensity * FuelPerSecond);
        }

        /// <summary>Lässt das Dach einstürzen. Was darunter noch brennt, wird teilweise erstickt.</summary>
        public void Collapse()
        {
            HasCollapsed = true;
            foreach (FireCell cell in _cells.Where(cell => cell.Floor == Floors - 1))
                cell.ScaleTo(cell.Intensity * 0.5);
        }

        /// <summary>Anteil des zerstörten Inventars, 0 bis 1.</summary>
        public double Damage => _cells.Average(cell => 1 - cell.Fuel);

        public FireCell CellAt(int floor, int column) => _cells[floor * Columns + column];

        public void Ignite(FireCell cell, double intensity)
        {
            if (cell.State != FireCellState.Intact)
                return;

            cell.State = FireCellState.Burning;
            cell.Grow(intensity);
        }

        /// <param name="liters">Wasser, das den Brand tatsächlich erreicht.</param>
        /// <param name="throughWindow">Von außen. Der Strahl zerschlägt die Scheiben und trifft zuerst, was am Fenster brennt.</param>
        public void ApplyWater(FireCell cell, double liters, bool throughWindow = false)
        {
            if (cell.HasLockedGate)
            {
                Evaporate(cell, liters, DegreesPerLiter * CoolingThroughGate);
                return;
            }

            if (throughWindow && _isEnclosed && liters > 0)
                BreakWindows(cell);
            Evaporate(cell, liters, DegreesPerLiter);
            if (cell.State != FireCellState.Burning)
            {
                Cool(cell, liters / LitersToCool);
                return;
            }

            if (liters < 0)
                cell.Grow(-liters / LitersToExtinguish);
            else
                cell.Extinguish(liters / LitersToExtinguish, throughWindow);
            if (cell.Intensity > 0)
                return;

            cell.UnburntGas = 0;
            cell.State = FireCellState.Extinguished;
            cell.SecondsSmouldering = 0;
            cell.Embers = _isEnclosed ? 1 : 0;
        }

        /// <summary>
        /// Kurze Sprühstöße in die Rauchschicht. Der feine Nebel verdampft im Rauch, kühlt ihn und nimmt ihm die Zündfähigkeit,
        /// löscht aber keine Glut.
        /// </summary>
        public void CoolSmoke(FireCell cell, double liters)
        {
            Evaporate(cell, liters, DegreesPerLiterOfFog);
            cell.UnburntGas = Math.Max(0, cell.UnburntGas - liters * GasPerLiterOfFog);
        }

        /// <summary>
        /// Riegelstellung: Wasser auf eine noch unversehrte Einheit neben dem Brand. Es nimmt ihr Hitze und hält neue ab,
        /// solange die Fassade nass ist.
        /// </summary>
        public void Protect(FireCell cell, double liters)
        {
            if (cell.State != FireCellState.Intact || liters <= 0)
                return;

            cell.Moisture = Math.Min(1, cell.Moisture + liters / LitersToSoak);
            cell.Heat = Math.Max(0, cell.Heat - liters * HeatPerLiterOfShield);
        }

        /// <summary>Geschätzte Zeit, bis das Feuer auf eine unversehrte Einheit überspringt. Unendlich ohne Feuer daneben.</summary>
        public double SecondsToSpread(FireCell cell)
        {
            double rate = cell.State == FireCellState.Intact ? HeatRateAt(cell) : 0;
            return rate <= 0 ? double.PositiveInfinity : Math.Max(0, cell.HeatResistance - cell.Heat) / rate;
        }

        /// <summary>Kann Rauch durch ein Fenster oder das offene Dach abziehen?</summary>
        public bool HasExhaust => HasCollapsed || _cells.Any(cell => cell.HasBrokenWindows);

        /// <summary>Schafft eine Abluftöffnung. In einem Brandraum bekommt damit auch das Feuer Luft.</summary>
        public void OpenWindows(FireCell cell)
        {
            if (_isEnclosed)
                BreakWindows(cell);
        }

        /// <summary>Öffnet die Tür zum Brandraum. Frische Luft kann angesammelte Rauchgase durchzünden lassen.</summary>
        public void OpenDoor(FireCell cell)
        {
            if (!_isEnclosed || cell.HasOpenDoor)
                return;

            cell.HasOpenDoor = true;
            LetAirIn(cell);
        }

        /// <summary>Öffnet ein verschlossenes Tor. Mit der Luft können die Rauchgase dahinter schlagartig herausbrennen.</summary>
        public void OpenGate(FireCell cell)
        {
            if (!cell.HasLockedGate)
                return;

            cell.HasLockedGate = false;
            BreakWindows(cell);
        }

        /// <summary>So viele Räume haben bisher durchgezündet.</summary>
        public int Flashovers { get; private set; }

        /// <summary>So oft sind angesammelte Rauchgase durchgezündet.</summary>
        public int Flashes { get; private set; }

        /// <summary>Hängt einen Rauchvorhang in die Tür. Der Rauch bleibt in der Einheit, das Treppenhaus länger frei.</summary>
        public void HangSmokeCurtain(FireCell cell) => cell.HasSmokeCurtain = true;

        /// <summary>Löscht Glut ab. Solange Wasser darauf kommt, flammt sie nicht auf.</summary>
        /// <param name="amount">Anteil des Glutnests, 1 für das ganze.</param>
        public void Cool(FireCell cell, double amount)
        {
            cell.Embers = Math.Max(0, cell.Embers - amount);
            if (amount > 0)
                cell.SecondsSmouldering = 0;
        }

        public void Tick(double seconds)
        {
            foreach (FireCell cell in _cells)
                Burn(cell, seconds);
            foreach (FireCell cell in _cells.Where(_ => _isEnclosed))
                HeatLayer(cell, seconds);
            foreach (FireCell cell in _cells)
                Smoulder(cell, seconds);
            foreach (FireCell cell in _cells)
                HeatUp(cell, seconds);
            SpreadSmoke(seconds);
        }

        /// <summary>Wind treibt das Feuer zur Seite, Regen bremst es im Freien.</summary>
        /// <param name="pushEast">Wind nach Osten 1, nach Westen -1, windstill 0.</param>
        /// <param name="rain">0 bis 1.</param>
        public void SetWeather(double pushEast, double rain)
        {
            _pushEast = pushEast;
            _rain = rain;
        }

        private void Burn(FireCell cell, double seconds)
        {
            if (cell.State != FireCellState.Burning)
                return;

            cell.Fuel = Math.Max(0, cell.Fuel - cell.Intensity * FuelPerSecond * seconds);
            foreach (FireSeat seat in cell.Seats)
                seat.Char = Math.Min(1, seat.Char + seat.Burn * seconds / SecondsToChar);
            double growth = Math.Min(GrowthOf(cell) * seconds, 1 - cell.Intensity);
            double air = AirFor(cell);
            cell.IsStarvedOfAir = cell.Intensity + growth > air && air < 1;
            if (cell.IsStarvedOfAir)
            {
                cell.ScaleTo(Math.Max(Math.Min(air, cell.Intensity + growth), cell.Intensity - StarvingPerSecond * seconds));
                if (cell.Temperature > GasTemperature)
                    cell.UnburntGas = Math.Min(1, cell.UnburntGas + GasPerSecond * seconds);
            }
            else
            {
                cell.Grow(growth);
            }

            // Gegen Ende fehlt Brennstoff, das Feuer wird von selbst schwächer.
            if (cell.Intensity > cell.Fuel * 4)
                cell.ScaleTo(cell.Fuel * 4);
            if (cell.Fuel > BurntOutFuel)
                return;

            cell.ScaleTo(0);
            cell.State = FireCellState.BurntOut;
        }

        /// <summary>Unter 1 für Brände im Freien, die hinter Blech liegen und nur langsam größer werden.</summary>
        internal double GrowthFactor { get; init; } = 1;

        private double GrowthOf(FireCell cell)
        {
            if (!_isEnclosed)
                return GrowthPerSecond * GrowthFactor * (1 - SlowdownInRain * _rain);

            // Aus Q = a * t² folgt dQ/dt = 2 * Wurzel(a * Q), hier bezogen auf die volle Leistung in MW.
            double growth = 2 * Math.Sqrt(GrowthRate * Math.Max(LeastIntensity, cell.Intensity) / FireCell.FullHeatRelease);
            // Nasses Material brennt nicht mit, deshalb gewinnt anhaltendes Wasser gegen das Wachstum.
            double dry = cell.Seats.Sum(seat => seat.Share * (1 - seat.Wetness));
            return growth * dry * (IsVentilated ? GrowthWithFan : 1) * (cell.HasFlashedOver ? GrowthAfterFlashover : 1);
        }

        /// <summary>Größte Intensität, für die die Luft durch Türen und Fenster reicht.</summary>
        private double AirFor(FireCell cell) =>
            _isEnclosed && !HasCollapsed ? Math.Min(1, OpeningOf(cell) * HeatPerOpening / FireCell.FullHeatRelease) : 1;

        private double OpeningOf(FireCell cell) => cell.HasLockedGate ? OpeningOfGaps : OpeningAtFirst + (IsVentilated ? OpeningOfFan : 0)
            + (cell.HasOpenDoor ? OpeningOfDoor * (cell.HasSmokeCurtain ? LeakThroughCurtain : 1) : 0)
            + (cell.HasBrokenWindows ? OpeningOfWindows : 0);

        private void LetAirIn(FireCell cell)
        {
            if (cell.State != FireCellState.Burning || cell.UnburntGas < GasToFlash || cell.Temperature < GasTemperature)
                return;

            cell.IsFlashing = true;
            Flashes++;
        }

        /// <summary>Temperatur der Rauchschicht, Durchzündung und platzende Scheiben.</summary>
        private void HeatLayer(FireCell cell, double seconds)
        {
            if (cell.IsFlashing)
            {
                double burnt = Math.Min(cell.UnburntGas, seconds / SecondsOfFlash);
                cell.UnburntGas -= burnt;
                if (cell.State == FireCellState.Burning)
                    cell.Grow(Math.Min(burnt * IntensityOfFlash, 1 - cell.Intensity));
                cell.Temperature = Math.Min(HottestLayer, cell.Temperature + DegreesOfFlash * seconds);
                cell.IsFlashing = cell.UnburntGas > 0 && cell.State == FireCellState.Burning;
            }

            double kilowatts = cell.HeatRelease * 1000;
            double rise = LayerFactor * Math.Pow(kilowatts * kilowatts / (OpeningOf(cell) * WallLoss), 1.0 / 3);
            double target = Math.Min(HottestLayer, FireCell.OutsideTemperature + Math.Max(rise, cell.Smoke * WarmthOfSmoke));
            double time = target > cell.Temperature ? SecondsToHeatLayer : IsVentilated ? SecondsToCoolLayerWithFan : SecondsToCoolLayer;
            cell.Temperature += (target - cell.Temperature) * Math.Min(1, seconds / time);
            cell.Steam = Math.Max(0, cell.Steam - cell.Steam * seconds / SecondsOfSteam * (IsVentilated ? 3 : 1));
            foreach (FireSeat seat in cell.Seats)
                seat.Wetness = Math.Max(0, seat.Wetness - seconds / SecondsToDry);

            if (cell.State == FireCellState.Burning && cell.Temperature >= FlashoverTemperature && !cell.HasFlashedOver)
            {
                cell.HasFlashedOver = true;
                Flashovers++;
            }
            else if (cell.Temperature < GasTemperature)
                cell.HasFlashedOver = false;

            if (_hasGates || cell.HasBrokenWindows || cell.Temperature <= WindowTemperature)
                return;
            cell.WindowStress += (cell.Temperature - WindowTemperature) / 200 * seconds;
            if (cell.WindowStress < WindowLimit * cell.HeatResistance)
                return;
            BreakWindows(cell);
        }

        private void BreakWindows(FireCell cell)
        {
            if (cell.HasBrokenWindows)
                return;

            cell.HasBrokenWindows = true;
            LetAirIn(cell);
        }

        /// <summary>Verdampfendes Wasser entzieht der Rauchschicht Wärme.</summary>
        private void Evaporate(FireCell cell, double liters, double degreesPerLiter)
        {
            if (!_isEnclosed || liters <= 0 || cell.Temperature <= SteamTemperature)
                return;

            cell.Temperature = Math.Max(SteamTemperature, cell.Temperature - liters * degreesPerLiter);
            cell.Steam = Math.Min(1, cell.Steam + liters * SteamPerLiter * degreesPerLiter / DegreesPerLiter);
        }

        /// <summary>Ein Glutnest flammt nach einiger Zeit wieder auf oder erkaltet, wenn nichts Brennbares mehr da ist.</summary>
        private void Smoulder(FireCell cell, double seconds)
        {
            if (cell.Embers <= 0 || (cell.SecondsSmouldering += seconds) < SecondsToRekindle * cell.HeatResistance)
                return;

            cell.Embers = 0;
            if (cell.Fuel >= FuelToRekindle)
                Rekindle(cell);
        }

        /// <summary>Lässt eine gelöschte Einheit wieder aufflammen.</summary>
        public void Rekindle(FireCell cell)
        {
            if (cell.State == FireCellState.Burning)
                return;

            cell.State = FireCellState.Burning;
            cell.Grow(RekindledIntensity);
            Rekindled++;
        }

        private void HeatUp(FireCell cell, double seconds)
        {
            if (cell.State != FireCellState.Intact)
                return;

            cell.Heat += HeatRateAt(cell) * seconds;
            cell.Moisture = Math.Max(0, cell.Moisture - seconds / SecondsToDryFacade);
            if (cell.Heat >= cell.HeatResistance)
                Ignite(cell, 0.1);
        }

        /// <summary>Hitze, die eine Einheit von ihren brennenden Nachbarn je Sekunde aufnimmt.</summary>
        private double HeatRateAt(FireCell cell) => (1 - ShieldOfMoisture * cell.Moisture)
            * (IntensityAt(cell.Floor - 1, cell.Column) * SpreadUpFrom(cell.Floor - 1, cell.Column) / SecondsToIgniteAbove
                + IntensityAt(cell.Floor + 1, cell.Column) / SecondsToIgniteBelow
                + (IntensityAt(cell.Floor, cell.Column - 1) * SpreadWithWind(_pushEast) + IntensityAt(cell.Floor, cell.Column + 1) * SpreadWithWind(-_pushEast)) / SecondsToIgniteBeside);

        /// <summary>Im Freien wirkt der Wind voll, in einem Gebäude nur über offene Fenster und das Dach.</summary>
        private double SpreadWithWind(double push) => (1 + push * (_isEnclosed ? WindInside : WindOutside)) * (_isEnclosed ? 1 : 1 - SlowdownInRain * _rain);

        private void SpreadSmoke(double seconds)
        {
            double clearing = HasCollapsed ? SmokeClearingWithoutRoof : !IsVentilated ? SmokeClearingPerSecond
                : HasExhaust ? SmokeClearingWithFan : SmokeClearingWithoutExhaust;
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

        private double SpreadUpFrom(int floor, int column) =>
            !_isEnclosed || !Exists(floor, column) || CellAt(floor, column).HasBrokenWindows ? 1 : SpreadBehindWindows;

        private bool Exists(int floor, int column) => floor >= 0 && floor < Floors && column >= 0 && column < Columns;
    }
}
