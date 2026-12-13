using System.Collections.Generic;
using System.Linq;

namespace ServiceFinder.src.Core.Coverage
{
    /// <summary>The lots one service building serves, nearest first, with the totals for the detail box.</summary>
    public sealed class Catchment
    {
        private Catchment(IReadOnlyList<ServedLot> lots)
        {
            Lots = lots;
            Count = lots.Count;
            if (Count == 0)
            {
                return;
            }

            Users = lots.Sum(s => s.Need.Users);
            AverageMeters = lots.Average(s => s.Need.DistanceMeters);
            FarthestMeters = lots.Max(s => s.Need.DistanceMeters);
            BeyondCount = lots.Count(s => s.Need.IsFar);
        }

        public IReadOnlyList<ServedLot> Lots { get; }

        /// <summary>Number of served lots.</summary>
        public int Count { get; }

        /// <summary>Sum of the demand of the served lots for this service.</summary>
        public float Users { get; }

        /// <summary>Average distance in metres. Zero when empty.</summary>
        public float AverageMeters { get; }

        /// <summary>Largest distance in metres. Zero when empty.</summary>
        public float FarthestMeters { get; }

        /// <summary>Lots farther than the free distance.</summary>
        public int BeyondCount { get; }

        /// <summary>Lots that have a demand for the service and are assigned to the building.</summary>
        public static Catchment Of(IEnumerable<LotNeedSnapshot> lots, int buildingLot, CoverageService service)
        {
            var served = new List<ServedLot>();
            if (lots != null && buildingLot >= 0)
            {
                foreach (LotNeedSnapshot lot in lots)
                {
                    ServiceNeed need = lot.NeedFor(service);
                    if (need != null && need.Users > 0f && need.AssignedLot == buildingLot)
                    {
                        served.Add(new ServedLot(lot, need));
                    }
                }
            }

            return new Catchment(served.OrderBy(s => s.Need.DistanceMeters).ToList());
        }
    }
}
