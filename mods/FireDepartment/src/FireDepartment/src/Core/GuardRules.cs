namespace FireDepartment.Core
{
    /// <summary>The player's answer to the question of the fire stations of the game.</summary>
    public enum GuardChoice { NotAsked, KeepPaused, UseModFires }

    /// <summary>What the game has of its own fire service. The numbers are stored in the settings: never change them.</summary>
    [System.Flags]
    public enum GameFires { None = 0, Stations = 1, Code = 2, Trucks = 4 }

    /// <summary>
    /// Fire stations of the game and the random fires of the mod. When the game has its own fire service, the random fires
    /// of the mod would be a second source of fires, so they stay paused until the player chooses to use them. The player is
    /// asked again when the game gets something new: fire stations, fires in its code or fire trucks.
    /// </summary>
    public static class GuardRules
    {
        /// <summary>
        /// True when the fire stations do not come from this mod and at least one style of the fire family has no mod mark.
        /// A family whose styles all have a mark belongs to another mod: it is not the game's own fire service.
        /// </summary>
        public static bool GameStations(bool official, bool hasUnmarkedStyle) => official && hasUnmarkedStyle;

        /// <summary>The things of the game that were found now.</summary>
        public static GameFires Found(bool stations, bool code, bool trucks) =>
            (stations ? GameFires.Stations : GameFires.None)
            | (code ? GameFires.Code : GameFires.None)
            | (trucks ? GameFires.Trucks : GameFires.None);

        /// <summary>
        /// The things of the game that the player has answered about. Before 1.7.2 an answer was about the stations only, and
        /// it is stored as 0: then the answer counts for the stations. Not asked: nothing.
        /// </summary>
        public static GameFires Seen(GuardChoice choice, int stored)
        {
            if (choice == GuardChoice.NotAsked) return GameFires.None;
            if (stored == 0) return GameFires.Stations;
            return (GameFires)(stored & 7);
        }

        /// <summary>The things that are there and were not answered yet.</summary>
        public static GameFires News(GameFires found, GameFires seen) => found & ~seen;

        /// <summary>The answer that counts now: a new thing of the game asks the question again.</summary>
        public static GuardChoice Answer(GuardChoice choice, GameFires found, GameFires seen) =>
            News(found, seen) != GameFires.None ? GuardChoice.NotAsked : choice;

        /// <summary>True when the random fires of the mod are paused: the game has its own fires and the player does not use ours.</summary>
        public static bool FiresPaused(GameFires found, GuardChoice answer) => found != GameFires.None && answer != GuardChoice.UseModFires;

        /// <summary>True when the question must open now: it is not answered, and something new was not shown in this session.</summary>
        public static bool QuestionDue(GameFires found, GuardChoice answer, GameFires shown) =>
            answer == GuardChoice.NotAsked && News(found, shown) != GameFires.None;

        /// <summary>
        /// What is stored with an answer. The game tells its vehicle type only for a station that stands in the city. A player
        /// who answers in a city without a station would get a second question after building one: so the trucks count as
        /// answered when no station was known.
        /// </summary>
        public static GameFires ToStore(GameFires found, bool stationKnown) => stationKnown ? found : found | GameFires.Trucks;

        /// <summary>True when the new things of the game are about the fire stations: the text of the question depends on it.</summary>
        public static bool AboutStations(GameFires news) => (news & GameFires.Stations) != 0;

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
