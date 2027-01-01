using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CityChallenges.Core;
using CityChallenges.Logic;
using Xunit;

namespace CityChallenges.Tests
{
    /// <summary>Mayor levels: the table, the points, the notices, the fireworks, the window texts and "What's new".</summary>
    public class LevelTests
    {
        private static string Output(string file)
        {
            return File.ReadAllText(Path.Combine(AppContext.BaseDirectory, file));
        }

        private static LevelTable Table()
        {
            return LevelTable.Parse(Output("levels.json"));
        }

        private static TextTable English()
        {
            return TextTable.Parse(Output("English.json"));
        }

        private static ChallengeCatalog BasePack()
        {
            return ChallengeCatalog.Parse(Output("base.json"), Metric.Known);
        }

        private static CityState State(params (MedalLevel level, bool withHelp)[] medals)
        {
            ChallengeCatalog pack = BasePack();
            var state = new CityState();
            for (int i = 0; i < medals.Length; i++)
            {
                string id = pack.Challenges[i].Id;
                state.Medals[id] = new MedalRecord { ChallengeId = id, Level = medals[i].level, WithHelp = medals[i].withHelp };
            }
            return state;
        }

        private static LevelStatus Status(CityState state)
        {
            return Levels.StatusOf(Table(), BasePack(), state);
        }

        private static LevelStatus Points(int points)
        {
            LevelTable table = Table();
            int level = table.LevelAt(points);
            LevelDefinition next = level < table.Top.Number ? table.Get(level + 1) : null;
            return new LevelStatus { Points = points, Level = level, Next = next, PointsForNext = next == null ? 0 : next.Points };
        }

        // 1. Table.
        [Theory]
        [InlineData(0, 0)]
        [InlineData(1, 1)]
        [InlineData(2, 1)]
        [InlineData(3, 2)]
        [InlineData(5, 2)]
        [InlineData(6, 3)]
        [InlineData(9, 3)]
        [InlineData(10, 4)]
        [InlineData(13, 4)]
        [InlineData(14, 5)]
        [InlineData(18, 5)]
        [InlineData(19, 6)]
        [InlineData(23, 6)]
        [InlineData(24, 7)]
        [InlineData(29, 7)]
        [InlineData(30, 8)]
        [InlineData(72, 8)]
        public void Points_give_the_level(int points, int level)
        {
            Assert.Equal(level, Table().LevelAt(points));
        }

        // 2. Points.
        [Fact]
        public void Points_are_the_medal_levels_and_an_unknown_id_counts_nothing()
        {
            CityState state = State((MedalLevel.Bronze, false), (MedalLevel.Silver, false), (MedalLevel.Gold, false));
            state.Medals["gone"] = new MedalRecord { ChallengeId = "gone", Level = MedalLevel.Gold };

            Assert.Equal(6, Status(state).Points);
        }

        // 3. Errors of the file.
        [Theory]
        [InlineData("[]")]
        [InlineData("{\"format\":\"other\",\"version\":1,\"levels\":[{\"id\":\"a\",\"points\":1,\"yearlyStars\":0}]}")]
        [InlineData("{\"format\":\"city-levels\",\"version\":2,\"levels\":[{\"id\":\"a\",\"points\":1,\"yearlyStars\":0}]}")]
        [InlineData("{\"format\":\"city-levels\",\"version\":1,\"levels\":[]}")]
        [InlineData("{\"format\":\"city-levels\",\"version\":1,\"levels\":[{\"id\":\"\",\"points\":1,\"yearlyStars\":0}]}")]
        [InlineData("{\"format\":\"city-levels\",\"version\":1,\"levels\":[{\"id\":\"a\",\"points\":1,\"yearlyStars\":0},{\"id\":\"a\",\"points\":2,\"yearlyStars\":0}]}")]
        [InlineData("{\"format\":\"city-levels\",\"version\":1,\"levels\":[{\"id\":\"a\",\"points\":2,\"yearlyStars\":0},{\"id\":\"b\",\"points\":2,\"yearlyStars\":0}]}")]
        [InlineData("{\"format\":\"city-levels\",\"version\":1,\"levels\":[{\"id\":\"a\",\"points\":0,\"yearlyStars\":0}]}")]
        [InlineData("{\"format\":\"city-levels\",\"version\":1,\"levels\":[{\"id\":\"a\",\"points\":1,\"yearlyStars\":6}]}")]
        [InlineData("{\"format\":\"city-levels\",\"version\":1,\"levels\":[{\"id\":\"a\",\"points\":1,\"yearlyStars\":-1}]}")]
        public void A_bad_file_is_refused(string json)
        {
            Assert.Throws<FormatException>(() => LevelTable.Parse(json));
        }

