using System;
using System.Collections.Generic;
using System.Linq;
using CityChallenges.Core;

namespace CityChallenges.Logic
{
    public enum NoticeKind
    {
        Medal,
        MedalWithHelp,
        ChapterGold,
        History,
        Prize,
        LevelUp,
        HistoryLevel,
        Yearly,
        ChoosePath,
        Festival,
        WonderReady,
        WonderDone,
        WonderGone,
        LandmarkClosed
    }

    /// <summary>One text to show. The game fills the text from its keys with these values.</summary>
    public sealed class Notice
    {
        public Notice(NoticeKind kind, string challengeId, string chapterId, MedalLevel level, int count, double amount, int number2 = 0,
            string wonderId = null)
        {
            Kind = kind;
            ChallengeId = challengeId;
            ChapterId = chapterId;
            Level = level;
            Count = count;
            Amount = amount;
            Number2 = number2;
            WonderId = wonderId;
        }

        public NoticeKind Kind { get; private set; }

        /// <summary>Set for Medal and MedalWithHelp.</summary>
        public string ChallengeId { get; private set; }

        /// <summary>Set for ChapterGold.</summary>
        public string ChapterId { get; private set; }

        /// <summary>Set for Medal and MedalWithHelp.</summary>
        public MedalLevel Level { get; private set; }

        /// <summary>
        /// History and HistoryLevel: the number of medals held in the first check (distinct challenges).
        /// LevelUp: the level number. Yearly: the city year.
        /// </summary>
        public int Count { get; private set; }

        /// <summary>Set for Prize: the total paid in this month.</summary>
        public double Amount { get; private set; }

        /// <summary>Set for HistoryLevel: the level number.</summary>
        public int Number2 { get; private set; }

        /// <summary>Set for WonderReady, WonderDone and WonderGone: the id of the wonder.</summary>
        public string WonderId { get; private set; }
    }

    /// <summary>What the game does for one month: the notices in order, one fireworks size and the prize paid.</summary>
    public sealed class NoticePlan
    {
        public NoticePlan(IReadOnlyList<Notice> notices, int fireworksStars, double prizeTotal)
        {
            Notices = notices;
            FireworksStars = fireworksStars;
            PrizeTotal = prizeTotal;
        }

        public IReadOnlyList<Notice> Notices { get; private set; }

        /// <summary>0 for no fireworks, otherwise 1 to 5. At most one fireworks call per month.</summary>
        public int FireworksStars { get; private set; }

        /// <summary>The cash to pay now. 0 when the prize is off, or no live medal without help was won.</summary>
        public double PrizeTotal { get; private set; }
    }

    /// <summary>
    /// The decisions for notices, fireworks and the cash prize after one month. Pure code: no game types.
    /// </summary>
    public static class NoticePlanner
    {
        /// <summary>Fireworks size for a gold medal.</summary>
        public const int GoldStars = 2;

        /// <summary>Fireworks size when a chapter becomes all gold. It replaces the gold size in the same month.</summary>
        public const int ChapterGoldStars = 5;

        /// <summary>The cash prize of one medal: 1, 2 or 3 times the automatic loan amount (bronze, silver, gold).</summary>
        public static double PrizeAmount(MedalLevel level, double autoLoanAmount)
        {
            if (level == MedalLevel.None || autoLoanAmount <= 0) return 0;
            return (int)level * autoLoanAmount;
        }

        /// <summary>
        /// The number of medals held: one per distinct challenge, however many levels the challenge gained.
        /// A challenge with a bronze, a silver and a gold award counts once.
        /// </summary>
        public static int DistinctMedalCount(IEnumerable<MedalAward> awards)
        {
            if (awards == null) throw new ArgumentNullException("awards");
            return awards.Where(a => a.Level != MedalLevel.None).Select(a => a.ChallengeId).Distinct().Count();
        }

        /// <summary>
        /// Plans one month.
        /// On the first check (the history of an old city) there is one grouped notice with the number of medals.
        /// No fireworks and no prize then. Otherwise each medal gets a notice, a gold medal gets fireworks, and a chapter
        /// that becomes all gold gets its own notice and the big fireworks.
        /// </summary>
        /// <param name="catalog">The challenge pack: gives the chapter order and the chapter of each challenge.</param>
        /// <param name="awards">The new medals of this month.</param>
        /// <param name="firstCheck">True for the first check of the city.</param>
        /// <param name="chaptersDoneBefore">Chapters that were all gold before this month.</param>
        /// <param name="chaptersDoneAfter">Chapters that are all gold after this month.</param>
        /// <param name="showNotices">False hides every notice. Fireworks and the prize still happen.</param>
        /// <param name="prizeOn">True when the cash prize option is on.</param>
        /// <param name="autoLoanAmount">The automatic loan amount of the game now.</param>
        public static NoticePlan Plan(ChallengeCatalog catalog, IReadOnlyList<MedalAward> awards, bool firstCheck,
            IEnumerable<string> chaptersDoneBefore, IEnumerable<string> chaptersDoneAfter,
            bool showNotices, bool prizeOn, double autoLoanAmount)
        {
            if (catalog == null) throw new ArgumentNullException("catalog");
            if (awards == null) throw new ArgumentNullException("awards");

            var notices = new List<Notice>();

            if (firstCheck)
            {
                int held = DistinctMedalCount(awards);
                if (showNotices && held > 0)
                    notices.Add(new Notice(NoticeKind.History, null, null, MedalLevel.None, held, 0));
                return new NoticePlan(notices, 0, 0);
            }

            int stars = 0;
            double prize = 0;
            foreach (MedalAward award in awards)
            {
                if (award.Level == MedalLevel.None) continue;

                if (showNotices)
                {
                    NoticeKind kind = award.WithHelp ? NoticeKind.MedalWithHelp : NoticeKind.Medal;
                    notices.Add(new Notice(kind, award.ChallengeId, null, award.Level, 0, 0));
                }
                if (award.Level == MedalLevel.Gold) stars = Math.Max(stars, GoldStars);
                // A city that used cheats gets no cash prize: its awards with help count for medals and notices only.
                if (prizeOn && !award.FromHistory && !award.WithHelp) prize += PrizeAmount(award.Level, autoLoanAmount);
            }

            var before = new HashSet<string>(chaptersDoneBefore ?? Enumerable.Empty<string>());
            var after = new HashSet<string>(chaptersDoneAfter ?? Enumerable.Empty<string>());
            foreach (string chapter in catalog.Challenges.Select(c => c.Chapter).Distinct())
            {
                if (!after.Contains(chapter) || before.Contains(chapter)) continue;
                if (showNotices) notices.Add(new Notice(NoticeKind.ChapterGold, null, chapter, MedalLevel.None, 0, 0));
                stars = ChapterGoldStars;
            }

            if (prize > 0 && showNotices)
                notices.Add(new Notice(NoticeKind.Prize, null, null, MedalLevel.None, 0, prize));

            return new NoticePlan(notices, stars, prize);
        }
    }
}
