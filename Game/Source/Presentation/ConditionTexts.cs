using System;
using FireCommand.Domain.Incidents;
using FireCommand.Domain.Units;
using FireCommand.Domain.World;

namespace FireCommand.Game.Presentation;

/// <summary>Texte zu Uhrzeit, Wetter, Dienstplan und besonderen Tagen.</summary>
public static class ConditionTexts
{
    private const double KilometersPerHour = 3.6;

    private static readonly string[] Directions = { "Nord", "Nordost", "Ost", "Südost", "Süd", "Südwest", "West", "Nordwest" };

    public static string ClockOf(double hour) => $"{(int)hour:00}:{(int)(hour % 1 * 60):00} Uhr";

    public static string WeatherOf(Weather weather)
    {
        string sky = weather.Kind switch
        {
            WeatherKind.Clear => "klar",
            WeatherKind.Cloudy => "bewölkt",
            WeatherKind.Rain => "Regen",
            _ => "Sturm"
        };
        if (weather.WindSpeed < 0.5)
            return sky + ", windstill";

        // Wind heißt nach der Richtung, aus der er kommt.
        double from = (weather.WindTowards + 180 + 360 * 2) % 360;
        return $"{sky}, Wind aus {Directions[(int)Math.Round(from / 45) % Directions.Length]} mit {weather.WindSpeed * KilometersPerHour:0} km/h";
    }

    public static string DutyOf(string vehicleId) => DutyHours.Of(vehicleId) is { } hours ? $"Dienst nur von {hours.From} bis {hours.To} Uhr" : string.Empty;

    /// <summary>Meldung zu Beginn eines besonderen Tages oder null.</summary>
    public static string NewsOf(CityEvent cityEvent) => cityEvent switch
    {
        CityEvent.HeatWave => "! Hitzewelle: mehr Kreislaufnotfälle, trockene Felder brennen leicht",
        CityEvent.Festival => "! Volksfest auf dem Marktplatz: mehr Verletzte und Mülltonnenbrände",
        CityEvent.Football => "! Fußballspiel am Sportplatz: mehr Verletzte und Unfälle bei der Anreise",
        CityEvent.Fireworks => "! Großes Feuerwerk über der Stadt: mehr Brände durch Raketen",
        CityEvent.Thunderstorm => "! Unwetterwarnung: umgestürzte Bäume, lose Dachteile und volle Keller",
        _ => null
    };
}
