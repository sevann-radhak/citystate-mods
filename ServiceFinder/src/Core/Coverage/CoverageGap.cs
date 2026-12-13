namespace ServiceFinder.src.Core.Coverage
{
    /// <summary>Why a lot is not well served. Uncovered comes first in the lists.</summary>
    public enum CoverageGap
    {
        /// <summary>No building of the service is assigned to the lot.</summary>
        Uncovered,

        /// <summary>A building is assigned, but more than the free distance away.</summary>
        Far,
    }
}
