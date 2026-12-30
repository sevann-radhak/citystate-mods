using System.IO;
using CityChallenges.Core;
using Xunit;

namespace CityChallenges.Logic.Tests
{
    /// <summary>City Challenges 1.7, step C: the three states of a comeback card. No game types.</summary>
    public class ComebackStatusTests
    {
        private const string Pack =
            "{\"version\":1,\"challenges\":[{\"id\":\"lifeback\",\"chapter\":\"comebacks\",\"kind\":\"comeback\",\"metric\":\"abandonedShare\"," +
            "\"op\":\"<=\",\"minPop\":5000,\"history\":false,\"start\":{\"op\":\">=\",\"goal\":8}," +
            "\"end\":2,\"hold\":3,\"bronze\":{},\"silver\":{\"within\":24},\"gold\":{\"within\":12}}]}";

        private static TextTable Texts()
        {
            return TextTable.Parse(File.ReadAllText(Path.Combine(System.AppContext.BaseDirectory, "English.json")));
        }

        private static ChallengeRow Row(ChallengeDefinition def)
        {
            return new ChallengeRow { Id = def.Id, ChapterId = def.Chapter, Hidden = false };
        }

        [Fact]
        public void No_crisis_and_no_medal_says_the_challenge_starts_if_a_crisis_comes()
        {
            ChallengeDefinition def = ChallengeCatalog.Parse(Pack, Metric.Known).Challenges[0];
            var row = Row(def);
            ViewBuilder.ComebackStatus(row, def, new CityState(), 40, Texts());
            Assert.Equal(Texts().Get(TextKeys.ComebackNone), row.StatusText);
            Assert.Equal(string.Empty, row.ProgressText);
        }

        [Fact]
        public void A_crisis_shows_its_month_counted_from_the_start()
        {
            ChallengeDefinition def = ChallengeCatalog.Parse(Pack, Metric.Known).Challenges[0];
            var state = new CityState();
            state.ComebackFor("lifeback").Since = 10;
            var row = Row(def);
            ViewBuilder.ComebackStatus(row, def, state, 12, Texts());
            Assert.Equal(Texts().Get(TextKeys.ComebackMonth, 3), row.StatusText);
            Assert.Equal(string.Empty, row.ProgressText);
        }

        [Fact]
        public void A_crisis_with_a_recovery_run_shows_the_count_of_the_hold()
        {
            ChallengeDefinition def = ChallengeCatalog.Parse(Pack, Metric.Known).Challenges[0];
            var state = new CityState();
            ComebackState run = state.ComebackFor("lifeback");
            run.Since = 10;
            run.Good = 1;
            run.GoodSince = 13;
            var row = Row(def);
            ViewBuilder.ComebackStatus(row, def, state, 13, Texts());
            Assert.Equal(Texts().Get(TextKeys.ComebackRecovering, 1, 3), row.ProgressText);
        }

        [Fact]
        public void A_medal_won_with_no_crisis_now_says_it_can_be_raised()
        {
            ChallengeDefinition def = ChallengeCatalog.Parse(Pack, Metric.Known).Challenges[0];
            var state = new CityState();
            state.ComebackFor("lifeback").Done.Add(new ComebackDone(10, 13));
            var row = Row(def);
            ViewBuilder.ComebackStatus(row, def, state, 40, Texts());
            Assert.Equal(Texts().Get(TextKeys.ComebackAgain), row.StatusText);
        }

        [Fact]
        public void A_hidden_comeback_keeps_its_no_data_text()
        {
            ChallengeDefinition def = ChallengeCatalog.Parse(Pack, Metric.Known).Challenges[0];
            var row = Row(def);
            row.Hidden = true;
            row.StatusText = "kept";
            ViewBuilder.ComebackStatus(row, def, new CityState(), 40, Texts());
            Assert.Equal("kept", row.StatusText);
        }
    }
}
