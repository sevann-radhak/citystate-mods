namespace ServiceFinder.src.Core.Domain
{
    /// <summary>The eight service groups shown in the panel.</summary>
    public enum Category
    {
        Education,
        Health,
        Security,
        Energy,
        Water,
        Waste,
        Parks,
        Transport,
    }

    /// <summary>Helpers for <see cref="Category"/>.</summary>
    public static class CategoryExtensions
    {
        /// <summary>True for energy, water and waste: one city-wide network each.</summary>
        public static bool IsUtility(this Category category)
        {
            return category is Category.Energy or Category.Water or Category.Waste;
        }

        /// <summary>Lower-case name used inside localization keys, e.g. "education".</summary>
        public static string Key(this Category category)
        {
            return category.ToString().ToLowerInvariant();
        }
    }
}
