namespace ServiceFinder.src.Core.Coverage
{
    /// <summary>One service a lot needs: its demand, the building that serves it and the distance to it.</summary>
    public sealed class ServiceNeed
    {
        public ServiceNeed(CoverageService service, float users, int assignedLot, float distanceMeters)
        {
            Service = service;
            Users = users;
            AssignedLot = assignedLot;
            DistanceMeters = distanceMeters;
        }

        public CoverageService Service { get; }

        /// <summary>Demand of the lot for this service (residents or jobs served).</summary>
        public float Users { get; }

        /// <summary>Lot index of the serving building, or -1 when none is assigned.</summary>
        public int AssignedLot { get; }

        /// <summary>Distance in metres (X/Z plane) to the serving building, or -1 when none.</summary>
        public float DistanceMeters { get; }

        public bool IsUncovered => AssignedLot < 0;

        public bool IsFar => !IsUncovered && DistanceMeters > CoverageThresholds.FreeDistanceMeters;
    }
}
