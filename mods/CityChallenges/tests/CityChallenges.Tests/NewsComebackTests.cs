using System.Collections.Generic;
using System.IO;
using System.Linq;
using CityChallenges.Core;
using Xunit;

namespace CityChallenges.Logic.Tests
{
    /// <summary>City Challenges 1.7: the comeback line of the city news. No game types.</summary>
    public class NewsComebackTests
    {
        private static TextTable Texts()
        {
            return TextTable.Parse(File.ReadAllText(Path.Combine(System.AppContext.BaseDirectory, "English.json")));
        }

        private static List<IDictionary<string, object>> News(CityState state)
        {
            return NewsRules.Build(state, new RewardsState(), null, null, Texts(), 100, 0, 100);
        }

        [Fact]
        public void A_comeback_gives_one_other_line_of_weight_2_dated_by_its_medal()
        {
            var state = new CityState();
            state.ComebackFor("lifeback").Done.Add(new ComebackDone(1, 13) { MedalMonth = 20 });

            List<IDictionary<string, object>> lines = News(state);

            Assert.Single(lines);
            Assert.Equal("other", lines[0]["kind"]);
            Assert.Equal(2, lines[0]["weight"]);
            Assert.Equal(20, lines[0]["month"]);
            Assert.Contains("after 12 months", (string)lines[0]["text"]);
        }

        [Fact]
        public void The_debt_comeback_gives_no_news_line()
        {
            var state = new CityState();
            state.ComebackFor("debtback").Done.Add(new ComebackDone(1, 13) { MedalMonth = 20 });
            Assert.Empty(News(state));
        }

        [Fact]
        public void A_run_without_a_medal_month_gives_no_line_and_no_error()
        {
            var state = new CityState();
            state.ComebackFor("lifeback").Done.Add(new ComebackDone(1, 13));
            Assert.Empty(News(state));
        }

        [Fact]
        public void Only_the_last_comeback_of_a_year_gives_a_line()
        {
            var state = new CityState();
            state.ComebackFor("lifeback").Done.Add(new ComebackDone(1, 4) { MedalMonth = 14 });
            state.ComebackFor("workback").Done.Add(new ComebackDone(10, 20) { MedalMonth = 20 });

            List<IDictionary<string, object>> lines = News(state);

            Assert.Single(lines);
            Assert.Equal(20, lines[0]["month"]);
            Assert.Contains("after 10 months", (string)lines[0]["text"]);
        }
    }
}
