using System;
using FireCommand.Core;
using FireCommand.Domain.World;

namespace FireCommand.Domain.Incidents
{
    /// <summary>Besonderer Tag, an dem bestimmte Einsätze gehäuft kommen.</summary>
    public enum CityEvent
    {
        None,
        /// <summary>Hitzewelle: Kreislauf und trockene Felder.</summary>
        HeatWave,
        /// <summary>Volksfest auf dem Marktplatz.</summary>
        Festival,
        /// <summary>Fußballspiel am Sportplatz.</summary>
        Football,
        /// <summary>Feuerwerk über der Stadt.</summary>
        Fireworks,
        Thunderstorm
    }

    /// <summary>Uhrzeit, Wetter und Besonderheiten zu Beginn eines Dienstes.</summary>
    public sealed class ShiftConditions
    {
        /// <summary>Früher Abend, windstill und trocken. Gilt für einzelne Einsätze.</summary>
        public const double DefaultHour = 17;

        /// <summary>Ein ganzer Tag dauert 48 Minuten.</summary>
        public const double SecondsPerHour = 120;

        private const int ShiftsBeforeEvents = 3;
        private const double ShareWithEvent = 0.35;

        private static readonly double[] StartHours = { 6, 10, 14, 17, 20, 1 };

        public ShiftConditions(double startHour, WeatherKind weather, double windTowards, CityEvent cityEvent, ulong seed, bool isCalm = false)
        {
            StartHour = startHour;
            WeatherAtStart = weather;
            WindTowards = windTowards;
            Event = cityEvent;
            _seed = seed;
            _isCalm = isCalm;
        }

        private readonly ulong _seed;
        private readonly bool _isCalm;

        public static ShiftConditions Default { get; } = new ShiftConditions(DefaultHour, WeatherKind.Clear, 0, CityEvent.None, 0, isCalm: true);

        public double StartHour { get; }
        public WeatherKind WeatherAtStart { get; }
        public double WindTowards { get; }
        public CityEvent Event { get; }

        public Weather CreateWeather() => _isCalm ? Weather.Calm : new Weather(WeatherAtStart, WindTowards, _seed);

        /// <summary>Uhrzeit nach so vielen Sekunden Dienst, 0 bis 24.</summary>
        public double HourAfter(double seconds) => (StartHour + (_isCalm ? 0 : seconds / SecondsPerHour)) % 24;

        /// <summary>Würfelt den Rahmen eines Dienstes. Die ersten Dienste beginnen am frühen Abend bei gutem Wetter.</summary>
        /// <param name="shifts">Bisher geleistete Dienste.</param>
        public static ShiftConditions Create(int shifts, ulong seed)
        {
            var random = new SeededRandom(seed ^ 0xC10C);
            double wind = random.NextDouble() * 360;
            if (shifts < 1)
                return new ShiftConditions(DefaultHour, WeatherKind.Clear, wind, CityEvent.None, seed);

            if (shifts >= ShiftsBeforeEvents && random.NextDouble() < ShareWithEvent)
            {
                return random.NextInt(0, 5) switch
                {
                    0 => new ShiftConditions(11, WeatherKind.Clear, wind, CityEvent.HeatWave, seed),
                    1 => new ShiftConditions(13, WeatherKind.Clear, wind, CityEvent.Festival, seed),
                    2 => new ShiftConditions(17, WeatherKind.Cloudy, wind, CityEvent.Football, seed),
                    3 => new ShiftConditions(22, WeatherKind.Clear, wind, CityEvent.Fireworks, seed),
                    _ => new ShiftConditions(StartHours[random.NextInt(0, StartHours.Length)], WeatherKind.Storm, wind, CityEvent.Thunderstorm, seed)
                };
            }

            double roll = random.NextDouble();
            WeatherKind weather = roll < 0.45 ? WeatherKind.Clear : roll < 0.75 ? WeatherKind.Cloudy : roll < 0.95 ? WeatherKind.Rain : WeatherKind.Storm;
            return new ShiftConditions(StartHours[random.NextInt(0, StartHours.Length)], weather, wind, CityEvent.None, seed);
        }

        /// <summary>Wie viel häufiger oder seltener eine Einsatzart unter diesen Umständen vorkommt.</summary>
        internal double FactorFor(IncidentScenario scenario)
        {
            bool isWet = WeatherAtStart >= WeatherKind.Rain;
            bool isStormy = WeatherAtStart == WeatherKind.Storm;
            double factor = scenario.Kind switch
            {
                // Nasses Stroh brennt nicht.
                IncidentKind.FieldFire or IncidentKind.ForestFire => isWet ? 0 : Event == CityEvent.HeatWave ? 6 : 1,
                IncidentKind.FloodedCellar or IncidentKind.FloodedStreet => isStormy ? 5 : isWet ? 3 : 0.3,
                IncidentKind.FallenTree or IncidentKind.LooseRoofPart or IncidentKind.HangingBranch => isStormy ? 6 : isWet ? 1 : 0.4,
                IncidentKind.WaterRescue or IncidentKind.RiverRescue => Event == CityEvent.HeatWave ? 6 : isWet ? 0 : 1,
                IncidentKind.RearEndCollision or IncidentKind.SidewalkCrash or IncidentKind.WallCrash or IncidentKind.OilSpill or IncidentKind.CarInWater => isWet ? 2 : 1,
                // Bei Sturm bleibt das Sportflugzeug am Boden.
                IncidentKind.PlaneCrash => isStormy ? 0 : 1,
                // Auf den Spielplatz geht bei Regen niemand.
                IncidentKind.TrappedChild => isWet ? 0 : 1,
                _ => 1
            };
            return factor * (Event, scenario.Kind) switch
            {
                (CityEvent.Fireworks, IncidentKind.BinFire or IncidentKind.ContainerFire or IncidentKind.RoofFire or IncidentKind.SmokeDetector) => 5,
                (CityEvent.Festival, IncidentKind.BinFire or IncidentKind.AutomaticAlarm) => 3,
                (CityEvent.Football, IncidentKind.BinFire or IncidentKind.RearEndCollision) => 4,
                _ => 1
            };
        }

        /// <summary>Notfälle, die zu diesem Tag gehören und zusätzlich kommen.</summary>
        internal string[] MedicalOfEvent => Event switch
        {
            CityEvent.HeatWave => new[] { "incident.medical-11", "incident.medical-03", "incident.medical-07" },
            CityEvent.Festival => new[] { "incident.medical-07", "incident.medical-14", "incident.medical-15" },
            CityEvent.Football => new[] { "incident.medical-10", "incident.medical-15", "incident.medical-08" },
            CityEvent.Fireworks => new[] { "incident.medical-05", "incident.medical-15", "incident.medical-01" },
            _ => Array.Empty<string>()
        };
    }
}
