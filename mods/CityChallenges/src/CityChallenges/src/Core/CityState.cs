using System.Collections.Generic;

namespace CityChallenges.Core
{
    /// <summary>One level of a medal: the game month it was reached in, and whether it came from the saved history.</summary>
    public sealed class MedalStep
    {
        public MedalStep(int month, bool fromHistory)
        {
            Month = month;
            FromHistory = fromHistory;
        }

        /// <summary>Game month of the step (TotalMonths).</summary>
        public int Month { get; }

        public bool FromHistory { get; }
    }

    public sealed class MedalRecord
    {
        public string ChallengeId { get; set; }
        public MedalLevel Level { get; set; }
        /// <summary>Game month of the medal (TotalMonths). The month of the best level.</summary>
        public int Month { get; set; }
        public bool WithHelp { get; set; }
        public bool FromHistory { get; set; }

        /// <summary>
        /// The month of each level the challenge reached (the best one and the ones below it). An old save knows only
        /// the best level, so its only step is the best level and its month.
        /// </summary>
        public Dictionary<MedalLevel, MedalStep> Steps { get; } = new Dictionary<MedalLevel, MedalStep>();
    }

    /// <summary>A crisis that ended: the month it started and the first month of the end run (1.7).</summary>
    public sealed class ComebackDone
    {
        public ComebackDone(int from, int to)
        {
            From = from;
            To = to;
        }

        public int From { get; }
        public int To { get; }

        /// <summary>The month the bronze, silver or gold of this run was given (1.7, optional). -1 when not known.</summary>
        public int MedalMonth { get; set; } = -1;
    }

    /// <summary>The crisis state of one comeback challenge (1.7). Since is -1 when there is no crisis.</summary>
    public sealed class ComebackState
    {
        /// <summary>Months in a row the start rule has held, with no crisis.</summary>
        public int Bad { get; set; }

        /// <summary>Game month the crisis started. -1 = no crisis.</summary>
        public int Since { get; set; } = -1;

        /// <summary>Months in a row the end rule has held, in a crisis.</summary>
        public int Good { get; set; }

        /// <summary>Game month the current end run started. -1 = none.</summary>
        public int GoodSince { get; set; } = -1;

        /// <summary>The crises that ended, oldest first.</summary>
        public List<ComebackDone> Done { get; } = new List<ComebackDone>();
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

        /// <summary>The crisis state of each comeback challenge (1.7). An id appears at its first month.</summary>
        public Dictionary<string, ComebackState> Comebacks { get; } = new Dictionary<string, ComebackState>();

        /// <summary>1.7 extra "rebuilt": the plots held by the fire service and the number built again.</summary>
        public RebuiltState Rebuilt { get; } = new RebuiltState();

        /// <summary>Ids (or "comebacks") whose crisis data could not be read on load. Not written to the save.</summary>
        public List<string> Dropped { get; } = new List<string>();

        public ComebackState ComebackFor(string challengeId)
        {
            ComebackState state;
            if (!Comebacks.TryGetValue(challengeId, out state))
            {
                state = new ComebackState();
                Comebacks[challengeId] = state;
            }
            return state;
        }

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
