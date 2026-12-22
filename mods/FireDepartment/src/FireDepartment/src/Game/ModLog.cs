using System;
using System.Collections.Generic;

namespace FireDepartment.Game
{
    /// <summary>Log lines of the mod, and the protection of the game from errors of the mod.</summary>
    internal static class ModLog
    {
        private static readonly HashSet<string> Written = new HashSet<string>();
        private static SGCodeMod mod;

        internal static void Begin(SGCodeMod owner) => mod = owner;

        internal static void Info(string text) => mod.Log(text);

        internal static void Warning(string text) => mod.LogWarning(text);

        /// <summary>Writes the same error of a part one time per launch, because a part can fail in each frame.</summary>
        internal static void Error(string part, Exception error)
        {
            if (Written.Add(part + error.GetType().Name)) mod.LogError(part + ": " + error);
        }

        /// <summary>
        /// Runs a step. An error goes to the log and not to the game. A member that a game update removed is an error here
        /// too, because the step is a method of its own.
        /// </summary>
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
