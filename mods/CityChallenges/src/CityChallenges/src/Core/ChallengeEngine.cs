using System;
using System.Collections.Generic;

namespace CityChallenges.Core
{
    public sealed class MedalAward
    {
        public MedalAward(string challengeId, MedalLevel level, int month, bool withHelp, bool fromHistory)
        {
            ChallengeId = challengeId;
            Level = level;
            Month = month;
            WithHelp = withHelp;
            FromHistory = fromHistory;
        }

        public string ChallengeId { get; private set; }
        public MedalLevel Level { get; private set; }
        public int Month { get; private set; }
        public bool WithHelp { get; private set; }
        public bool FromHistory { get; private set; }
    }

    /// <summary>For the UI: how far a tier is.</summary>
    public sealed class ChallengeProgress
    {
        public ChallengeProgress(int counter, int hold)
        {
            Counter = counter;
            Hold = hold;
        }

        public int Counter { get; private set; }
        public int Hold { get; private set; }

        /// <summary>Months still needed. 0 when the hold is complete.</summary>
        public int MonthsLeft
        {
            get { return Math.Max(0, Hold - Counter); }
        }
    }

    /// <summary>
    /// The rules. Feed it one sample per month (ProcessMonth), or the saved history once
    /// (CheckHistoryOnce). It returns the new medals; the game shows them and pays any prize.
    /// Each month is counted once. A gap in the months breaks every "in a row" count.
    /// </summary>
    public sealed class ChallengeEngine
    {
        private readonly ChallengeCatalog _catalog;
        private readonly CityState _state;
        private readonly Action<string> _log;
        private readonly HashSet<string> _hidden = new HashSet<string>();
        private bool _refusedLogged;

        public ChallengeEngine(ChallengeCatalog catalog, CityState state, Action<string> log)
        {
            _catalog = catalog ?? throw new ArgumentNullException("catalog");
            _state = state ?? throw new ArgumentNullException("state");
            _log = log ?? (line => { });
        }

        /// <summary>Challenges hidden for this session because a live metric had no value.</summary>
        public IEnumerable<string> HiddenIds
        {
            get { return _hidden; }
        }

        public bool IsHidden(string challengeId)
        {
            return _hidden.Contains(challengeId);
        }

        /// <summary>
        /// One live month. Call it once per month, after the game has updated its data.
        /// A month that was already counted is ignored.
        /// </summary>
        public List<MedalAward> ProcessMonth(CitySample sample)
        {
            if (sample == null) throw new ArgumentNullException("sample");
            if (sample.IsHistory) throw new ArgumentException("History months go through CheckHistoryOnce.", "sample");

            var awards = new List<MedalAward>();
            if (Refused()) return awards;
            Advance(sample, awards);
            return awards;
        }

        /// <summary>
        /// Runs the saved history once, in month order. The whole list is checked before
        /// anything changes. Later calls do nothing.
        /// Months where a metric is missing break the count and do not hide anything.
        /// </summary>
        public List<MedalAward> CheckHistoryOnce(IReadOnlyList<CitySample> history)
        {
            var awards = new List<MedalAward>();
            if (_state.HistoryChecked) return awards;
            if (history == null) throw new ArgumentNullException("history");
            if (Refused()) return awards;

            int previous = -1;
            foreach (CitySample sample in history)
            {
                if (sample == null) throw new ArgumentException("History contains a null month.", "history");
                if (!sample.IsHistory) throw new ArgumentException("Every history month must be marked IsHistory.", "history");
                if (sample.TotalMonths <= previous) throw new ArgumentException("History must be in increasing month order.", "history");
                previous = sample.TotalMonths;
            }

            foreach (CitySample sample in history) Advance(sample, awards);

            _state.HistoryChecked = true;
            return awards;
        }

        /// <summary>True when every challenge of the chapter has a gold medal.</summary>
        public bool IsChapterAllGold(string chapter)
        {
            return IsChapterAllGold(chapter, def => true);
        }

