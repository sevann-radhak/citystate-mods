using System;
using System.Collections.Generic;

namespace CityAdvisor.src.Core.Analysis
{
    /// <summary>
    /// Cost and staff of the buildings that pass the filter. The header shows them, so they always match the list.
    /// Depots have no staff in the game: they count for the cost only.
    /// </summary>
    public sealed class ViewTotals
    {
        /// <summary>Monthly cost of all the buildings, also the closed ones when the game charges them.</summary>
        public float Cost { get; private set; }

        /// <summary>
        /// Workers of the open buildings. Can be more than the jobs: the game hires whole households, and lets people
        /// who change jobs go up to 5 % over (Economy.HasUnfulfilledJobs, LotManager.RecordJob).
        /// </summary>
        public float Workers { get; private set; }

        /// <summary>Jobs of the open buildings.</summary>
        public float Jobs { get; private set; }

        /// <summary>Empty jobs, counted per building: extra workers in one do not fill the jobs of another.</summary>
        public float Vacancies { get; private set; }

        /// <summary>Jobs with a worker. Filled plus vacant is always the number of jobs.</summary>
        public float Filled => Jobs - Vacancies;

        /// <summary>Workers above the jobs of their own building. Filled plus extra is always the number of workers.</summary>
        public float Extra => Workers - Filled;

        public static ViewTotals Of(IEnumerable<BuildingReport> buildings)
        {
            ViewTotals totals = new();
            foreach (BuildingReport b in buildings)
            {
                totals.Cost += b.Snapshot.MonthlyCost;
                totals.Vacancies += VacanciesOf(b);
                if (b.IsOpen && !b.Snapshot.IsFleet)
                {
                    totals.Workers += b.Snapshot.Workers;
                    totals.Jobs += b.Snapshot.Jobs;
                }
            }
            return totals;
        }

        /// <summary>Empty jobs of one building, never below 0. A closed building looks for nobody: it has none.</summary>
        public static float VacanciesOf(BuildingReport b)
        {
            return b.IsOpen && !b.Snapshot.IsFleet ? Math.Max(0f, b.Snapshot.Jobs - b.Snapshot.Workers) : 0f;
        }
    }
}
