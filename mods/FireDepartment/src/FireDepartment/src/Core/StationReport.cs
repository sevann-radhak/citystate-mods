using System;

namespace FireDepartment.Core
{
    /// <summary>The log lines for fire stations that were late or that stay police stations after a load. They say why, for the next report of a player.</summary>
    public static class StationReport
    {
        /// <summary>The reason when no step has failed: the load of this city did not pass through the mod.</summary>
        public const string NotAsked = "the game loaded this city without asking this mod";

        /// <summary>One line for an error inside another line: no line breaks, and not longer than needed.</summary>
        public static string Short(Exception error)
        {
            const int most = 200;
            string text = (error.GetType().Name + ": " + error.Message).Replace('\r', ' ').Replace('\n', ' ').TrimEnd('.', ' ');
            return text.Length <= most ? text : text.Substring(0, most);
        }

        /// <summary>The warning for stations that stay police stations. reason: null or empty when it is not known.</summary>
        public static string Stay(int count, string reason)
        {
            return "Fire stations of this save that stay police stations: " + count + ". Reason: "
                + (string.IsNullOrEmpty(reason) ? NotAsked : reason)
                + ". They are not lost: the save still knows them. Load the city again. If it does not help, restart the game.";
        }

        /// <summary>The line when a later try of the same load worked.</summary>
        public static string ReadyLate(string reason)
        {
            return "The fire stations were not ready at the start of the scene, a second try before the city loaded worked. First try: "
                + (string.IsNullOrEmpty(reason) ? "no reason known" : reason) + ".";
        }
    }
}
