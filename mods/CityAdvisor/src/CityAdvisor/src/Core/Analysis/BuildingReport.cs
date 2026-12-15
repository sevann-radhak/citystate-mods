using CityAdvisor.src.Core.Domain;

namespace CityAdvisor.src.Core.Analysis
{
    /// <summary>One analysed building: its snapshot, diagnosis and usage.</summary>
    public sealed class BuildingReport
    {
        public BuildingReport(BuildingSnapshot snapshot, int ordinal, Diagnosis diagnosis, float usage)
        {
            Snapshot = snapshot;
            Ordinal = ordinal;
            Diagnosis = diagnosis;
            Usage = usage;
        }

        public BuildingSnapshot Snapshot { get; }

        /// <summary>Number of this building type in scan order, starting at 1 (the "#7" in the name).</summary>
        public int Ordinal { get; }

        public Diagnosis Diagnosis { get; }

        /// <summary>Users divided by capacity, or the network load for utilities.</summary>
        public float Usage { get; }

        public Category Category => Snapshot.Category;

        public bool IsOpen => Snapshot.IsOpen;

        public UsageLevel Level => UsageScale.LevelOf(Usage, Snapshot.IsOpen, Snapshot.Category);

        /// <summary>True for warnings and critical problems.</summary>
        public bool NeedsAttention =>
            Diagnosis.Severity is Severity.Warning or Severity.Critical;

        /// <summary>True for "watch": not a problem yet (SPEC v8.3). Grouped as a card, never counted as a problem.</summary>
        public bool IsWatch => Diagnosis.Severity == Severity.Watch;
    }
}
