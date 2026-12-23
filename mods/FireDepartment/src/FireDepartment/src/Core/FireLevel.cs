using System;

namespace FireDepartment.Core
{
    /// <summary>Size of one fire.</summary>
    public enum FireLevel { Small = 0, Moderate = 1, Large = 2, Extreme = 3 }

    /// <summary>Draws the size of a fire and the crew it needs.</summary>
    public static class FireLevels
    {
        /// <summary>Share of all fires that are small.</summary>
        public const double SmallShare = 0.45;

        // Serious fire shares (of the serious fires).
        private const double FactoryExtremeShare = 0.06;
        private const double TallExtremeShare = 0.05;
        private const int TallFloors = 12;

        private const double LargeBase = 0.15;
        private const double LargePerFloor = 0.02;
        private const int LargeFreeFloors = 4;
        private const double LargeFloorMax = 0.35;
        private const double FactoryLargeShare = 0.15;
        private const double ShopLargeShare = 0.05;

        // Ladder limits.
        private const int ModerateLadderFloors = 7;
        private const int LargeLadderFloors = 4;

        // Time to put out a small fire: 25 s + 0 to 15 s.
        private const double SmallSecondsBase = 25.0;
        private const double SmallSecondsRange = 15.0;

        // Control factor: at least 1, at most 2.
        private const double ControlFactorMin = 1.0;
        private const double ControlFactorMax = 2.0;

        /// <summary>Starts per serious fire: all fires divided by the serious ones.</summary>
        public static double StartsPerSerious => 1.0 / (1.0 - SmallShare);

        /// <summary>Draws the size of one fire. Always uses two dice values.</summary>
        public static FireLevel Draw(BuildingKind kind, int floors, IDice dice)
        {
            double share = dice.Next();
            double roll = dice.Next();
            return share < SmallShare ? FireLevel.Small : DrawSerious(kind, floors, roll);
        }

        /// <summary>Size of a serious fire from a roll in [0, 1).</summary>
        public static FireLevel DrawSerious(BuildingKind kind, int floors, double roll)
        {
            bool factory = kind == BuildingKind.Factory;
            bool shop = kind == BuildingKind.Shop;

            double extreme = Math.Max(factory ? FactoryExtremeShare : 0.0,
                                      floors >= TallFloors ? TallExtremeShare : 0.0);

            double large = Math.Min(LargeFloorMax, LargeBase + LargePerFloor * Math.Max(0, floors - LargeFreeFloors))
                           + (factory ? FactoryLargeShare : 0.0)
                           + (shop ? ShopLargeShare : 0.0);

            if (roll < extreme) return FireLevel.Extreme;
            if (roll < extreme + large) return FireLevel.Large;
            return FireLevel.Moderate;
        }

        /// <summary>Engines a fire of this size needs.</summary>
        public static int Engines(FireLevel level)
        {
            switch (level)
            {
                case FireLevel.Moderate: return 1;
                case FireLevel.Large: return 2;
                case FireLevel.Extreme: return 3;
                default: return 0;
            }
        }

        /// <summary>Ladders a fire of this size and height needs.</summary>
        public static int Ladders(FireLevel level, int floors)
        {
            switch (level)
            {
                case FireLevel.Moderate: return floors >= ModerateLadderFloors ? 1 : 0;
                case FireLevel.Large: return floors >= LargeLadderFloors ? 1 : 0;
                case FireLevel.Extreme: return 1;
                default: return 0;
            }
        }

        /// <summary>Seconds to put out a small fire: 25 + 15 x random value.</summary>
        public static double SmallSeconds(IDice dice)
        {
            return SmallSecondsBase + SmallSecondsRange * dice.Next();
        }

        /// <summary>
        /// Factor for the time on site: needed units divided by sent units, between 1 and 2.
        /// Sent is taken as at least 1.
        /// </summary>
        public static double ControlFactor(int needed, int sent)
        {
            if (needed <= 0) return ControlFactorMin;
            int units = Math.Max(1, sent);
            return Math.Clamp(needed / (double)units, ControlFactorMin, ControlFactorMax);
        }
    }
}
