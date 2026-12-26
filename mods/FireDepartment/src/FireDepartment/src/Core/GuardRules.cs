namespace FireDepartment.Core
{
    /// <summary>The player's answer to the question of the fire stations of the game.</summary>
    public enum GuardChoice { NotAsked, KeepPaused, UseModFires }

    /// <summary>
    /// Fire stations of the game and the random fires of the mod. When the game has its own fire stations, the random fires
    /// of the mod would be a second source of fires, so they stay paused until the player chooses to use them.
    /// </summary>
    public static class GuardRules
    {
        /// <summary>
        /// True when the fire stations do not come from this mod and at least one style of the fire family has no mod mark.
        /// A family whose styles all have a mark belongs to another mod: it is not the game's own fire service.
        /// </summary>
        public static bool GameStations(bool official, bool hasUnmarkedStyle) => official && hasUnmarkedStyle;

        /// <summary>True when the random fires of the mod are paused: the game has its own fire stations and the player does not use ours.</summary>
        public static bool FiresPaused(bool gameStations, GuardChoice choice) => gameStations && choice != GuardChoice.UseModFires;

        /// <summary>The choice of the stored setting. An unknown or empty value counts as not asked.</summary>
        public static GuardChoice ChoiceOf(string stored)
        {
            switch (stored)
            {
                case "KeepPaused": return GuardChoice.KeepPaused;
                case "UseModFires": return GuardChoice.UseModFires;
                default: return GuardChoice.NotAsked;
            }
        }

        /// <summary>The text of a choice in the stored setting.</summary>
        public static string NameOf(GuardChoice choice) => choice.ToString();
    }
}
