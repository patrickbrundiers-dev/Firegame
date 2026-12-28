using System;

namespace FireCommand.Domain.Incidents
{
    /// <summary>Arbeit der Feuerwehr, bei der es nicht um Feuer geht.</summary>
    public enum WorkKind
    {
        /// <summary>Brandmeldeanlage prüfen und zurückstellen.</summary>
        ResetAlarm,
        /// <summary>Piepsenden Rauchmelder in der Wohnung abschalten.</summary>
        SilenceDetector,
        OpenDoor,
        /// <summary>Ölspur mit Bindemittel abstreuen.</summary>
        SpreadBinder,
        SweepBinder,
        SawTree,
        ClearRoad,
        ShutOffGas,
        /// <summary>Räume lüften und nachmessen.</summary>
        MeasureGas,
        PumpWater,
        FreeLift,
        SweepChimney,
        SecureRoofPart,
        RescueAnimal,
        /// <summary>Unfallfahrzeug gegen Wegrollen sichern und die Batterie abklemmen.</summary>
        SecureVehicle,
        SealLeak,
        CollectHazmat,
        RescueFromWater,
        /// <summary>Akku mit viel Wasser kühlen und mit der Wärmebildkamera kontrollieren.</summary>
        CoolBattery,
        /// <summary>Beschädigte Hauswand mit Balken abstützen.</summary>
        PropWall,
        FreeChild,
        SawBranch,
        /// <summary>Verstopfte Gullys öffnen, damit das Wasser abläuft.</summary>
        ClearDrains,
        /// <summary>Beschädigte Gasleitung abquetschen.</summary>
        SqueezePipe,
        /// <summary>Bahnstrecke sperren lassen und die Oberleitung erden.</summary>
        EarthLine,
        /// <summary>Gelände in Suchkette abgehen.</summary>
        SearchArea,
        LaunchBoat,
        /// <summary>Ein Taucher holt den Fahrer aus dem Auto.</summary>
        DiveForPerson,
        /// <summary>Auto mit der Seilwinde ans Ufer ziehen.</summary>
        PullOutCar
    }

    /// <summary>Ein Arbeitsschritt am Einsatzort. Mehrere Trupps können zugleich daran arbeiten.</summary>
    public sealed class SiteWork
    {
        public SiteWork(WorkKind kind) => Kind = kind;

        public WorkKind Kind { get; }

        /// <summary>Erledigter Anteil, 0 bis 1.</summary>
        public double Progress { get; private set; }

        public bool IsDone => Progress >= 1;

        /// <summary>Dauer für einen Trupp ohne besonderes Gerät.</summary>
        public double Seconds => Kind switch
        {
            WorkKind.ResetAlarm => 15,
            WorkKind.SilenceDetector => 12,
            WorkKind.OpenDoor => 35,
            WorkKind.SpreadBinder => 50,
            WorkKind.SweepBinder => 40,
            WorkKind.SawTree => 60,
            WorkKind.ClearRoad => 35,
            WorkKind.ShutOffGas => 25,
            WorkKind.MeasureGas => 45,
            WorkKind.PumpWater => 90,
            WorkKind.FreeLift => 50,
            WorkKind.SweepChimney => 80,
            WorkKind.SecureRoofPart => 60,
            WorkKind.RescueAnimal => 45,
            WorkKind.SecureVehicle => 25,
            WorkKind.SealLeak => 60,
            WorkKind.CollectHazmat => 60,
            WorkKind.RescueFromWater => 40,
            WorkKind.CoolBattery => 80,
            WorkKind.PropWall => 60,
            WorkKind.FreeChild => 45,
            WorkKind.SawBranch => 50,
            WorkKind.ClearDrains => 70,
            WorkKind.SqueezePipe => 60,
            WorkKind.EarthLine => 25,
            WorkKind.SearchArea => 100,
            WorkKind.LaunchBoat => 30,
            WorkKind.DiveForPerson => 55,
            WorkKind.PullOutCar => 60,
            _ => throw new InvalidOperationException($"Keine Dauer für {Kind}.")
        };

        public void Advance(double seconds) => Progress = Math.Min(1, Progress + seconds / Seconds);
    }
}
