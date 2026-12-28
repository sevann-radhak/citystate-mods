using System.Linq;
using FireDepartment.Core;

namespace FireDepartment.Game
{
    /// <summary>
    /// What the game has of its own fire service (stations, fires in its code, fire trucks) against the random fires of the
    /// mod. The answer of the player is kept in the settings, with what the game had at that answer.
    /// </summary>
    internal static class FireGuard
    {
        // The game's fire trucks are known only when a station of the game stands in the city: see Look.
        private static bool stationKnown, trucks;

        // What was shown as a question in this session. Not saved: the question comes back in a new session.
        private static GameFires shown;

        /// <summary>True when the game has its own fire stations in this scene.</summary>
        internal static bool GameStations => StationContent.GameStations;

        /// <summary>What the game has now.</summary>
        internal static GameFires Found => GuardRules.Found(GameStations, GameFireCode.Found, trucks);

        // The answer of the player. Not asked when the player did not answer or the stored value is unknown.
        private static GuardChoice Choice => GuardRules.ChoiceOf(Settings.Current.fireGuard);

        // What the player had answered about, with the things of the game at that answer.
        private static GameFires Seen => GuardRules.Seen(Choice, Settings.Current.fireGuardFound);

        /// <summary>The answer that counts now. Not asked when the game got something new.</summary>
        internal static GuardChoice Answer => GuardRules.Answer(Choice, Found, Seen);

        /// <summary>The things of the game that are new for the player: the text of the question.</summary>
        internal static GameFires News => GuardRules.News(Found, Seen);

        /// <summary>True when the random fires of the mod are paused now.</summary>
        internal static bool FiresPaused => !Patches.NumbersRight || GuardRules.FiresPaused(Found, Answer);

        /// <summary>True when the question must open now.</summary>
        internal static bool QuestionDue => GuardRules.QuestionDue(Found, Answer, shown);

        /// <summary>The question was shown: it does not come back in this session for these things.</summary>
        internal static void MarkShown() => shown |= GuardRules.ToStore(Found, stationKnown);

        /// <summary>Stores the answer of the player, with what the game had, and saves the settings at once.</summary>
        internal static void Choose(GuardChoice choice)
        {
            Settings.Current.fireGuard = GuardRules.NameOf(choice);
            Settings.Current.fireGuardFound = (int)GuardRules.ToStore(Found, stationKnown);
            Settings.Save();
        }

        /// <summary>A new scene: nothing is known about the trucks yet. The session's shown things stay.</summary>
        internal static void Reset()
        {
            trucks = stationKnown = false;
        }

        /// <summary>
        /// Looks at the trucks of the game, when a station of the game stands in the city. everyLot: when there is no station
        /// yet, the first fire lot of the city counts (a station of the game that is not built yet).
        /// </summary>
        internal static void Look(bool everyLot)
        {
            if (!GameStations) return;
            LotUnit station = City.Stations.FirstOrDefault(s => s != null);
            if (station == null && everyLot)
            {
                for (int i = 0; i < City.LotCount && station == null; i++)
                {
                    LotUnit lot = City.Lot(i);
                    if (lot?.data != null && lot.serviceType == ServiceType.Fire) station = lot;
                }
            }
            if (station == null) return;
            stationKnown = true;
            trucks = TrafficManager.ServiceVehicleAgentType(station) != byte.MaxValue;
        }
    }
}
