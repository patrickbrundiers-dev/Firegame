namespace FireCommand.Domain.Units
{
    /// <summary>Dienstplan der Fahrzeuge, die nicht rund um die Uhr besetzt sind.</summary>
    public static class DutyHours
    {
        private const double NightBegins = 21;
        private const double NightEnds = 6;

        /// <summary>Beginn und Ende des Dienstes oder null, wenn das Fahrzeug immer besetzt ist.</summary>
        public static (int From, int To)? Of(string vehicleId)
        {
            if (vehicleId == RescueService.Ambulance2.Id)
                return (7, 19);
            return vehicleId == PoliceService.Patrol2.Id ? (8, 21) : null;
        }

        public static bool IsOnDuty(string vehicleId, double hour) => Of(vehicleId) is not { } hours || (hour >= hours.From && hour < hours.To);

        public static bool IsNight(double hour) => hour >= NightBegins || hour < NightEnds;
    }
}
