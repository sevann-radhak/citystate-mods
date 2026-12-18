namespace CityAdvisor.src.Core.City
{
    /// <summary>What the City tab shows. Each part is null when the game could not give it.</summary>
    public sealed record CityOverview
    {
        public FinanceSnapshot Finance { get; init; }

        public MilestoneSnapshot Milestones { get; init; }

        public PulseSnapshot Pulse { get; init; }

        /// <summary>The numbers of the goal plans. Null when the game could not give them.</summary>
        public CityEconomy Economy { get; init; }

        /// <summary>The demand of the nine tax classes, in people (1.3.0, C4). Null when the game could not give it.</summary>
        public DemandSnapshot Demand { get; init; }
    }
}
