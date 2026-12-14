using ServiceFinder.src.Core.Domain;
using System.Collections.Generic;

namespace ServiceFinder.src.Core.Coverage
{
    /// <summary>
    /// One problem group: the lots of one kind (homes or businesses) that lack a service, or
    /// have it too far away. Shown as one card in the Problems tab.
    /// </summary>
    public sealed class ServiceCoverage
    {
        public ServiceCoverage(CoverageService service, CoverageGap gap, bool isResidential, IReadOnlyList<LotNeedSnapshot> lots)
        {
            Service = service;
            Gap = gap;
            IsResidential = isResidential;
            Lots = lots;

            float x = 0f, y = 0f, z = 0f;
            foreach (LotNeedSnapshot lot in lots)
            {
                x += lot.X;
                y += lot.Y;
                z += lot.Z;
            }
            if (lots.Count > 0)
            {
                x /= lots.Count;
                y /= lots.Count;
                z /= lots.Count;
            }
            CentroidX = x;
            CentroidY = y;
            CentroidZ = z;
        }

        public CoverageService Service { get; }

        public CoverageGap Gap { get; }

        public bool IsResidential { get; }

        public IReadOnlyList<LotNeedSnapshot> Lots { get; }

        /// <summary>Average position of the lots: where the camera goes.</summary>
        public float CentroidX { get; }
        public float CentroidY { get; }
        public float CentroidZ { get; }

        /// <summary>Panel category of the service.</summary>
        public Category Category => Service.Category();

        /// <summary>Uncovered is critical, far is a warning.</summary>
        public Severity Severity => Gap == CoverageGap.Uncovered ? Severity.Critical : Severity.Warning;

        /// <summary>Stable identifier, used to remember the card whose lots are drawn.</summary>
        /// <summary>Demand of the lots for this service: residents or jobs that lack it or have it too far.</summary>
        public float Demand
        {
            get
            {
                float sum = 0f;
                foreach (LotNeedSnapshot lot in Lots)
                {
                    ServiceNeed need = lot.NeedFor(Service);
                    if (need != null)
                    {
                        sum += need.Users;
                    }
                }
                return sum;
            }
        }

        public string Key => "coverage|" + Service + "|" + Gap + "|" + (IsResidential ? "homes" : "businesses");
    }
}