        // 4. With help.
        [Fact]
        public void A_level_that_needs_a_medal_with_help_is_marked()
        {
            // 5 clean points and 1 gold with help.
            LevelStatus marked = Status(State((MedalLevel.Gold, false), (MedalLevel.Silver, false), (MedalLevel.Gold, true)));
            // 6 clean points and 1 bronze with help.
            LevelStatus clean = Status(State((MedalLevel.Gold, false), (MedalLevel.Gold, false), (MedalLevel.Bronze, true)));

            Assert.Equal(3, marked.Level);
            Assert.True(marked.WithHelp);
            Assert.Equal(3, clean.Level);
            Assert.False(clean.WithHelp);
        }

        private static NoticePlan Base(int stars = 0, params Notice[] notices)
        {
            return new NoticePlan(notices, stars, 0);
        }

        private static NoticePlan Plan(NoticePlan basePlan, int before, int after, int month = 5,
            bool first = false, bool show = true, bool yearly = true)
        {
            return LevelPlanner.Plan(basePlan, Table(), before, after, first, month, show, yearly);
        }

        // 5. Level up.
        [Theory]
        [InlineData(1, 2)]
        [InlineData(0, 3)]
        public void A_higher_level_gives_one_notice_for_the_last_level(int before, int after)
        {
            Notice notice = Assert.Single(Plan(Base(), before, after).Notices);

            Assert.Equal(NoticeKind.LevelUp, notice.Kind);
            Assert.Equal(after, notice.Count);
        }

        [Fact]
        public void The_level_notice_comes_after_medals_and_chapters_and_before_the_prize()
        {
            var medal = new Notice(NoticeKind.Medal, "a", null, MedalLevel.Gold, 0, 0);
            var chapter = new Notice(NoticeKind.ChapterGold, null, "c", MedalLevel.None, 0, 0);
            var prize = new Notice(NoticeKind.Prize, null, null, MedalLevel.None, 0, 10);

            NoticePlan plan = Plan(new NoticePlan(new[] { medal, chapter, prize }, 5, 10), 1, 2);

            Assert.Equal(new[] { NoticeKind.Medal, NoticeKind.ChapterGold, NoticeKind.LevelUp, NoticeKind.Prize },
                plan.Notices.Select(n => n.Kind));
            Assert.Equal(10, plan.PrizeTotal);
        }

        // 6. First check.
        [Fact]
        public void The_first_check_names_the_level_in_the_history_notice()
        {
            var history = new Notice(NoticeKind.History, null, null, MedalLevel.None, 9, 0);

            NoticePlan plan = Plan(Base(0, history), 0, Table().LevelAt(16), 24, first: true);

            Notice notice = Assert.Single(plan.Notices);
            Assert.Equal(NoticeKind.HistoryLevel, notice.Kind);
            Assert.Equal(9, notice.Count);
            Assert.Equal(5, notice.Number2);
            Assert.Equal(0, plan.FireworksStars);
        }

        [Fact]
        public void The_first_check_without_medals_says_nothing()
        {
            NoticePlan plan = Plan(Base(), 0, 0, 24, first: true);

            Assert.Empty(plan.Notices);
            Assert.Equal(0, plan.FireworksStars);
        }

        // 7. No change (also the update from 1.0).
        [Fact]
        public void The_same_level_gives_no_notice()
        {
            Assert.Empty(Plan(Base(), 5, 5).Notices);
        }

        // 8. Yearly fireworks.
        [Theory]
        [InlineData(0, false)]
        [InlineData(11, false)]
        [InlineData(12, true)]
        [InlineData(13, false)]
        [InlineData(24, true)]
        public void Fireworks_come_at_each_new_year(int month, bool expected)
        {
            NoticePlan plan = Plan(Base(), 2, 2, month);

            Assert.Equal(expected ? 1 : 0, plan.FireworksStars);
            Assert.Equal(expected ? 1 : 0, plan.Notices.Count);
            if (!expected) return;
            Assert.Equal(NoticeKind.Yearly, plan.Notices[0].Kind);
            Assert.Equal(month / 12, plan.Notices[0].Count);
        }

        [Fact]
        public void Level_1_has_no_yearly_fireworks_and_the_option_stops_them()
        {
            Assert.Equal(0, Plan(Base(), 1, 1, 12).FireworksStars);

            NoticePlan off = Plan(Base(), 2, 2, 12, yearly: false);
            Assert.Equal(0, off.FireworksStars);
            Assert.Empty(off.Notices);
        }

