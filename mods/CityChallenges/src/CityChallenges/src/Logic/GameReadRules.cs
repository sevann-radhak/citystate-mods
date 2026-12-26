using System;

namespace CityChallenges.Logic
{
    /// <summary>
    /// Small rules that the game reader uses to turn game numbers into values.
    /// Pure code: no game types, so they are unit tested.
    /// </summary>
    public static class GameReadRules
    {
        /// <summary>Area of one park cell in square metres (4 m by 4 m).</summary>
        public const int ParkCellSquareMetres = 16;

        /// <summary>A park counts for the park challenge from this area in square metres.</summary>
        public const int BigParkSquareMetres = 10000;

        /// <summary>The floor scan runs only from this population.</summary>
        public const int FloorScanMinPopulation = 10000;

        /// <summary>True when a park with this many cells is at least 10,000 square metres.</summary>
        public static bool IsBigPark(int cellCount)
        {
            if (cellCount <= 0) return false;
            return (long)cellCount * ParkCellSquareMetres >= BigParkSquareMetres;
        }

        /// <summary>
        /// True when the floor scan should run: the population is 10,000 or more and lowrise has no gold yet.
        /// Otherwise the value is sent as 0.
        /// </summary>
        public static bool ShouldScanFloors(int population, bool lowriseHasGold)
        {
            return population >= FloorScanMinPopulation && !lowriseHasGold;
        }

        /// <summary>
        /// Middle and upper class share in percent: (middle class + upper class residents) x 100 / city population.
        /// The city population must be above 0.
        /// </summary>
        public static double MiddleUpperShare(int middleClass, int upperClass, int cityPopulation)
        {
            if (cityPopulation <= 0) throw new ArgumentOutOfRangeException("cityPopulation");
            return ((double)middleClass + upperClass) * 100.0 / cityPopulation;
        }
    }
}
