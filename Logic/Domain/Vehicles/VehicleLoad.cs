using System.Collections.Generic;
using System.Linq;

namespace FireCommand.Domain.Vehicles
{
    /// <summary>Gerät, das Trupps am Fahrzeug holen und zur Einsatzstelle tragen.</summary>
    public enum Tool
    {
        /// <summary>Axt und Brechwerkzeug, dazu die Wärmebildkamera für die Suche.</summary>
        EntryTools,
        /// <summary>Hydraulischer Spreizer und Schneidgerät.</summary>
        RescueTools,
        Hoses,
        Fan,
        Extinguisher,
        /// <summary>Tasche des Sicherheitstrupps mit Atemluftflasche für einen Trupp in Not.</summary>
        SafetyBag,
        PortableLadder,
        JumpCushion,
        /// <summary>Verkehrsleitkegel und Absperrband.</summary>
        Cones,
        Chainsaw,
        /// <summary>Besen und Bindemittel für Öl und Kraftstoff.</summary>
        Absorbent,
        /// <summary>Werkzeug, das eine Wohnungstür ohne Schaden öffnet.</summary>
        LockKit,
        /// <summary>Trennschleifer für Blech und Stahl, etwa ein Garagentor.</summary>
        CutOffSaw,
        /// <summary>Notfallrucksack mit EKG.</summary>
        EmergencyBag,
        /// <summary>Notarztkoffer.</summary>
        DoctorCase,
        Stretcher
    }

    /// <summary>Beladung der Fahrzeuge. Sie folgt aus den Aufgaben des Fahrzeugtyps.</summary>
    public static class VehicleLoad
    {
        private static readonly Tool[] Engine =
        {
            Tool.EntryTools, Tool.Hoses, Tool.Fan, Tool.Extinguisher, Tool.SafetyBag, Tool.PortableLadder, Tool.Cones, Tool.Chainsaw, Tool.Absorbent, Tool.CutOffSaw
        };

        private static readonly Tool[] Tanker = { Tool.EntryTools, Tool.Hoses, Tool.Fan, Tool.Extinguisher, Tool.PortableLadder, Tool.Cones, Tool.Chainsaw };
        private static readonly Tool[] RescueEngine = { Tool.RescueTools, Tool.JumpCushion, Tool.LockKit };
        private static readonly Tool[] EngineWithRescueTools = Engine.Concat(RescueEngine).ToArray();
        private static readonly Tool[] HeavyRescue =
        {
            Tool.RescueTools, Tool.EntryTools, Tool.Extinguisher, Tool.JumpCushion, Tool.Cones, Tool.Chainsaw, Tool.Absorbent, Tool.LockKit, Tool.CutOffSaw
        };

        private static readonly Tool[] Ladder = { Tool.Hoses, Tool.Extinguisher, Tool.JumpCushion, Tool.Cones };
        private static readonly Tool[] AirSupply = { Tool.SafetyBag, Tool.Extinguisher };
        private static readonly Tool[] Ambulance = { Tool.EmergencyBag, Tool.Stretcher, Tool.Extinguisher };
        private static readonly Tool[] DoctorCar = { Tool.DoctorCase, Tool.EmergencyBag, Tool.Extinguisher };
        private static readonly Tool[] Basic = { Tool.Cones, Tool.Extinguisher };

        public static IReadOnlyList<Tool> Of(VehicleType type)
        {
            if (type.CarriesPatients)
                return Ambulance;
            if (type.CarriesDoctor)
                return DoctorCar;
            if (type.IsTanker)
                return Tanker;
            if (type.TankLiters > 0)
                return type.HasRescueTools ? EngineWithRescueTools : Engine;
            if (type.HasHeavyRescueTools)
                return HeavyRescue;
            if (type.HasLadder)
                return Ladder;
            return type.CarriesAirSupply ? AirSupply : Basic;
        }
    }
}
