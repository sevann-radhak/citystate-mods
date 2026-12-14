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

        /// <summary>Users of open buildings (not used for utilities).</summary>
        public float Users { get; set; }

        /// <summary>Capacity of open buildings (not used for utilities).</summary>
        public float Capacity { get; set; }

        /// <summary>Network load for utilities. Zero for other categories.</summary>
        public float NetworkLoad { get; set; }

        public int Critical { get; set; }

        public int Warning { get; set; }

        /// <summary>Monthly cost of all buildings of the category.</summary>
        public float Cost { get; set; }

        /// <summary>Open buildings that are already full (users at or over capacity). Not used for utilities.</summary>
        public int FullNow { get; set; }

        /// <summary>
        /// Months until the next building of the category is full. Buildings that are already full do not count.
        /// Null when none fills up within <see cref="UsageTrend.MaxMonths"/> (that value means "or more").
        /// </summary>
        public int? SoonestFullMonths { get; set; }

        /// <summary>Usage of the category: network load for utilities, users / capacity otherwise.</summary>
        public float Usage =>
            Category.IsUtility() ? NetworkLoad : (Capacity > 0f ? Users / Capacity : 0f);
    }
}
