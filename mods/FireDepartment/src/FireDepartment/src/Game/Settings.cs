using System;
using FireDepartment.Core;

namespace FireDepartment.Game
{
    /// <summary>Which lines of the fire messages the player wants.</summary>
    public enum MessageMode { All = 0, LossesOnly = 1, None = 2 }

    /// <summary>Options of the player, the same for all cities.</summary>
    [Serializable]
    public sealed class Settings
    {
        public FireFrequency fires = FireFrequency.Dynamic; // a player with a settings file keeps the value of the file
        public bool buildingsBurnDown = true;
        public MessageMode messages = MessageMode.LossesOnly; // new players; a settings file keeps its own value
        public bool fireReport; // the fire report card after a fire: off for new players and for existing ones
        public bool guideSeen;
        public bool trucks = true;
        public bool siren = true;
        public bool fireSounds = true; // pump and water at a fire
        public bool radio = true; // voices of the dispatcher and the crews. Sound only: never times, results or saves
        public int radioVolume = 1; // 0 to 3: 25, 50, 75, 100 %. New players: 50 %
        public RadioCalls radioCalls = RadioCalls.AlarmOnly; // new players; a settings file keeps its own value
        public EffectsQuality effectsQuality = EffectsQuality.Normal; // picture only: never times, results or saves
        public bool explosions = true; // explosions at fires: picture and sound only
        public bool giveWay = true;
        public bool spread = true;
        public bool landValue = true;
        public bool brickStation = true; // new stations get our own building
        public bool parkedTrucks = true; // free trucks stand in the garages of that building
        public string fireGuard = ""; // the answer to the fire stations of the game: a GuardChoice name, empty when not asked
        public int fireGuardFound; // what the game had at that answer: GameFires, 0 before 1.7.2
        public bool publicBuildings = true; // schools, hospitals and police stations can burn: they are damaged, never lost
        public bool landmarkFires = true; // a landmark that another mod protects may burn: it is damaged, never lost. Off: no fire there

        // The version of the last "What's new" card the player has seen. Empty: the version 1.0.0.
        public string seenVersion = "";

        // The note "Other fire stations" has been shown once. It is not shown again, even in a new game session.
        public bool otherSourceSeen;

        private static SGCodeMod mod;

        internal static Settings Current { get; private set; } = new Settings();

        /// <summary>The folder of the mod, with the Vehicles and Images folders. Empty before the mod is loaded.</summary>
        internal static string Folder => mod?.Folder ?? "";

        internal static void Load(SGCodeMod owner)
        {
            mod = owner;
            Current = SGModSettings.Load<Settings>(mod);
        }

        /// <summary>The game does not protect the clicks of a player, so an error here is only written to the log.</summary>
        internal static void Save() => ModLog.Try("Options", () => SGModSettings.Save(mod, Current));
    }
}
