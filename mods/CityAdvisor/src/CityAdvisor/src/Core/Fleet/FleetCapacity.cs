using System;

namespace CityAdvisor.src.Core.Fleet
{
    /// <summary>
    /// The vehicles a building can send out with its staff (SPEC v8.5): floor(workers / workers per vehicle), at
    /// least 1 when it has workers. The game's numbers per vehicle are TrafficManager fields, read at run time;
    /// <see cref="DefaultWorkersPerVehicle"/> is used only when a field is not found. Pure logic.
    /// </summary>
    public static class FleetCapacity
    {
        /// <summary>The game's values: ambulance 10, police 12, garbage 8, school bus 20. Buses have no staff rule.</summary>
        public static int? DefaultWorkersPerVehicle(FleetKind kind)
        {
            switch (kind)
            {
                case FleetKind.Ambulance: return 10;
                case FleetKind.Police: return 12;
                case FleetKind.Garbage: return 8;
                case FleetKind.SchoolBus: return 20;
                // 1.8.0: fire trucks come from another mod; the game has no limit for them.
                case FleetKind.Fire: return 0;
                default: return null;
            }
        }

        /// <summary>Vehicles for the staff. 0 without workers or without a valid number per vehicle.</summary>
        public static int Vehicles(float workers, int workersPerVehicle)
        {
            if (workers <= 0f || workersPerVehicle <= 0 || float.IsNaN(workers) || float.IsInfinity(workers))
            {
                return 0;
            }

            return Math.Max(1, (int)Math.Floor(workers / workersPerVehicle));
        }
    }

    /// <summary>The numbers of one bus line for the vehicle card (SPEC v8.5). Only the game's line data. Pure logic.</summary>
    public static class BusLineNumbers
    {
        /// <summary>Riders per bus, as the average of the line: users / assigned buses. Null without buses.</summary>
        public static int? PerBus(int users, int assigned)
        {
            if (assigned <= 0 || users < 0)
            {
                return null;
            }

            return (int)Math.Round(users / (double)assigned, MidpointRounding.AwayFromZero);
        }

        /// <summary>The line speed in percent (the game's averageSpeed is 0 to 1).</summary>
        public static int SpeedPercent(float averageSpeed)
        {
            if (float.IsNaN(averageSpeed) || float.IsInfinity(averageSpeed))
            {
                return 0;
            }

            return (int)Math.Round(Math.Max(0f, Math.Min(1f, averageSpeed)) * 100f, MidpointRounding.AwayFromZero);
        }

        /// <summary>Fill of the bus bar: assigned / optimal, 0 to 1. 0 when the line needs no bus.</summary>
        public static float BarFill(int assigned, int optimal)
        {
            if (optimal <= 0)
            {
                return assigned > 0 ? 1f : 0f;
            }

            return Math.Max(0f, Math.Min(1f, assigned / (float)optimal));
        }
    }
}
