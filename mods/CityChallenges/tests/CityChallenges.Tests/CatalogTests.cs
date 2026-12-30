using System.IO;
using System.Linq;
using CityChallenges.Core;
using Xunit;

namespace CityChallenges.Tests
{
    public class CatalogTests
    {
        private static ChallengeCatalog BasePack()
        {
            string json = File.ReadAllText(Path.Combine(System.AppContext.BaseDirectory, "base.json"));
            return ChallengeCatalog.Parse(json, Metric.Known);
        }

        [Fact]
        public void Base_pack_has_24_valid_challenges_with_no_problems()
        {
            var catalog = BasePack();

            Assert.Empty(catalog.Problems);
            Assert.Equal(36, catalog.Challenges.Count);
            Assert.Equal(36, catalog.Challenges.Select(c => c.Id).Distinct().Count());
        }

        [Fact]
        public void Base_pack_has_12_race_and_20_level_challenges()
        {
            var catalog = BasePack();

            Assert.Equal(12, catalog.Challenges.Count(c => c.Kind == ChallengeKind.Race));
            Assert.Equal(20, catalog.Challenges.Count(c => c.Kind == ChallengeKind.Level));
        }

        [Fact]
        public void Base_pack_has_chapters_of_four_challenges_comebacks_of_five_and_the_water_chapter_of_three()
        {
            var catalog = BasePack();

            var groups = catalog.Challenges.GroupBy(c => c.Chapter).ToList();
            Assert.Equal(9, groups.Count);
            Assert.All(groups.Where(g => g.Key != TransitRules.Chapter && g.Key != "comebacks"), g => Assert.Equal(4, g.Count()));
            Assert.Equal(5, groups.Single(g => g.Key == "comebacks").Count());
            Assert.Equal(3, groups.Single(g => g.Key == TransitRules.Chapter).Count());
        }

        private static void AssertRow(ChallengeCatalog c, string id, string metric, Comparison op, int minPop, int? maxPop,
            double[] goals, int[] holds, int?[] befores)
        {
            ChallengeDefinition d = c.Find(id);
            Assert.NotNull(d);
            Assert.Equal(metric, d.Metric);
            Assert.Equal(op, d.Op);
            Assert.Equal(minPop, d.MinPopulation);
            Assert.Equal(maxPop, d.MaxPopulation);
            Tier[] tiers = { d.Bronze, d.Silver, d.Gold };
            for (int i = 0; i < 3; i++)
            {
                Assert.Equal(goals[i], tiers[i].Goal);
                Assert.Equal(holds[i], tiers[i].Hold);
                Assert.Equal(befores[i], tiers[i].BeforeYear);
            }
        }

