using System.Collections.Generic;
using System.Linq;
using CityChallenges.Core;
using CityChallenges.Logic;
using Xunit;

namespace CityChallenges.Tests
{
    /// <summary>Notices, fireworks and the cash prize after one month. The rules of NoticePlanner.</summary>
    public class NoticePlannerTests
    {
        private const double Loan = 20000;

        // Two chapters: "one" has a and b, "two" has x. Every tier needs one month.
        private static ChallengeCatalog Pack()
        {
            return Fixtures.Catalog(Def("a", "one"), Def("b", "one"), Def("x", "two"));
        }

        private static string Def(string id, string chapter)
        {
            return "{\"id\":\"" + id + "\",\"chapter\":\"" + chapter + "\",\"kind\":\"level\",\"metric\":\"value\",\"op\":\">=\"," +
                "\"bronze\":{\"goal\":75,\"hold\":1},\"silver\":{\"goal\":80,\"hold\":1},\"gold\":{\"goal\":85,\"hold\":1}}";
        }

        private static MedalAward Award(string id, MedalLevel level, bool withHelp = false, bool fromHistory = false)
        {
            return new MedalAward(id, level, 60, withHelp, fromHistory);
        }

        private static NoticePlan Plan(IReadOnlyList<MedalAward> awards, bool firstCheck = false,
            string[] before = null, string[] after = null, bool show = true, bool prize = false)
        {
            return NoticePlanner.Plan(Pack(), awards, firstCheck, before ?? new string[0], after ?? new string[0],
                show, prize, Loan);
        }

        [Fact]
        public void PrizeAmount_is_level_times_the_loan_and_zero_for_no_medal()
        {
            Assert.Equal(20000, NoticePlanner.PrizeAmount(MedalLevel.Bronze, Loan));
            Assert.Equal(40000, NoticePlanner.PrizeAmount(MedalLevel.Silver, Loan));
            Assert.Equal(60000, NoticePlanner.PrizeAmount(MedalLevel.Gold, Loan));
            Assert.Equal(0, NoticePlanner.PrizeAmount(MedalLevel.None, Loan));
            Assert.Equal(0, NoticePlanner.PrizeAmount(MedalLevel.Gold, 0));
        }

        [Fact]
        public void First_check_gives_one_grouped_notice_with_the_count_and_nothing_else()
        {
            var awards = new List<MedalAward> { Award("a", MedalLevel.Gold, fromHistory: true), Award("b", MedalLevel.Bronze, fromHistory: true) };

            NoticePlan plan = Plan(awards, firstCheck: true, after: new[] { "one" }, prize: true);

            Assert.Single(plan.Notices);
            Assert.Equal(NoticeKind.History, plan.Notices[0].Kind);
            Assert.Equal(2, plan.Notices[0].Count);
            Assert.Equal(0, plan.FireworksStars);
            Assert.Equal(0, plan.PrizeTotal);
        }

        [Fact]
        public void First_check_counts_distinct_challenges_not_levels()
        {
            // "a" gained bronze, silver and gold in the history: one medal held. "b" has bronze: a second one.
            var awards = new List<MedalAward>
            {
                Award("a", MedalLevel.Bronze, fromHistory: true),
                Award("a", MedalLevel.Silver, fromHistory: true),
                Award("a", MedalLevel.Gold, fromHistory: true),
                Award("b", MedalLevel.Bronze, fromHistory: true)
            };

            NoticePlan plan = Plan(awards, firstCheck: true);

            Assert.Single(plan.Notices);
            Assert.Equal(NoticeKind.History, plan.Notices[0].Kind);
            Assert.Equal(2, plan.Notices[0].Count);
        }

        [Fact]
        public void DistinctMedalCount_ignores_awards_without_a_level()
        {
            var awards = new List<MedalAward> { Award("a", MedalLevel.Gold), Award("b", MedalLevel.None) };

            Assert.Equal(1, NoticePlanner.DistinctMedalCount(awards));
        }

        [Fact]
        public void First_check_with_no_medal_gives_no_notice()
        {
            NoticePlan plan = Plan(new List<MedalAward>(), firstCheck: true);

            Assert.Empty(plan.Notices);
        }

