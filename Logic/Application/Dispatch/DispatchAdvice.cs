using System.Collections.Generic;
using System.Linq;
using FireCommand.Domain.Incidents;
using FireCommand.Domain.Management;
using FireCommand.Domain.Vehicles;

namespace FireCommand.Application.Dispatch
{
    /// <summary>Alarm- und Ausrückeordnung: welche Fahrzeuge die Leitstelle für eine Meldung vorschlägt.</summary>
    public static class DispatchAdvice
    {
        /// <summary>Vorschlag nach allem, was über den Einsatz bekannt ist.</summary>
        public static IReadOnlyList<string> For(Incident incident, ControlCenter center) => For(incident.Scenario, incident.Known, center);

        /// <summary>Vorschlag für eine Lage, die genau so gemeldet ist.</summary>
        public static IReadOnlyList<string> For(IncidentScenario scenario, ControlCenter center) =>
            For(scenario, EmergencyCall.Accurate(scenario), center);

        /// <returns>Freie Fahrzeuge, je Aufgabe das nächste.</returns>
        private static IReadOnlyList<string> For(IncidentScenario scenario, EmergencyCall call, ControlCenter center)
        {
            var chosen = new List<string>();
            foreach (var isSuitable in NeedsOf(scenario, call))
            {
                string best = center.FreeVehicles.Where(vehicle => isSuitable(vehicle) && !chosen.Contains(vehicle.Id))
                    .OrderBy(vehicle => center.DistanceTo(vehicle.Id, scenario)).Select(vehicle => vehicle.Id).FirstOrDefault();
                if (best != null)
                    chosen.Add(best);
            }

            return chosen;
        }

        private static IEnumerable<System.Func<Vehicle, bool>> NeedsOf(IncidentScenario scenario, EmergencyCall call)
        {
            if (scenario.IsMedical)
            {
                foreach (var ambulance in AmbulancesFor(scenario, call))
                    yield return ambulance;
                if (!call.ReportsSevere)
                    yield break;
                yield return vehicle => vehicle.Type.CarriesDoctor;
                yield return vehicle => vehicle.Type.IsPolice;
                yield break;
            }

            if (scenario.IsCasualtyTrapped)
                yield return vehicle => vehicle.Type.HasRescueTools && vehicle.Type.TankLiters > 0;
            else
                yield return vehicle => vehicle.Type.TankLiters > 0 && !vehicle.Type.IsTanker;
            if (scenario.Kind == IncidentKind.ApartmentFire)
                yield return vehicle => vehicle.Type.HasLadder;
            if (scenario.Kind == IncidentKind.CommercialFire)
                yield return vehicle => vehicle.Type.IsTanker;
            if (scenario.IsCasualtyTrapped && call.ReportsPerson)
                yield return vehicle => vehicle.Type.HasHeavyRescueTools;
            // Ab einem Gebäudebrand oder einer Befreiung führt ein eigener Einsatzleiter.
            if (scenario.HasInterior || scenario.IsCasualtyTrapped)
                yield return vehicle => vehicle.Type.IsCommand;
            yield return vehicle => vehicle.Type.IsPolice;
            foreach (var ambulance in AmbulancesFor(scenario, call))
                yield return ambulance;
            if ((scenario.IsCasualtyTrapped && call.ReportsPerson) || scenario.Injured.Any(injury => injury.IsSevere))
                yield return vehicle => vehicle.Type.CarriesDoctor;
        }

        /// <summary>Jeder Rettungswagen nimmt eine Person mit.</summary>
        private static IEnumerable<System.Func<Vehicle, bool>> AmbulancesFor(IncidentScenario scenario, EmergencyCall call) =>
            Enumerable.Repeat<System.Func<Vehicle, bool>>(
                vehicle => vehicle.Type.CarriesPatients,
                scenario.IsMedical ? System.Math.Max(1, scenario.Injured.Count) : scenario.Injured.Count + (call.ReportsPerson ? 1 : 0));
    }
}