        /// <summary>
        /// 1.7: only the challenges that are shown count. Without Fire Department the "rebuilt" challenge is not shown,
        /// so it cannot block the all-gold of its chapter.
        /// </summary>
        public bool IsChapterAllGold(string chapter, Func<ChallengeDefinition, bool> shown)
        {
            bool any = false;
            foreach (ChallengeDefinition def in _catalog.Challenges)
            {
                if (def.Chapter != chapter || !shown(def)) continue;
                any = true;
                if (_state.LevelOf(def.Id) != MedalLevel.Gold) return false;
            }
            return any;
        }

        /// <summary>Counter and hold of one tier, for the UI.</summary>
        public ChallengeProgress Progress(string challengeId, MedalLevel level)
        {
            ChallengeDefinition def = RequireDefinition(challengeId);
            if (def.Kind == ChallengeKind.Comeback)
            {
                ComebackState state;
                int months = _state.Comebacks.TryGetValue(challengeId, out state) ? (state.Since >= 0 ? state.Good : state.Bad) : 0;
                return new ChallengeProgress(months, def.Comeback.Hold);
            }
            return new ChallengeProgress(CounterOf(challengeId, level), def.TierFor(level).Hold);
        }

        /// <summary>
        /// True when a tier with a year limit can no longer be won. It assumes the goal holds
        /// from now on: the earliest medal month is totalMonths + max(1, hold - counter) - 1.
        /// Tiers without a year limit are never out of reach.
        /// </summary>
        public bool IsOutOfReach(string challengeId, MedalLevel level, int totalMonths)
        {
            ChallengeDefinition def = RequireDefinition(challengeId);
            if (def.Kind == ChallengeKind.Comeback) return ComebackOutOfReach(def, level, totalMonths);
            Tier tier = def.TierFor(level);
            if (!tier.BeforeYear.HasValue) return false;

            // If this month is already counted, the next chance is the month after it.
            int nextCounted = totalMonths <= _state.LastMonth ? totalMonths + 1 : totalMonths;
            int remaining = Math.Max(1, tier.Hold - CounterOf(challengeId, level));
            int earliestMedalMonth = nextCounted + remaining - 1;
            return earliestMedalMonth >= tier.BeforeYear.Value * 12;
        }

        /// <summary>True when the save could not be read: nothing is counted.</summary>
        private bool Refused()
        {
            if (_state.Unreadable == null) return false;
            if (!_refusedLogged)
            {
                _refusedLogged = true;
                _log("City Challenges: the save of this city could not be read; no medals are counted.");
            }
            return true;
        }

        private void Advance(CitySample sample, List<MedalAward> awards)
        {
            if (sample.TotalMonths <= _state.LastMonth)
            {
                if (!sample.IsHistory)
                    _log("City Challenges: month " + sample.TotalMonths + " was already counted; ignored.");
                return;
            }

            if (_state.LastMonth >= 0 && sample.TotalMonths > _state.LastMonth + 1)
            {
                // Months were missed: "in a row" cannot cross the gap.
                foreach (int[] counters in _state.Counters.Values) Array.Clear(counters, 0, counters.Length);

                // 1.7: a gap breaks the comeback runs too. A crisis stays.
                foreach (ComebackState comeback in _state.Comebacks.Values)
                {
                    comeback.Bad = 0;
                    comeback.Good = 0;
                }
            }

            foreach (ChallengeDefinition def in _catalog.Challenges)
            {
                if (sample.IsHistory && !def.History) continue;
                if (_hidden.Contains(def.Id)) continue;
                MedalAward award = def.Kind == ChallengeKind.Comeback ? EvaluateComeback(def, sample) : Evaluate(def, sample);
                if (award != null) awards.Add(award);
            }

            _state.LastMonth = sample.TotalMonths;
        }