        [Fact]
        public void First_check_with_a_live_medal_in_the_same_call_is_grouped_and_pays_no_prize()
        {
            var awards = new List<MedalAward> { Award("a", MedalLevel.Gold, fromHistory: true), Award("b", MedalLevel.Silver) };

            NoticePlan plan = Plan(awards, firstCheck: true, prize: true);

            Assert.Single(plan.Notices);
            Assert.Equal(2, plan.Notices[0].Count);
            Assert.Equal(0, plan.PrizeTotal);
            Assert.Equal(0, plan.FireworksStars);
        }

        [Fact]
        public void Bronze_and_silver_give_a_notice_and_no_fireworks()
        {
            var awards = new List<MedalAward> { Award("a", MedalLevel.Bronze), Award("b", MedalLevel.Silver) };

            NoticePlan plan = Plan(awards);

            Assert.Equal(2, plan.Notices.Count);
            Assert.All(plan.Notices, n => Assert.Equal(NoticeKind.Medal, n.Kind));
            Assert.Equal(MedalLevel.Bronze, plan.Notices[0].Level);
            Assert.Equal(MedalLevel.Silver, plan.Notices[1].Level);
            Assert.Equal(0, plan.FireworksStars);
        }

        [Fact]
        public void Gold_gives_a_notice_and_two_star_fireworks()
        {
            NoticePlan plan = Plan(new List<MedalAward> { Award("a", MedalLevel.Gold) });

            Assert.Single(plan.Notices);
            Assert.Equal(NoticeKind.Medal, plan.Notices[0].Kind);
            Assert.Equal(2, plan.FireworksStars);
        }

        [Fact]
        public void A_medal_with_help_uses_the_with_help_notice()
        {
            NoticePlan plan = Plan(new List<MedalAward> { Award("a", MedalLevel.Bronze, withHelp: true) });

            Assert.Equal(NoticeKind.MedalWithHelp, plan.Notices[0].Kind);
        }

        [Fact]
        public void Several_golds_in_one_month_make_one_fireworks_call()
        {
            var awards = new List<MedalAward> { Award("a", MedalLevel.Gold), Award("x", MedalLevel.Gold) };

            NoticePlan plan = Plan(awards);

            Assert.Equal(2, plan.Notices.Count);
            Assert.Equal(2, plan.FireworksStars);
        }

        [Fact]
        public void A_chapter_that_becomes_all_gold_gives_its_notice_and_five_star_fireworks()
        {
            var awards = new List<MedalAward> { Award("a", MedalLevel.Gold), Award("b", MedalLevel.Gold) };

            NoticePlan plan = Plan(awards, before: new string[0], after: new[] { "one" });

            Assert.Equal(3, plan.Notices.Count);
            Assert.Equal(NoticeKind.ChapterGold, plan.Notices[2].Kind);
            Assert.Equal("one", plan.Notices[2].ChapterId);
            Assert.Equal(5, plan.FireworksStars);
        }

        [Fact]
        public void A_chapter_already_all_gold_before_gives_no_chapter_notice_and_only_gold_fireworks()
        {
            NoticePlan plan = Plan(new List<MedalAward> { Award("x", MedalLevel.Gold) },
                before: new[] { "one" }, after: new[] { "one", "two" });

            Assert.Equal(2, plan.Notices.Count);
            Assert.Equal(NoticeKind.Medal, plan.Notices[0].Kind);
            Assert.Equal(NoticeKind.ChapterGold, plan.Notices[1].Kind);
            Assert.Equal("two", plan.Notices[1].ChapterId);
            Assert.Equal(5, plan.FireworksStars);
        }

        [Fact]
        public void Without_a_new_chapter_gold_the_gold_size_stays_two()
        {
            NoticePlan plan = Plan(new List<MedalAward> { Award("a", MedalLevel.Gold) },
                before: new[] { "one" }, after: new[] { "one" });

            Assert.Equal(2, plan.FireworksStars);
            Assert.DoesNotContain(plan.Notices, n => n.Kind == NoticeKind.ChapterGold);
        }

        [Fact]
        public void Hiding_notices_keeps_the_fireworks_and_the_prize()
        {
            var awards = new List<MedalAward> { Award("a", MedalLevel.Gold) };

            NoticePlan plan = Plan(awards, before: new string[0], after: new[] { "one" }, show: false, prize: true);

            Assert.Empty(plan.Notices);
            Assert.Equal(5, plan.FireworksStars);
            Assert.Equal(60000, plan.PrizeTotal);
        }

