using System;

namespace CityChallenges.Game
{
    /// <summary>Log lines of the mod, and the protection of the game from errors of the mod.</summary>
    internal static class ModLog
    {
        private static SGCodeMod mod;

        internal static void Begin(SGCodeMod owner) => mod = owner;

        internal static void Info(string text) => mod.Log(text);

        internal static void Warning(string text) => mod.LogWarning(text);

        internal static void Error(string part, Exception error) => mod.LogError(part + ": " + error);

        /// <summary>Runs a step. An error goes to the log and not to the game.</summary>
        internal static bool Try(string part, Action step)
        {
            try
            {
                step();
                return true;
            }
            catch (Exception ex)
            {
                Error(part, ex);
                return false;
            }
        }
    }
}
