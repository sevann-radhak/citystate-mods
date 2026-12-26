namespace CityChallenges.Game
{
    /// <summary>Saves the options of the mod with the game's settings file. Each change is saved at once.</summary>
    internal static class OptionsFile
    {
        private static SGCodeMod owner;

        /// <summary>Called once, at load, with the mod that owns the settings file.</summary>
        internal static void Begin(SGCodeMod mod)
        {
            owner = mod;
        }

        /// <summary>Writes the options. An error goes to the log: the game does not protect a click of the player.</summary>
        internal static void Save()
        {
            ModLog.Try("Options", () => SGModSettings.Save(owner, CityChallengesMod.Settings));
        }
    }
}
