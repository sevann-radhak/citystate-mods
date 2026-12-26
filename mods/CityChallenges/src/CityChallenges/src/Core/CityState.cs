using System.Collections.Generic;

namespace CityChallenges.Core
{
    public sealed class MedalRecord
    {
        public string ChallengeId { get; set; }
        public MedalLevel Level { get; set; }
        /// <summary>Game month of the medal (TotalMonths).</summary>
        public int Month { get; set; }
        public bool WithHelp { get; set; }
        public bool FromHistory { get; set; }
    }

    /// <summary>
    /// Everything the mod keeps for one city. Medals and counters keep ids that are not in
    /// the current pack, so a medal is never lost when the pack changes.
    /// </summary>
    public sealed class CityState
    {
        public const int MaxFollowed = 3;

        public bool HistoryChecked { get; set; }

        /// <summary>Last game month counted (TotalMonths). -1 = none yet.</summary>
        public int LastMonth { get; set; } = -1;

        /// <summary>Raw text of a save that was refused on read. Null when the save was read.</summary>
        public string Unreadable { get; set; }

        public Dictionary<string, MedalRecord> Medals { get; } = new Dictionary<string, MedalRecord>();

        /// <summary>Consecutive months per tier, index 0 = bronze, 1 = silver, 2 = gold.</summary>
        public Dictionary<string, int[]> Counters { get; } = new Dictionary<string, int[]>();

        public List<string> Followed { get; } = new List<string>();

        public int[] CountersFor(string challengeId)
        {
            int[] counters;
            if (!Counters.TryGetValue(challengeId, out counters))
            {
                counters = new int[3];
                Counters[challengeId] = counters;
            }
            return counters;
        }

        public MedalLevel LevelOf(string challengeId)
        {
            MedalRecord record;
            return Medals.TryGetValue(challengeId, out record) ? record.Level : MedalLevel.None;
        }

        /// <summary>Returns false when three challenges are already followed.</summary>
        public bool Follow(string challengeId)
        {
            if (Followed.Contains(challengeId)) return true;
            if (Followed.Count >= MaxFollowed) return false;
            Followed.Add(challengeId);
            return true;
        }

        public void Unfollow(string challengeId)
        {
            Followed.Remove(challengeId);
        }
    }
}
