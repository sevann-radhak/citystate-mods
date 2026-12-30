using System.Collections.Generic;
using System.IO;
using System.Linq;
using CityChallenges.Core;
using Xunit;

namespace CityChallenges.Logic.Tests
{
    /// <summary>City Challenges 1.7: at most four news lines in a year. No game types.</summary>
    public class NewsLimitTests
    {
        private static string Output(string name) => File.ReadAllText(Path.Combine(System.AppContext.BaseDirectory, name));

        [Fact]
        public void Five_lines_in_one_year_become_four_and_the_medal_line_goes_out_first()
        {
            var medals = new CityState();
            var record = new MedalRecord { ChallengeId = "jobs", Level = MedalLevel.Bronze, Month = 18 };
            record.Steps[MedalLevel.Bronze] = new MedalStep(18, false);
            medals.Medals[record.ChallengeId] = record;
            medals.ComebackFor("lifeback").Done.Add(new ComebackDone(1, 13) { MedalMonth = 20 });

            WonderCatalog wonders = WonderCatalog.Parse(Output("wonders.json"));
            var paths = new RewardsState { Path = PathIds.Industry, PathMonth = 15 };
            paths.LevelMonths[1] = 14;
            paths.Wonders.Add(new WonderRecord { Id = wonders.Wonders[0].Id, StartMonth = 13 - wonders.Wonders[0].BuildMonths < 0 ? 13 : 13 - wonders.Wonders[0].BuildMonths });

            var texts = TextTable.Parse(Output("English.json"));
            LevelTable levels = LevelTable.Parse(Output("levels.json"));
            string[] Kinds(CityState state) => NewsRules.Build(state, paths, wonders, levels, texts, 100, 13, 24)
                .Select(line => (string)line["kind"]).ToArray();

            var withoutMedal = new CityState();
            withoutMedal.ComebackFor("lifeback").Done.Add(new ComebackDone(1, 13) { MedalMonth = 20 });
            Assert.Equal(4, Kinds(withoutMedal).Length);

            string[] all = Kinds(medals);
            Assert.Equal(4, all.Length);
            Assert.DoesNotContain(NewsRules.KindMedal, all);
        }
    }
}