        [Fact]
        public void Notices_off_keeps_the_fireworks()
        {
            NoticePlan plan = Plan(Base(), 1, 2, 12, show: false);

            Assert.Empty(plan.Notices);
            Assert.Equal(1, plan.FireworksStars);
        }

        // 9. Stars.
        [Fact]
        public void The_largest_show_of_the_month_wins()
        {
            Assert.Equal(2, Plan(Base(NoticePlanner.GoldStars), 2, 2, 12).FireworksStars);
            Assert.Equal(5, Plan(Base(NoticePlanner.ChapterGoldStars), 2, 2, 12).FireworksStars);
            Assert.Equal(5, Plan(Base(), 7, 8, 5).FireworksStars);
            Assert.Equal(5, Plan(Base(), 7, 8, 12, yearly: false).FireworksStars);
        }

        [Fact]
        public void Without_a_table_the_plan_stays()
        {
            NoticePlan basePlan = Base(2);

            Assert.Same(basePlan, LevelPlanner.Plan(basePlan, null, 0, 0, false, 12, true, true));
        }

        // 10. View.
        [Theory]
        [InlineData(14, 0f)]
        [InlineData(16, 0.4f)]
        [InlineData(30, 1f)]
        public void The_bar_shows_the_way_to_the_next_level(int points, float fraction)
        {
            Assert.Equal(fraction, ViewBuilder.BuildLevel(Table(), Points(points), English()).Fraction, 3);
        }

        [Theory]
        [InlineData(0, "Win a medal to start. Bronze gives 1 point, silver 2, gold 3.")]
        [InlineData(1, "Next: Councillor. New title and yearly fireworks.")]
        [InlineData(3, "Next: Mayor. New title.")]
        [InlineData(10, "Next: Grand Mayor. New title and bigger yearly fireworks.")]
        [InlineData(24, "Next: Legend. New title and bigger yearly fireworks.")]
        [InlineData(30, "You reached the top level. New levels come in later updates.")]
        public void The_next_line_says_what_comes(int points, string line)
        {
            Assert.Equal(line, ViewBuilder.BuildLevel(Table(), Points(points), English()).NextLine);
        }

        [Fact]
        public void Title_and_progress_texts()
        {
            LevelStatus status = Points(16);
            LevelView view = ViewBuilder.BuildLevel(Table(), status, English());
            status.WithHelp = true;
            LevelView helped = ViewBuilder.BuildLevel(Table(), status, English());

            Assert.Equal("Level 5 of 8: Grand Mayor", view.Title);
            Assert.Equal("16 of 19 points", view.Progress);
            Assert.Equal("Level 5 of 8: Grand Mayor (with help)", helped.Title);
            Assert.Equal("No mayor level yet", ViewBuilder.BuildLevel(Table(), Points(0), English()).Title);
            Assert.Equal("34 points", ViewBuilder.BuildLevel(Table(), Points(34), English()).Progress);
        }

        // 11. What's new.
        [Theory]
        [InlineData(true, "", true)]
        [InlineData(true, "1.1", true)]
        [InlineData(true, "1.2", true)]
        [InlineData(true, "1.3", true)]
        [InlineData(true, "1.5", true)]
        [InlineData(true, "1.6", true)]
        [InlineData(true, "1.7", true)]
        [InlineData(true, "1.8", false)]
        [InlineData(false, "", false)]
        public void Whats_new_is_for_players_of_an_older_version(bool guideSeen, string seen, bool due)
        {
            Assert.Equal(due, WhatsNewRule.Due(guideSeen, seen));
        }

        // 12. Word limit: 15 seconds. The guide limit is in GuideTests.
        [Fact]
        public void Whats_new_is_read_in_15_seconds_or_less()
        {
            int words = English().Get(TextKeys.WhatsNew1).Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).Length;

            Assert.True(words <= 37, "What's new has " + words + " words.");
            Assert.Equal(ModInfo.WhatsNewTitle, English().Get(TextKeys.WhatsNewTitle, ModInfo.Version));
        }

        // 13. Titles.
        [Fact]
        public void Every_level_has_an_English_title()
        {
            LevelTable table = Table();
            TextTable english = English();

            for (int number = 1; number <= table.Top.Number; number++)
                Assert.True(english.Has(TextKeys.LevelTitle(table.Get(number).Id)), table.Get(number).Id);
        }
    }
}
