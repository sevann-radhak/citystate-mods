using System.IO;
using CityChallenges.Core;
using Xunit;

namespace CityChallenges.Logic.Tests
{
    /// <summary>City Challenges 1.7, step C corrections: the next medal and the gold line of a comeback row. No game types.</summary>
    public class ComebackRowTests
    {
        private const string Pack =
            "{\"version\":1,\"challenges\":[{\"id\":\"lifeback\",\"chapter\":\"comebacks\",\"kind\":\"comeback\",\"metric\":\"abandonedShare\"," +
            "\"op\":\"<=\",\"minPop\":5000,\"history\":false,\"start\":{\"op\":\">=\",\"goal\":8}," +
            "\"end\":2,\"hold\":3,\"bronze\":{},\"silver\":{\"within\":24},\"gold\":{\"within\":12}}]}";

        private static TextTable Texts()
        {
            return TextTable.Parse(File.ReadAllText(Path.Combine(System.AppContext.BaseDirectory, "English.json")));
        }

        private static ChallengeDefinition Def()
        {
            return ChallengeCatalog.Parse(Pack, Metric.Known).Challenges[0];
        }

        [Fact]
        public void In_a_crisis_the_next_medal_is_bronze_so_the_bar_has_its_months()
        {
            var state = new CityState();
            state.ComebackFor("lifeback").Since = 10;
            var row = new ChallengeRow { Id = "lifeback" };
            ViewBuilder.ComebackStatus(row, Def(), state, 12, Texts());
            Assert.Equal(MedalLevel.Bronze, row.NextLevel);
        }

        [Fact]
        public void Without_a_crisis_there_is_no_next_medal_and_no_bar()
        {
            var row = new ChallengeRow { Id = "lifeback", NextLevel = MedalLevel.Bronze, ProgressText = "old" };
            ViewBuilder.ComebackStatus(row, Def(), new CityState(), 40, Texts());
            Assert.Null(row.NextLevel);
            Assert.Equal(string.Empty, row.ProgressText);
        }

        [Fact]
        public void Gold_with_no_crisis_says_all_done_and_never_that_a_faster_comeback_can_raise_it()
        {
            var row = new ChallengeRow { Id = "lifeback", Medal = MedalLevel.Gold };
            var state = new CityState();
            state.ComebackFor("lifeback").Done.Add(new ComebackDone(1, 4) { MedalMonth = 4 });
            ViewBuilder.ComebackStatus(row, Def(), state, 40, Texts());
            Assert.Equal(Texts().Get(TextKeys.StatusGold), row.StatusText);
        }

        [Fact]
        public void Gold_in_a_crisis_has_no_next_medal()
        {
            var state = new CityState();
            state.ComebackFor("lifeback").Since = 10;
            var row = new ChallengeRow { Id = "lifeback", Medal = MedalLevel.Gold };
            ViewBuilder.ComebackStatus(row, Def(), state, 12, Texts());
            Assert.Null(row.NextLevel);
        }
    }
}
