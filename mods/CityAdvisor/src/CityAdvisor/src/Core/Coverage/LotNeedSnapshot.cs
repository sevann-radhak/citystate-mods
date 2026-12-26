using System.Collections.Generic;

namespace CityAdvisor.src.Core.Coverage
{
    /// <summary>
    /// Plain copy of one lot's service needs, read from the game once per scan.
    /// Only lots with at least one need are copied.
    /// </summary>
    public sealed class LotNeedSnapshot
    {
        public LotNeedSnapshot(int lotIndex, bool isResidential, float x, float y, float z, IReadOnlyList<ServiceNeed> needs)
        {
            LotIndex = lotIndex;
            IsResidential = isResidential;
            X = x;
            Y = y;
            Z = z;
            Needs = needs;
        }

        public int LotIndex { get; }

        /// <summary>True for homes, false for businesses (commercial, industrial, office).</summary>
        public bool IsResidential { get; }

        public float X { get; }
        public float Y { get; }
        public float Z { get; }

        public IReadOnlyList<ServiceNeed> Needs { get; }

        /// <summary>2.1.0: a home that chooses a private school (LotManager.ChoosesPrivateSchool). False for businesses.</summary>
        public bool ChoosesPrivate { get; init; }

        /// <summary>The need for one service, or null when the lot does not use it.</summary>
        public ServiceNeed NeedFor(CoverageService service)
        {
            foreach (ServiceNeed need in Needs)
            {
                if (need.Service == service)
                {
                    return need;
                }
            }
            return null;
        }
    }
}
