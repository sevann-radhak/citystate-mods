namespace CityAdvisor.src.Core.City
{
    /// <summary>What the City tab shows. Each part is null when the game could not give it.</summary>
    public sealed record CityOverview
    {
        public FinanceSnapshot Finance { get; init; }

        public MilestoneSnapshot Milestones { get; init; }

        public PulseSnapshot Pulse { get; init; }
    }
}
