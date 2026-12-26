using System;
using System.Collections.Generic;
using CityChallenges.Core;

namespace CityChallenges.Logic
{
    /// <summary>What one month did. Ran is false when nothing was counted; Note then says why.</summary>
    public sealed class MonthOutcome
    {
        public MonthOutcome(bool ran, bool firstCheck, IReadOnlyList<MedalAward> awards, string note)
        {
            Ran = ran;
            FirstCheck = firstCheck;
            Awards = awards;
            Note = note;
        }

        /// <summary>True when the live month was counted.</summary>
        public bool Ran { get; }

        /// <summary>True when the saved history was checked in this call (the first check of the city).</summary>
        public bool FirstCheck { get; }

        /// <summary>The new medals of this call, the history ones first.</summary>
        public IReadOnlyList<MedalAward> Awards { get; }

        /// <summary>Why nothing was counted. Null when the month ran.</summary>
        public string Note { get; }
    }

    /// <summary>
    /// The month flow of one city. Pure code: no game types, so the unit tests run the real engine.
    /// The game gives the live sample and a way to read the history. Each month:
    /// 1. If the history is not checked yet: read it once. A failed read stops the month (nothing is counted,
    ///    the next month tries again). Otherwise check it, and remove the medals of challenges that are not from history.
    /// 2. Then count the live month. The history and the live month are one run, so no month is lost between them.
    /// </summary>
    public sealed class CityRun
    {
        private const string LowriseId = "lowrise";

        private readonly CityState _state;

        public CityRun(ChallengeCatalog catalog, CityState state, Action<string> log)
        {
            if (catalog == null) throw new ArgumentNullException("catalog");
            _state = state ?? throw new ArgumentNullException("state");
            Engine = new ChallengeEngine(catalog, state, log);
        }

        public CityState State
        {
            get { return _state; }
        }

        public ChallengeEngine Engine { get; }

        /// <summary>The last live month that was counted. Kept for the window.</summary>
        public CitySample LastSample { get; private set; }

        /// <summary>True when the lowrise challenge already has its gold medal. Then the floor scan is not needed.</summary>
        public bool LowriseHasGold
        {
            get { return _state.LevelOf(LowriseId) == MedalLevel.Gold; }
        }

        /// <summary>
        /// Runs one month.
        /// </summary>
        /// <param name="live">The live sample of this month. Not history.</param>
        /// <param name="readHistory">Reads the saved history. Returns null when the read failed. Called only when the history is not checked yet.</param>
        public MonthOutcome Month(CitySample live, Func<HistoryBuild> readHistory)
        {
            if (live == null) throw new ArgumentNullException("live");
            if (live.IsHistory) throw new ArgumentException("The live month must not be history.", "live");

            var awards = new List<MedalAward>();
            if (_state.Unreadable != null)
                return new MonthOutcome(false, false, awards, "the save of this city could not be read, so nothing is counted");

            bool firstCheck = false;
            if (!_state.HistoryChecked)
            {
                HistoryBuild history = readHistory == null ? null : readHistory();
                if (history == null)
                    return new MonthOutcome(false, false, awards, "the history could not be read; the check runs next month");

                awards.AddRange(Engine.CheckHistoryOnce(history.Samples));
                HistoryFilter.Apply(_state, awards);
                firstCheck = true;
            }

            awards.AddRange(Engine.ProcessMonth(live));
            LastSample = live;
            return new MonthOutcome(true, firstCheck, awards, null);
        }
    }
}
