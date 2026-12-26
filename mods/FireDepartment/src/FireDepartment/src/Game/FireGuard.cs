using FireDepartment.Core;

namespace FireDepartment.Game
{
    /// <summary>The fire stations of the game against the random fires of the mod. The answer of the player is kept in the settings.</summary>
    internal static class FireGuard
    {
        /// <summary>True when the game has its own fire stations in this scene.</summary>
        internal static bool GameStations => StationContent.GameStations;

        /// <summary>The answer of the player. Not asked when the player did not answer or the stored value is unknown.</summary>
        internal static GuardChoice Choice => GuardRules.ChoiceOf(Settings.Current.fireGuard);

        /// <summary>True when the random fires of the mod are paused now.</summary>
        internal static bool FiresPaused => GuardRules.FiresPaused(GameStations, Choice);

        /// <summary>Stores the answer of the player and saves the settings at once.</summary>
        internal static void Choose(GuardChoice choice)
        {
            Settings.Current.fireGuard = GuardRules.NameOf(choice);
            Settings.Save();
        }
    }
}
