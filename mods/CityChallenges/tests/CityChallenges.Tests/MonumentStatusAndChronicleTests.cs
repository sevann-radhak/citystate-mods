using System.Collections.Generic;
using System.IO;
using System.Linq;
using CityChallenges.Core;
using Xunit;

namespace CityChallenges.Logic.Tests
{
    /// <summary>City Challenges 1.7: a building under construction, its chronicle facts and the undated mayor level. Real files.</summary>
    public class MonumentStatusAndChronicleTests
    {
        private static string Output(string name)
        {
            return File.ReadAllText(Path.Combine(System.AppContext.BaseDirectory, name));
        }

        private static TextTable Texts() { return TextTable.Parse(Output("English.json")); }
        private static WonderCatalog Wonders() { return WonderCatalog.Parse(Output("wonders.json")); }
        private static LevelTable Levels() { return LevelTable.Parse(Output("levels.json")); }

        private static RewardsState Factory()
        {
            var rewards = new RewardsState();
            rewards.Wonders.Add(new WonderRecord { Id = "factory", StartMonth = 10 });
            return rewards;
        }

        [Theory]
        [InlineData(12, "building")]
        [InlineData(15, "building")]
        [InlineData(16, "done")]
        public void A_building_with_stages_is_building_until_its_last_month(int now, string expected)
        {
            IDictionary<string, object> row = StatusRules.Rows(Factory(), new CityState(), Wonders(), Levels(), Texts(), "x", true, 0, now)
                .Single(r => (string)r["id"] == "wonder.factory");

            Assert.Equal(expected, row["state"]);
        }

        [Theory]
        [InlineData(111, "building")]
        [InlineData(112, "done")]
        public void The_wonders_have_one_monument_row_each(int now, string pyramid)
        {
            var rewards = new RewardsState();
            rewards.Wonders.Add(new WonderRecord { Id = "lighthouse", StartMonth = 10 });
            rewards.Wonders.Add(new WonderRecord { Id = "pyramid", StartMonth = 100 });

            List<IDictionary<string, object>> rows = StatusRules.Rows(rewards, new CityState(), Wonders(), Levels(), Texts(), "x", true, 0, now)
                .Where(r => ((string)r["id"]).StartsWith("wonder.")).ToList();

            Assert.Equal(new[] { "wonder.lighthouse", "wonder.pyramid" }, rows.Select(r => (string)r["id"]).ToArray());
            Assert.All(rows, r => Assert.Equal("monument", r["kind"]));
            Assert.Equal("done", rows[0]["state"]);
            Assert.Equal(pyramid, rows[1]["state"]);
        }

        [Theory]
        [InlineData(12, new[] { 10 })]
        [InlineData(16, new[] { 16, 10 })]
        public void The_chronicle_shows_the_start_and_then_the_completion(int now, int[] months)
        {
            List<ChronicleEntry> facts = ChronicleRules.Build(Factory(), new CityState(), Wonders(), Levels(), Texts(), now)
                .Where(f => f.Kind == "wonder").ToList();

            Assert.Equal(months, facts.Select(f => f.Month).ToArray());
            Assert.StartsWith("Work started", facts.Last().Text);
            if (months.Length == 2) Assert.StartsWith("Complete", facts.First().Text);
        }

        [Fact]
        public void An_older_city_has_one_undated_fact_for_its_highest_level()
        {
            var rewards = new RewardsState { HighestLevel = 3 };

            ChronicleEntry fact = ChronicleRules.Build(rewards, new CityState(), Wonders(), Levels(), Texts(), 50).Single();

            Assert.Equal("level", fact.Kind);
            Assert.Equal(-1, fact.Month);
            Assert.Contains("3", fact.Text);
        }
    }
}
