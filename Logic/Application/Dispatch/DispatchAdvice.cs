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

        private static bool IsReserve(Vehicle vehicle) => StationCatalog.OfVehicle(vehicle.Id).Reserve.Contains(vehicle);

        private static IEnumerable<System.Func<Vehicle, bool>> NeedsOf(IncidentScenario scenario)
        {
            if (scenario.IsMedical)
            {
                yield return vehicle => vehicle.Type.CarriesPatients;
                if (!scenario.IsSevere)
                    yield break;
                yield return vehicle => vehicle.Type.CarriesDoctor;
                yield return vehicle => vehicle.Type.IsPolice;
                yield break;
            }

            if (scenario.IsCasualtyTrapped)
                yield return vehicle => vehicle.Type.HasRescueTools && vehicle.Type.TankLiters > 0;
            else
                yield return vehicle => vehicle.Type.TankLiters > 0 && !IsReserve(vehicle);
            if (scenario.Kind == IncidentKind.ApartmentFire)
                yield return vehicle => vehicle.Type.HasLadder;
            if (scenario.Kind == IncidentKind.CommercialFire)
                yield return vehicle => vehicle.Type.TankLiters > 0 && IsReserve(vehicle);
            if (scenario.IsCasualtyTrapped)
                yield return vehicle => vehicle.Type.HasHeavyRescueTools;
            yield return vehicle => vehicle.Type.IsPolice;
            if (scenario.CasualtyAt == null)
                yield break;

            yield return vehicle => vehicle.Type.CarriesPatients;
            if (scenario.IsCasualtyTrapped)
                yield return vehicle => vehicle.Type.CarriesDoctor;
        }
    }
}