        private MedalAward Evaluate(ChallengeDefinition def, CitySample sample)
        {
            // A transit metric without a value (no City Transit, or no count yet) does not count this month: the hold is
            // neither moved nor reset, and nothing is hidden.
            if (Metric.SkipsMonth(def.Metric) && !sample.Values.ContainsKey(def.Metric)) return null;

            // Not worked out yet after a load: as if this month were not there, for this challenge only.
            if (sample.IsNotReady(def.Metric) || (def.Also != null && sample.IsNotReady(def.Also.Metric))) return null;

            double value;
            if (!TryRead(def.Metric, sample, out value)) return Missing(def, sample, def.Metric);

            bool alsoHolds = true;
            if (def.Also != null)
            {
                double alsoValue;
                if (!TryRead(def.Also.Metric, sample, out alsoValue)) return Missing(def, sample, def.Also.Metric);
                alsoHolds = def.Also.Holds(alsoValue);
            }

            int[] counters = _state.CountersFor(def.Id);

            // Population. A maximum must hold in every month of the hold; a minimum only in the medal month.
            bool inRange = sample.Population >= def.MinPopulation;
            if (def.MaxPopulation.HasValue)
            {
                inRange = inRange && sample.Population <= def.MaxPopulation.Value;
                if (!inRange)
                {
                    Array.Clear(counters, 0, counters.Length);
                    return null;
                }
            }

            // Hold counters move every month, even when the minimum population is not yet reached.
            for (int i = 0; i < 3; i++)
            {
                Tier tier = def.TierFor((MedalLevel)(i + 1));
                bool met = alsoHolds && Operators.Holds(def.Op, value, tier.Goal);
                counters[i] = met ? counters[i] + 1 : 0;
            }

            if (!inRange) return null;

            MedalLevel earned = MedalLevel.None;
            for (int i = 2; i >= 0; i--)
            {
                Tier tier = def.TierFor((MedalLevel)(i + 1));
                if (counters[i] >= tier.Hold && YearAllows(tier, sample.TotalMonths))
                {
                    earned = (MedalLevel)(i + 1);
                    break;
                }
            }
            if (earned == MedalLevel.None) return null;

            return Award(def, earned, sample);
        }

        /// <summary>
        /// Gives a medal of this level when it is higher than the one kept. The steps below it are kept.
        /// Returns null when the medal is not higher.
        /// </summary>
        private MedalAward Award(ChallengeDefinition def, MedalLevel earned, CitySample sample)
        {
            MedalRecord current;
            bool had = _state.Medals.TryGetValue(def.Id, out current);
            if (had && current.Level >= earned) return null;

            var record = new MedalRecord
            {
                ChallengeId = def.Id,
                Level = earned,
                Month = sample.TotalMonths,
                WithHelp = sample.WithHelp,
                FromHistory = sample.IsHistory
            };
            if (had)
            {
                foreach (KeyValuePair<MedalLevel, MedalStep> step in current.Steps) record.Steps[step.Key] = step.Value;
            }
            record.Steps[earned] = new MedalStep(sample.TotalMonths, sample.IsHistory);
            _state.Medals[def.Id] = record;
            return new MedalAward(def.Id, earned, sample.TotalMonths, sample.WithHelp, sample.IsHistory);
        }

