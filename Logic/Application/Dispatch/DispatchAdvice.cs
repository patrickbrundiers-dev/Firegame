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
        /// <returns>Freie Fahrzeuge, je Aufgabe das nächste.</returns>
        public static IReadOnlyList<string> For(IncidentScenario scenario, ControlCenter center)
        {
            var chosen = new List<string>();
            foreach (var isSuitable in NeedsOf(scenario))
            {
                string best = center.FreeVehicles.Where(vehicle => isSuitable(vehicle) && !chosen.Contains(vehicle.Id))
                    .OrderBy(vehicle => center.DistanceTo(vehicle.Id, scenario)).Select(vehicle => vehicle.Id).FirstOrDefault();
                if (best != null)
                    chosen.Add(best);
            }

            return chosen;
        }

        private static IEnumerable<System.Func<Vehicle, bool>> NeedsOf(IncidentScenario scenario)
        {
            if (scenario.IsMedical)
            {
                foreach (var ambulance in AmbulancesFor(scenario))
                    yield return ambulance;
                if (!scenario.IsSevere && !scenario.Injured.Any(injury => injury.IsSevere))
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
            if (scenario.IsCasualtyTrapped)
                yield return vehicle => vehicle.Type.HasHeavyRescueTools;
            // Ab einem Gebäudebrand oder einer Befreiung führt ein eigener Einsatzleiter.
            if (scenario.HasInterior || scenario.IsCasualtyTrapped)
                yield return vehicle => vehicle.Type.IsCommand;
            yield return vehicle => vehicle.Type.IsPolice;
            foreach (var ambulance in AmbulancesFor(scenario))
                yield return ambulance;
            if (scenario.IsCasualtyTrapped || scenario.Injured.Any(injury => injury.IsSevere))
                yield return vehicle => vehicle.Type.CarriesDoctor;
        }

        /// <summary>Jeder Rettungswagen nimmt eine Person mit.</summary>
        private static IEnumerable<System.Func<Vehicle, bool>> AmbulancesFor(IncidentScenario scenario) =>
            Enumerable.Repeat<System.Func<Vehicle, bool>>(vehicle => vehicle.Type.CarriesPatients, scenario.PeopleHurt);
    }
}