        // All 24 rows. Goals and holds are bronze, silver, gold.
        [Fact]
        public void Base_pack_has_the_expected_goal_hold_and_year_for_every_row()
        {
            var c = BasePack();
            const Comparison GE = Comparison.GreaterOrEqual, LE = Comparison.LessOrEqual, GT = Comparison.Greater;
            int? N = null;

            AssertRow(c, "settlers", "population", GE, 0, N, new double[] { 1000, 1000, 1000 }, new[] { 1, 1, 1 }, new int?[] { N, 3, 1 });
            AssertRow(c, "star1", "stars", GE, 0, N, new double[] { 1, 1, 1 }, new[] { 1, 1, 1 }, new int?[] { N, 4, 2 });
            AssertRow(c, "surplus", "cashFlow", GT, 500, N, new double[] { 0, 0, 0 }, new[] { 12, 12, 12 }, new int?[] { N, 6, 3 });
            AssertRow(c, "debtfree", "debt", LE, 2000, N, new double[] { 0, 0, 0 }, new[] { 1, 1, 1 }, new int?[] { N, 20, 8 });
            AssertRow(c, "star2", "stars", GE, 0, N, new double[] { 2, 2, 2 }, new[] { 1, 1, 1 }, new int?[] { N, 15, 6 });
            AssertRow(c, "star3", "stars", GE, 0, N, new double[] { 3, 3, 3 }, new[] { 1, 1, 1 }, new int?[] { N, 80, 25 });
            AssertRow(c, "star4", "stars", GE, 0, N, new double[] { 4, 4, 4 }, new[] { 1, 1, 1 }, new int?[] { N, 140, 40 });
            AssertRow(c, "star5", "stars", GE, 0, N, new double[] { 5, 5, 5 }, new[] { 1, 1, 1 }, new int?[] { N, 200, 60 });
            AssertRow(c, "health", "health", GE, 5000, N, new double[] { 75, 75, 75 }, new[] { 12, 12, 12 }, new int?[] { N, 12, 5 });
            AssertRow(c, "education", "education", GE, 10000, N, new double[] { 70, 70, 70 }, new[] { 12, 12, 12 }, new int?[] { N, 20, 10 });
            AssertRow(c, "jobs", "unemployment", LE, 10000, N, new double[] { 5, 5, 5 }, new[] { 12, 36, 60 }, new int?[] { N, N, N });
            AssertRow(c, "qol", "qualityOfLife", GE, 20000, N, new double[] { 75, 80, 85 }, new[] { 12, 12, 12 }, new int?[] { N, N, N });
            AssertRow(c, "air", "cleanAir", GE, 20000, N, new double[] { 85, 90, 95 }, new[] { 12, 12, 12 }, new int?[] { N, N, N });
            AssertRow(c, "park", "bestParkScore", GE, 2000, N, new double[] { 60, 75, 90 }, new[] { 1, 12, 12 }, new int?[] { N, N, N });
            AssertRow(c, "cars", "carShare", LE, 20000, N, new double[] { 50, 40, 25 }, new[] { 12, 12, 12 }, new int?[] { N, N, N });
            AssertRow(c, "traffic", "trafficFlow", GE, 50000, N, new double[] { 50, 65, 80 }, new[] { 12, 12, 12 }, new int?[] { N, N, N });
            AssertRow(c, "income", "gdpRank", LE, 5000, N, new double[] { 75, 40, 10 }, new[] { 12, 12, 12 }, new int?[] { N, N, N });
            AssertRow(c, "hdi", "hdiRank", LE, 5000, N, new double[] { 75, 40, 10 }, new[] { 12, 12, 12 }, new int?[] { N, N, N });
            AssertRow(c, "middle", "middleUpperShare", GE, 20000, N, new double[] { 40, 40, 40 }, new[] { 12, 12, 12 }, new int?[] { N, 60, 20 });
            AssertRow(c, "treasury", "reserves", GE, 5000, N, new double[] { 1000000, 1000000, 1000000 }, new[] { 1, 1, 1 }, new int?[] { N, 60, 25 });
            AssertRow(c, "smalllife", "qualityOfLife", GE, 3000, 15000, new double[] { 75, 80, 85 }, new[] { 12, 12, 12 }, new int?[] { N, N, N });
            AssertRow(c, "smallrich", "gdpPerCapita", GE, 3000, 15000, new double[] { 12000, 18000, 30000 }, new[] { 12, 12, 12 }, new int?[] { N, N, N });
            AssertRow(c, "lowrise", "population", GE, 0, N, new double[] { 10000, 25000, 50000 }, new[] { 12, 12, 12 }, new int?[] { N, N, N });
            AssertRow(c, "taxes", "residentialTaxMax", LE, 5000, N, new double[] { 12, 10, 8 }, new[] { 12, 12, 12 }, new int?[] { N, N, N });

            Assert.Equal(Comparison.LessOrEqual, c.Find("lowrise").Also.Op);
            Assert.Equal("maxFloors", c.Find("lowrise").Also.Metric);
            Assert.Equal(6, c.Find("lowrise").Also.Goal);
            Assert.Equal("cashFlow", c.Find("taxes").Also.Metric);
        }

