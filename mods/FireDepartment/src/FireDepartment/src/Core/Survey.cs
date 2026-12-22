using System;

namespace FireDepartment.Core
{
    /// <summary>
    /// Counts the buildings of the city and the safe ones. It visits the lots in parts, so no frame reads the whole city.
    /// The totals are new after the last lot.
    /// </summary>
    public sealed class Survey
    {
        /// <summary>One part each day: the whole city in a month.</summary>
        private const int Parts = 30;

        private const double AllSafe = 100.0;

        private int cursor;
        private int buildings, safe; // of the round that runs now
        private bool wholeCity;

        /// <summary>Lots to visit now. 0: nothing to do until the next day.</summary>
        public int Waiting { get; private set; }

        /// <summary>Buildings of the last complete round.</summary>
        public int Buildings { get; private set; }

        /// <summary>Percent of safe buildings, the green ones on the map, in the last complete round.</summary>
        public double SafePercent { get; private set; } = AllSafe;

        /// <summary>Complete rounds.</summary>
        public int Rounds { get; private set; }

        public bool HasResult => Rounds > 0;

        /// <summary>A new day: the next part of the city. A visit of the whole city already does this work.</summary>
        public void VisitPart(int lotCount)
        {
            if (!wholeCity) Waiting = Math.Max(Waiting, PartSize(lotCount));
        }

        /// <summary>Visits the whole city now, from the first lot. The last totals stay until the end.</summary>
        public void VisitAll(int lotCount)
        {
            cursor = buildings = safe = 0;
            wholeCity = true;
            Waiting = lotCount;
            if (lotCount <= 0) EndRound();
        }

        /// <summary>Stops until the next day.</summary>
        public void Stop()
        {
            wholeCity = false;
            Waiting = 0;
        }

        /// <summary>Visits one lot. The score is NaN for a lot without a building that can burn.</summary>
        public void Visit(int lotCount, Func<int, double> scoreOf)
        {
            Waiting--;
            if (cursor < lotCount)
            {
                double score = scoreOf(cursor++);
                if (!double.IsNaN(score))
                {
                    buildings++;
                    if (FireRules.LevelOf(score) == Safety.Safe) safe++;
                }
            }
            if (cursor >= lotCount) EndRound();
            else if (wholeCity) Waiting = lotCount - cursor; // the city can grow during the visit
        }

        /// <summary>The number of buildings from a save, until the first round ends.</summary>
        public void Restore(int savedBuildings) => Buildings = Math.Max(0, savedBuildings);

        public static int PartSize(int lotCount) => lotCount <= 0 ? 0 : (lotCount - 1) / Parts + 1;

        private void EndRound()
        {
            Buildings = buildings;
            SafePercent = buildings == 0 ? AllSafe : AllSafe * safe / buildings;
            Rounds++;
            cursor = buildings = safe = 0;
            if (wholeCity) Stop();
        }
    }
}
