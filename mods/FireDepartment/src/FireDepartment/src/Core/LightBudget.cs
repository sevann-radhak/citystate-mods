using System;

namespace FireDepartment.Core
{
    /// <summary>One fire as the light budget sees it.</summary>
    public readonly struct FireLight
    {
        public FireLight(double distance, bool wasLit)
        {
            Distance = distance;
            WasLit = wasLit;
        }

        /// <summary>Metres from the camera to the fire.</summary>
        public double Distance { get; }

        /// <summary>True when the fire had its lights in the last frame.</summary>
        public bool WasLit { get; }
    }

    /// <summary>
    /// Which fires get the real point lights of the mod. At most 8 lights in all: the truck lights first (up to 4), the rest for fires:
    /// 2 lights for each fire, at most 3 fires, the nearest first, none above 600 m. A lit fire keeps its lights unless another fire is
    /// 20 % nearer. Nothing is allocated: the caller gives the arrays.
    /// </summary>
    public static class LightBudget
    {
        /// <summary>Real lights of the mod at one time.</summary>
        public const int TotalLights = 8;

        /// <summary>Most truck lights that count against the budget.</summary>
        public const int MaxTruckLights = 4;

        /// <summary>Lights of one fire: the two sides toward the camera.</summary>
        public const int LightsPerFire = 2;

        /// <summary>Most fires with lights at one time.</summary>
        public const int MaxFires = 3;

        /// <summary>No fire above this distance (metres) gets lights.</summary>
        public const double RangeMetres = 600.0;

        // A lit fire counts as this share of its distance: a fire 20 % nearer takes its place.
        private const double KeepShare = 0.8;

        /// <summary>Fires that get lights when <paramref name="truckLights"/> truck lights are on (0 .. 4 count).</summary>
        public static int FireSlots(int truckLights, int maxFires = MaxFires)
        {
            int used = Math.Min(MaxTruckLights, Math.Max(0, truckLights));
            int left = TotalLights - used;
            return Math.Max(0, Math.Min(Math.Min(MaxFires, maxFires), left / LightsPerFire));
        }

        /// <summary>
        /// Chooses the lit fires. <paramref name="fires"/>[0 .. count - 1] are the fires; <paramref name="lit"/> gets true for each lit fire
        /// (its length must be at least <paramref name="count"/>). Returns the number of lit fires.
        /// </summary>
        public static int Assign(FireLight[] fires, int count, int truckLights, bool[] lit, int maxFires = MaxFires,
            double rangeMetres = RangeMetres)
        {
            if (fires == null) throw new ArgumentNullException(nameof(fires));
            if (lit == null) throw new ArgumentNullException(nameof(lit));
            if (count < 0 || count > fires.Length || count > lit.Length) throw new ArgumentOutOfRangeException(nameof(count));

            for (int i = 0; i < count; i++) lit[i] = false;

            int slots = FireSlots(truckLights, maxFires);
            int chosen = 0;
            while (chosen < slots)
            {
                int best = -1;
                double bestKey = double.PositiveInfinity;
                for (int i = 0; i < count; i++)
                {
                    if (lit[i] || !Eligible(fires[i].Distance, rangeMetres)) continue;
                    double key = Key(fires[i]);
                    if (key < bestKey)
                    {
                        bestKey = key;
                        best = i;
                    }
                }
                if (best < 0) break;
                lit[best] = true;
                chosen++;
            }
            return chosen;
        }

        /// <summary>True when a fire at this distance may get lights.</summary>
        public static bool Eligible(double distance, double rangeMetres = RangeMetres)
        {
            return !double.IsNaN(distance) && distance <= rangeMetres;
        }

        // The distance a fire is judged by: a lit fire counts 20 % nearer, so a fire must be 20 % nearer to take its place.
        private static double Key(FireLight fire)
        {
            return fire.WasLit ? fire.Distance * KeepShare : fire.Distance;
        }
    }
}
