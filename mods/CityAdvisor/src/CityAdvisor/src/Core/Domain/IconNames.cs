namespace CityAdvisor.src.Core.Domain
{
    /// <summary>
    /// The file name of the solid icon of each service: one PNG per kind, in the mod's Icons folder.
    /// Pure logic (no game, no files): the game code reads the file. A kind without its own file uses its category's icon.
    /// </summary>
    public static class IconNames
    {
        /// <summary>
        /// The icon file of a building: its kind first, then its category (kind None, or a category without kinds).
        /// Never null: every category and kind has a file name.
        /// </summary>
        public static string For(Category category, ServiceKind kind)
        {
            switch (kind)
            {
                case ServiceKind.Elementary: return "primary.png";
                case ServiceKind.HighSchool: return "secondary.png";
                case ServiceKind.University: return "university.png";
                case ServiceKind.Police: return "police.png";
                case ServiceKind.Fire: return "fire.png";
                case ServiceKind.Prison: return "prison.png";
                case ServiceKind.Landfill: return "landfill.png";
                case ServiceKind.Recycling: return "recycling.png";
            }

            switch (category)
            {
                case Category.Education: return "secondary.png";
                case Category.Health: return "hospital.png";
                case Category.Security: return "police.png";
                case Category.Energy: return "power.png";
                case Category.Water: return "water.png";
                case Category.Waste: return "recycling.png";
                case Category.Nature: return "park.png";
                case Category.Transport: return "bus.png";
                default: return "park.png";
            }
        }

        /// <summary>
        /// The reserve file of a category, used when its own file is missing: the older icons kept in the Icons folder.
        /// Null for the categories that never had one.
        /// </summary>
        public static string Fallback(Category category)
        {
            switch (category)
            {
                case Category.Education: return "education.png";
                case Category.Health: return "health.png";
                case Category.Security: return "security.png";
                default: return null;
            }
        }

        /// <summary>The ambulance file: the vehicle on the map and in its card. Other vehicles use their category's file.</summary>
        public const string Ambulance = "ambulance.png";
    }
}
