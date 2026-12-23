using CityAdvisor.src.Core.Domain;

namespace CityAdvisor.src.Core.Analysis
{
    /// <summary>Totals of one category: the numbers on its card in the panel.</summary>
    public sealed class CategorySummary
    {
        public CategorySummary(Category category)
        {
            Category = category;
        }

        public Category Category { get; }

        /// <summary>All buildings of the category, open or closed.</summary>
        public int Count { get; set; }

        /// <summary>Users of open buildings (not used for utilities; without the fire stations, see <see cref="FireUsers"/>).</summary>
        public float Users { get; set; }

        /// <summary>Capacity of open buildings (not used for utilities; without the fire stations, see <see cref="FireCapacity"/>).</summary>
        public float Capacity { get; set; }

        /// <summary>1.7.1: the fire stations of the Security card, open or closed. They are in <see cref="Count"/> too.</summary>
        public int FireCount { get; set; }

        /// <summary>1.7.1: buildings served by the open fire stations. Not in <see cref="Users"/>: these are buildings, not people.</summary>
        public float FireUsers { get; set; }

        /// <summary>1.7.1: capacity of the open fire stations. Not in <see cref="Capacity"/>.</summary>
        public float FireCapacity { get; set; }

        /// <summary>1.7.1: usage of the fire stations. Zero without an open one.</summary>
        public float FireUsage => FireCapacity > 0f ? FireUsers / FireCapacity : 0f;

        /// <summary>Network load for utilities. Zero for other categories.</summary>
        public float NetworkLoad { get; set; }

        public int Critical { get; set; }

        public int Warning { get; set; }

        /// <summary>Items to watch (SPEC v8.3): not a problem yet.</summary>
        public int Watch { get; set; }

        /// <summary>Homes at risk (health): the homes of the worst level. Zero for other categories.</summary>
        public int HomesAtRisk { get; set; }

        /// <summary>Buildings with low security (below 35): the Security card. Zero for other categories.</summary>
        public int AtRisk { get; set; }

        /// <summary>Alerts the game shows for this category (MainInterface.alertCounts). Zero when none.</summary>
        public int GameAlerts { get; set; }

        /// <summary>The worst level of the card: its chip.</summary>
        public Severity Level => Critical > 0 ? Severity.Critical : Warning > 0 ? Severity.Warning : Watch > 0 ? Severity.Watch : Severity.Ok;

        /// <summary>The number on the chip: the count of the worst level. Zero for Ok.</summary>
        public int LevelCount => Critical > 0 ? Critical : Warning > 0 ? Warning : Watch;

        /// <summary>Adds one item of a level to the counts. Ok and Info add nothing.</summary>
        public void Add(Severity severity)
        {
            switch (severity)
            {
                case Severity.Critical: Critical++; break;
                case Severity.Warning: Warning++; break;
                case Severity.Watch: Watch++; break;
            }
        }

        /// <summary>Monthly cost of all buildings of the category.</summary>
        public float Cost { get; set; }

        /// <summary>Open buildings that are already full (users at or over capacity). Not used for utilities.</summary>
        public int FullNow { get; set; }

        /// <summary>
        /// Months until the next building of the category is full. Buildings that are already full do not count.
        /// Null when none fills up within <see cref="UsageTrend.MaxMonths"/> (that value means "or more").
        /// </summary>
        public int? SoonestFullMonths { get; set; }

        /// <summary>Buses in use in the open depots. Transport only.</summary>
        public int FleetInUse { get; set; }

        /// <summary>Buses of the open depots. Transport only.</summary>
        public int FleetSize { get; set; }

        /// <summary>Buses the bus lines need, city-wide. Transport only.</summary>
        public int FleetNeeded { get; set; }

        /// <summary>
        /// Usage of the category: network load for utilities, users / capacity otherwise,
        /// and buses in use / buses for depots (they have no places).
        /// </summary>
        public float Usage =>
            Category.IsUtility() ? NetworkLoad
            : Capacity > 0f ? Users / Capacity
            : UsageCalculator.Fleet(FleetInUse, FleetSize);
    }
}
