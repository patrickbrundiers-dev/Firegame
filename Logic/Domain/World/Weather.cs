using System;
using FireCommand.Core;

namespace FireCommand.Domain.World
{
    public enum WeatherKind
    {
        Clear,
        Cloudy,
        Rain,
        Storm
    }

    /// <summary>
    /// Wetter über der Stadt. Alle fünf Minuten wird es besser, schlechter oder bleibt gleich. Wind und Regen ändern
    /// sich dabei langsam, nie von einem Augenblick zum nächsten.
    /// </summary>
    public sealed class Weather
    {
        public const double SecondsBetweenChanges = 300;

        private const double ShareBetter = 0.43;
        private const double ShareWorse = 0.29;
        private const double SecondsOfTransition = 40;
        private const double LargestTurn = 35;

        private readonly SeededRandom _random;
        private double _secondsToChange = SecondsBetweenChanges;
        private double _targetDirection;

        public Weather(WeatherKind kind, double windTowards, ulong seed)
        {
            Kind = kind;
            WindTowards = _targetDirection = windTowards;
            _random = new SeededRandom(seed);
            WindSpeed = WindOf(kind);
            Rain = RainOf(kind);
            Clouds = CloudsOf(kind);
        }

        /// <summary>Windstill und trocken, für einzelne Einsätze und Vergleiche.</summary>
        public static Weather Calm => new Weather(WeatherKind.Clear, 0, 0) { WindSpeed = 0, IsSteady = true };

        /// <summary>Das Wetter bleibt, wie es ist.</summary>
        public bool IsSteady { get; init; }

        public WeatherKind Kind { get; private set; }

        /// <summary>Richtung, in die der Wind weht, in Grad: 0 nach Norden, 90 nach Osten.</summary>
        public double WindTowards { get; private set; }

        /// <summary>Meter je Sekunde.</summary>
        public double WindSpeed { get; private set; }

        /// <summary>Regenstärke, 0 bis 1.</summary>
        public double Rain { get; private set; }

        /// <summary>Bewölkung, 0 bis 1.</summary>
        public double Clouds { get; private set; }

        /// <summary>Anteil des Winds, der nach Osten drückt, bezogen auf Sturm: -1 bis 1.</summary>
        public double PushEast => Math.Sin(WindTowards * Math.PI / 180) * Math.Min(1, WindSpeed / WindOf(WeatherKind.Storm));

        /// <summary>Anteil der üblichen Geschwindigkeit, den nasse Straßen noch zulassen.</summary>
        public double Grip => 1 - 0.15 * Rain;

        public void Tick(double seconds)
        {
            if (IsSteady)
                return;

            _secondsToChange -= seconds;
            if (_secondsToChange <= 0)
            {
                _secondsToChange += SecondsBetweenChanges;
                double roll = _random.NextDouble();
                int next = (int)Kind + (roll < ShareBetter ? -1 : roll < ShareBetter + ShareWorse ? 1 : 0);
                Kind = (WeatherKind)Math.Clamp(next, (int)WeatherKind.Clear, (int)WeatherKind.Storm);
                _targetDirection += (_random.NextDouble() * 2 - 1) * LargestTurn;
            }

            double share = Math.Min(1, seconds / SecondsOfTransition);
            WindSpeed += (WindOf(Kind) - WindSpeed) * share;
            Rain += (RainOf(Kind) - Rain) * share;
            Clouds += (CloudsOf(Kind) - Clouds) * share;
            WindTowards += (_targetDirection - WindTowards) * share;
        }

        private static double WindOf(WeatherKind kind) => kind switch
        {
            WeatherKind.Clear => 2,
            WeatherKind.Cloudy => 4,
            WeatherKind.Rain => 6,
            _ => 13
        };

        private static double CloudsOf(WeatherKind kind) => kind switch
        {
            WeatherKind.Clear => 0,
            WeatherKind.Cloudy => 0.6,
            WeatherKind.Rain => 0.85,
            _ => 1
        };

        private static double RainOf(WeatherKind kind) => kind switch
        {
            WeatherKind.Rain => 0.55,
            WeatherKind.Storm => 1,
            _ => 0
        };
    }
}
