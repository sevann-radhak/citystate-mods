using System;
using CityChallenges.Core;

namespace CityChallenges.Logic
{
    /// <summary>What blocks a path choice. None means the player may choose it now.</summary>
    public enum ChoiceBlock
    {
        None,

        /// <summary>The mayor level is below 3, or the id is not a path.</summary>
        Locked,

        /// <summary>This is the path the city already has.</summary>
        Current,

        /// <summary>The city changed its path less than 60 months ago. See MonthsLeft.</summary>
        Waiting
    }

    /// <summary>
    /// The rules of the city paths (P1 to P6 and the "fits your city" mark). Pure code: no game types.
    /// Percentages are whole numbers, as the texts show them.
    /// </summary>
    public static class PathsRules
    {
        /// <summary>P1: the mayor level that unlocks the paths.</summary>
        public const int UnlockLevel = 3;

        /// <summary>P3: city months after the last choice before the path can be changed.</summary>
        public const int ChangeMonths = 60;

        /// <summary>P6: all money benefits of one month together, as a share of the tax income.</summary>
        public const int LimitPercent = 3;

        /// <summary>P8: the festival adds this many days of the daily base growth.</summary>
        public const int FestivalDays = 30;

        /// <summary>P1: a path can be chosen when the mayor level is 3 or more.</summary>
        public static bool Unlocked(int level)
        {
            return level >= UnlockLevel;
        }

        /// <summary>
        /// P4: the step of the benefit. 0 below level 3, 1 at levels 3 and 4, 2 at levels 5 and 6, 3 at levels 7 and 8.
        /// </summary>
        public static int StepOf(int level)
        {
            if (level < UnlockLevel) return 0;
            if (level <= 4) return 1;
            if (level <= 6) return 2;
            return 3;
        }

        /// <summary>
        /// P4: the share of the path's base that is paid each month. Industry, commerce and middle class: 2, 4, 6 %.
        /// Education and traffic: 3, 6, 9 %. Zero for step 0 and for an unknown path.
        /// </summary>
        public static int PathPercent(string path, int step)
        {
            if (step < 1 || step > 3) return 0;
            int index = step - 1;
            switch (path)
            {
                case PathIds.Industry:
                case PathIds.Commerce:
                case PathIds.Middle:
                    return new[] { 2, 4, 6 }[index];
                case PathIds.Education:
                case PathIds.Traffic:
                    return new[] { 3, 6, 9 }[index];
                default:
                    return 0;
            }
        }

        /// <summary>P5: the share of the debt interest that comes back: 10 % at steps 1, 20 % at step 2, 25 % at step 3.</summary>
        public static int InterestPercent(int step)
        {
            switch (step)
            {
                case 1: return 10;
                case 2: return 20;
                case 3: return 25;
                default: return 0;
            }
        }

        /// <summary>
        /// P3: why a choice is not allowed now, and how many months are left when it is "Waiting".
        /// The first choice is free at any time once the level allows it. Choosing the current path changes nothing.
        /// </summary>
        public static ChoiceBlock Check(RewardsState state, int level, int totalMonths, string path, out int monthsLeft)
        {
            monthsLeft = 0;
            if (state == null) throw new ArgumentNullException("state");
            if (!PathIds.IsKnown(path) || !Unlocked(level)) return ChoiceBlock.Locked;
            if (state.Path == path) return ChoiceBlock.Current;
            if (state.Path == null) return ChoiceBlock.None;

            int left = state.PathMonth + ChangeMonths - totalMonths;
            if (left > 0)
            {
                monthsLeft = left;
                return ChoiceBlock.Waiting;
            }
            return ChoiceBlock.None;
        }

        /// <summary>
        /// Stores a confirmed choice. The last path amount belonged to the old path, so it is zero until the new one pays.
        /// The caller checks the choice first (<see cref="Check"/>).
        /// </summary>
        public static void Choose(RewardsState state, string path, int totalMonths)
        {
            if (state == null) throw new ArgumentNullException("state");
            // 1.7: a city from 1.6 has its path in Path and PathMonth only. Its first choice is written before the new one.
            if (state.PathMonths.Count == 0 && state.Path != null && state.PathMonth >= 0)
            {
                state.PathMonths.Add(new PathChoice { Path = state.Path, Month = state.PathMonth });
            }
            state.Path = path;
            state.PathMonth = totalMonths;
            state.AskedPath = true;
            state.LastPath = 0;
            state.PathMonths.Add(new PathChoice { Path = path, Month = totalMonths });
        }

        /// <summary>
        /// Raises the highest mayor level of the city. Each new level gets the month it was reached in (LevelMonths).
        /// A month below 0 gives no month: then the levels are kept without one (the levels a city had at its first load).
        /// A level that is not higher than the saved one changes nothing.
        /// </summary>
        public static void RaiseLevel(RewardsState state, int level, int totalMonths)
        {
            if (state == null) throw new ArgumentNullException("state");
            if (level <= state.HighestLevel) return;
            if (totalMonths >= 0)
            {
                for (int number = Math.Max(1, state.HighestLevel + 1); number <= level; number++)
                    state.LevelMonths[number] = totalMonths;
            }
            state.HighestLevel = level;
        }

        /// <summary>
        /// The mayor level for the benefits and the choice: the higher of the file and the medals (P12).
        /// A medal level below 0 means it is not known: then the file's level counts.
        /// </summary>
        public static int EffectiveLevel(RewardsState state, int medalLevel)
        {
            if (state == null) throw new ArgumentNullException("state");
            return Math.Max(state.HighestLevel, medalLevel);
        }

        /// <summary>
        /// "Fits your city": the path with most medal points in its challenges. A tie for the most gives no mark,
        /// and so does no point at all. <paramref name="pointsOf"/> gives the points of one challenge (0 when none).
        /// </summary>
        public static string BestFit(Func<string, int> pointsOf)
        {
            if (pointsOf == null) throw new ArgumentNullException("pointsOf");

            string best = null;
            int bestPoints = 0;
            bool tie = false;
            foreach (string path in PathIds.All)
            {
                int points = 0;
                foreach (string id in PathIds.ChallengesOf(path)) points += Math.Max(0, pointsOf(id));

                if (points > bestPoints)
                {
                    best = path;
                    bestPoints = points;
                    tie = false;
                }
                else if (points == bestPoints && points > 0)
                {
                    tie = true;
                }
            }
            return tie ? null : best;
        }

        /// <summary>Medal points of one challenge: bronze 1, silver 2, gold 3, none 0 (the same as the mayor levels).</summary>
        public static int PointsOf(CityState state, string challengeId)
        {
            if (state == null) return 0;
            MedalRecord record;
            if (!state.Medals.TryGetValue(challengeId, out record)) return 0;
            return (int)record.Level;
        }
    }
}