        /// <summary>
        /// A comeback (1.7). No crisis: the start rule, and the population minimum, count up; Hold months in a row start a
        /// crisis. In a crisis: the challenge's own rule counts up; Hold months in a row end it, and the medal depends on the
        /// months from the start of the crisis to the start of the end run. A missing value moves nothing and hides nothing.
        /// </summary>
        private MedalAward EvaluateComeback(ChallengeDefinition def, CitySample sample)
        {
            ComebackRule rule = def.Comeback;
            double value;
            if (!TryRead(def.Metric, sample, out value)) return null;

            ComebackState state = _state.ComebackFor(def.Id);
            int month = sample.TotalMonths;

            if (state.Since < 0)
            {
                bool startHolds = sample.Population >= def.MinPopulation && Operators.Holds(rule.StartOp, value, rule.StartGoal);
                if (startHolds && rule.StartAlso != null)
                {
                    double alsoValue;
                    if (!TryRead(rule.StartAlso.Metric, sample, out alsoValue)) return null;
                    startHolds = rule.StartAlso.Holds(alsoValue);
                }

                state.Bad = startHolds ? state.Bad + 1 : 0;
                if (state.Bad >= rule.Hold)
                {
                    state.Since = month - rule.Hold + 1;
                    state.Good = 0;
                    state.GoodSince = -1;
                    state.Bad = 0;
                }
                return null;
            }

            if (Operators.Holds(def.Op, value, rule.EndGoal))
            {
                state.Good++;
                if (state.Good == 1) state.GoodSince = month;
            }
            else
            {
                state.Good = 0;
            }
            if (state.Good < rule.Hold) return null;

            int length = state.GoodSince - state.Since;
            MedalLevel earned = MedalLevel.Bronze;
            if (rule.SilverWithin.HasValue && length <= rule.SilverWithin.Value) earned = MedalLevel.Silver;
            if (rule.GoldWithin.HasValue && length <= rule.GoldWithin.Value) earned = MedalLevel.Gold;

            state.Done.Add(new ComebackDone(state.Since, state.GoodSince) { MedalMonth = sample.TotalMonths });
            state.Since = -1;
            state.Good = 0;
            state.GoodSince = -1;
            state.Bad = 0;
            return Award(def, earned, sample);
        }

        /// <summary>
        /// A comeback medal of this crisis is out of reach when its month limit has passed: the end run would start too late.
        /// Bronze has no limit.
        /// </summary>
        private bool ComebackOutOfReach(ChallengeDefinition def, MedalLevel level, int totalMonths)
        {
            ComebackRule rule = def.Comeback;
            int? within = null;
            if (level == MedalLevel.Silver) within = rule.SilverWithin;
            else if (level == MedalLevel.Gold) within = rule.GoldWithin;

            ComebackState state;
            if (!within.HasValue || !_state.Comebacks.TryGetValue(def.Id, out state) || state.Since < 0) return false;
            int endMonth = state.Good > 0 ? state.GoodSince : totalMonths + 1;
            return endMonth - state.Since > within.Value;
        }

        private MedalAward Missing(ChallengeDefinition def, CitySample sample, string metric)
        {
            // A missing value breaks the count in live and in history.
            Array.Clear(_state.CountersFor(def.Id), 0, 3);
            if (!sample.IsHistory && _hidden.Add(def.Id))
            {
                _log("City Challenges: '" + def.Id + "' is hidden, no value for metric '" + metric + "'.");
            }
            return null;
        }

        private ChallengeDefinition RequireDefinition(string challengeId)
        {
            ChallengeDefinition def = _catalog.Find(challengeId);
            if (def == null) throw new ArgumentException("Unknown challenge '" + challengeId + "'.", "challengeId");
            return def;
        }

        private int CounterOf(string challengeId, MedalLevel level)
        {
            if (level == MedalLevel.None) throw new ArgumentOutOfRangeException("level");
            int[] counters;
            return _state.Counters.TryGetValue(challengeId, out counters) ? counters[(int)level - 1] : 0;
        }

        private static bool TryRead(string metric, CitySample sample, out double value)
        {
            if (!sample.Values.TryGetValue(metric, out value) || double.IsNaN(value)) return false;

            // A rank is 1 or more. 0 or less means "not ranked yet", not "best rank".
            if ((metric == Metric.GdpRank || metric == Metric.HdiRank) && value < 1) return false;
            return true;
        }

        private static bool YearAllows(Tier tier, int totalMonths)
        {
            return !tier.BeforeYear.HasValue || totalMonths < tier.BeforeYear.Value * 12;
        }
    }
}
