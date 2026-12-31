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

        /// <summary>The game's class potentials and the population (P2). Null when the game could not give them.</summary>
        public ClassPotentials Classes { get; init; }

        /// <summary>World.cityWarmingUp: the first 3 passes. The game neither builds nor abandons.</summary>
        public bool WarmingUp { get; init; }

        /// <summary>World.godLoopPasses: the passes of the game since the load, for the self-checks (2.2.1). Null when not read.</summary>
        public int? GamePass { get; init; }

        /// <summary>
        /// 1.3.2: the first passes after a load (World.godLoopPasses below <see cref="SettledPasses"/>). The land value and the nature
        /// still come from empty maps, so their cards would be false alarms.
        /// </summary>
        public bool Settling { get; init; }

        /// <summary>
        /// 3 passes of warm-up, then 8 passes: the game updates one lot in 8 each pass (lotIndex % 8), so after 8 passes every
        /// lot has its real nature and land value (1.4.0 R2/C5: 5 passes left some lots with the values of the empty maps).
        /// </summary>
        public const int SettledPasses = 11;

        /// <summary>
        /// B10: the values read from the game's snapshot (unemployment, the pulse) are real only after this many passes.
        /// Round 2 (PC2): position 42 was still 0 one pass after World.cityWarmingUp became false, so "more than 3" is required.
        /// </summary>
        public const int ValuePasses = 3;

        /// <summary>B10: true when the game's values can be shown: not warming up, and more passes than <see cref="ValuePasses"/>. An unknown pass count is not ready.</summary>
        public static bool ValuesReady(int? passes, bool warmingUp) => !warmingUp && passes.HasValue && passes.Value > ValuePasses;

        /// <summary>
        /// 1.3.0: false for the first seconds after a load, when the game's GDP or its population goal is still 0. The goals and the
        /// debt are not shown then.
        /// </summary>
        public bool GameStatsReady =>
            (Finance == null || Finance.ModeledGdp > 0)
            && (Milestones == null || !System.Linq.Enumerable.Any(Milestones.Goals,
                g => g.LabelKey != null && g.LabelKey.StartsWith("ms_pop", System.StringComparison.Ordinal) && g.Value is float v && v <= 0f));
    }
}