        [Fact]
        public void Prize_is_off_by_default_and_pays_nothing()
        {
            NoticePlan plan = Plan(new List<MedalAward> { Award("a", MedalLevel.Gold) }, prize: false);

            Assert.Equal(0, plan.PrizeTotal);
            Assert.DoesNotContain(plan.Notices, n => n.Kind == NoticeKind.Prize);
        }

        [Fact]
        public void Prize_adds_one_amount_per_live_medal_and_one_prize_notice()
        {
            var awards = new List<MedalAward> { Award("a", MedalLevel.Bronze), Award("b", MedalLevel.Silver), Award("x", MedalLevel.Gold) };

            NoticePlan plan = Plan(awards, prize: true);

            Assert.Equal(120000, plan.PrizeTotal); // 1 + 2 + 3 times 20,000
            Assert.Equal(1, plan.Notices.Count(n => n.Kind == NoticeKind.Prize));
            Assert.Equal(120000, plan.Notices.Single(n => n.Kind == NoticeKind.Prize).Amount);
        }

        [Fact]
        public void One_bronze_pays_one_loan_and_the_chapter_notice_adds_nothing()
        {
            NoticePlan plan = Plan(new List<MedalAward> { Award("a", MedalLevel.Bronze) },
                before: new string[0], after: new string[0], prize: true);

            Assert.Equal(20000, plan.PrizeTotal);
        }

        [Fact]
        public void Medals_from_history_in_a_later_call_pay_no_prize()
        {
            NoticePlan plan = Plan(new List<MedalAward> { Award("a", MedalLevel.Gold, fromHistory: true) }, prize: true);

            Assert.Equal(0, plan.PrizeTotal);
        }

        [Fact]
        public void A_cheated_city_gets_no_cash_prize_for_an_award_with_help()
        {
            NoticePlan plan = Plan(new List<MedalAward> { Award("a", MedalLevel.Gold, withHelp: true) }, prize: true);

            Assert.Equal(0, plan.PrizeTotal);
            Assert.DoesNotContain(plan.Notices, n => n.Kind == NoticeKind.Prize);
        }

        [Fact]
        public void A_cheated_city_keeps_its_notices_and_fireworks_without_the_prize()
        {
            NoticePlan plan = Plan(new List<MedalAward> { Award("a", MedalLevel.Gold, withHelp: true) }, prize: true);

            Assert.Equal(NoticeKind.MedalWithHelp, plan.Notices[0].Kind);
            Assert.Equal(NoticePlanner.GoldStars, plan.FireworksStars);
        }

        [Fact]
        public void Awards_without_help_still_pay_in_a_month_with_an_award_with_help()
        {
            var awards = new List<MedalAward> { Award("a", MedalLevel.Bronze, withHelp: true), Award("b", MedalLevel.Silver) };

            NoticePlan plan = Plan(awards, prize: true);

            Assert.Equal(40000, plan.PrizeTotal); // the silver only: 2 times 20,000
            Assert.Equal(40000, plan.Notices.Single(n => n.Kind == NoticeKind.Prize).Amount);
            Assert.Equal(1, plan.Notices.Count(n => n.Kind == NoticeKind.MedalWithHelp));
        }

        [Fact]
        public void No_awards_gives_an_empty_plan()
        {
            NoticePlan plan = Plan(new List<MedalAward>(), prize: true);

            Assert.Empty(plan.Notices);
            Assert.Equal(0, plan.FireworksStars);
            Assert.Equal(0, plan.PrizeTotal);
        }

        [Fact]
        public void Fireworks_is_always_one_of_zero_two_or_five()
        {
            var awards = new List<MedalAward> { Award("a", MedalLevel.Gold), Award("x", MedalLevel.Gold), Award("b", MedalLevel.Silver) };

            NoticePlan plan = Plan(awards, before: new string[0], after: new[] { "two" });

            Assert.Contains(plan.FireworksStars, new[] { 0, 2, 5 });
            Assert.Equal(5, plan.FireworksStars);
        }

        [Fact]
        public void Null_catalog_is_refused()
        {
            Assert.Throws<System.ArgumentNullException>(() =>
                NoticePlanner.Plan(null, new List<MedalAward>(), false, null, null, true, false, Loan));
        }
    }
}