        [Fact]
        public void Unknown_metric_skips_only_that_challenge()
        {
            string json = "{\"challenges\":[" +
                "{\"id\":\"ok\",\"chapter\":\"c\",\"kind\":\"level\",\"metric\":\"cash\",\"op\":\">=\",\"bronze\":{\"goal\":1},\"silver\":{\"goal\":2},\"gold\":{\"goal\":3}}," +
                "{\"id\":\"bad\",\"chapter\":\"c\",\"kind\":\"level\",\"metric\":\"noSuchMetric\",\"op\":\">=\",\"bronze\":{\"goal\":1},\"silver\":{\"goal\":2},\"gold\":{\"goal\":3}}]}";

            var catalog = ChallengeCatalog.Parse(json, new[] { "cash" });

            Assert.Single(catalog.Challenges);
            Assert.Equal("ok", catalog.Challenges[0].Id);
            Assert.Contains(catalog.Problems, p => p.Contains("bad") && p.Contains("noSuchMetric"));
        }

        [Fact]
        public void Race_without_year_limit_is_skipped()
        {
            string json = "{\"challenges\":[{\"id\":\"r\",\"chapter\":\"c\",\"kind\":\"race\",\"metric\":\"cash\",\"op\":\">=\"," +
                "\"bronze\":{\"goal\":1},\"silver\":{\"goal\":1},\"gold\":{\"goal\":1,\"before\":5}}]}";

            var catalog = ChallengeCatalog.Parse(json, new[] { "cash" });

            Assert.Empty(catalog.Challenges);
            Assert.Single(catalog.Problems);
        }

        [Fact]
        public void Level_with_year_limit_is_skipped()
        {
            string json = "{\"challenges\":[{\"id\":\"l\",\"chapter\":\"c\",\"kind\":\"level\",\"metric\":\"cash\",\"op\":\">=\"," +
                "\"bronze\":{\"goal\":1,\"before\":5},\"silver\":{\"goal\":2},\"gold\":{\"goal\":3}}]}";

            Assert.Empty(ChallengeCatalog.Parse(json, new[] { "cash" }).Challenges);
        }

        [Fact]
        public void Ladder_that_gets_easier_is_skipped()
        {
            string json = "{\"challenges\":[{\"id\":\"l\",\"chapter\":\"c\",\"kind\":\"level\",\"metric\":\"cash\",\"op\":\">=\"," +
                "\"bronze\":{\"goal\":5},\"silver\":{\"goal\":4},\"gold\":{\"goal\":6}}]}";

            var catalog = ChallengeCatalog.Parse(json, new[] { "cash" });

            Assert.Empty(catalog.Challenges);
            Assert.Contains(catalog.Problems, p => p.Contains("easier"));
        }

        [Fact]
        public void Ladder_that_does_not_get_harder_is_skipped()
        {
            string json = "{\"challenges\":[{\"id\":\"l\",\"chapter\":\"c\",\"kind\":\"level\",\"metric\":\"cash\",\"op\":\"<=\"," +
                "\"bronze\":{\"goal\":5},\"silver\":{\"goal\":5},\"gold\":{\"goal\":3}}]}";

            Assert.Empty(ChallengeCatalog.Parse(json, new[] { "cash" }).Challenges);
        }

        [Fact]
        public void Duplicate_id_keeps_the_first_only()
        {
            string one = "{\"id\":\"d\",\"chapter\":\"c\",\"kind\":\"level\",\"metric\":\"cash\",\"op\":\">=\",\"bronze\":{\"goal\":1},\"silver\":{\"goal\":2},\"gold\":{\"goal\":3}}";
            var catalog = ChallengeCatalog.Parse("{\"challenges\":[" + one + "," + one + "]}", new[] { "cash" });

            Assert.Single(catalog.Challenges);
            Assert.Single(catalog.Problems);
        }

        [Fact]
        public void Broken_pack_gives_no_challenges_and_a_problem()
        {
            var catalog = ChallengeCatalog.Parse("{\"challenges\": [", new[] { "cash" });

            Assert.Empty(catalog.Challenges);
            Assert.Single(catalog.Problems);
        }

        [Fact]
        public void Pack_without_a_challenges_list_gives_a_problem()
        {
            var catalog = ChallengeCatalog.Parse("{\"pack\":\"x\"}", new[] { "cash" });

            Assert.Empty(catalog.Challenges);
            Assert.Single(catalog.Problems);
        }
    }
}
