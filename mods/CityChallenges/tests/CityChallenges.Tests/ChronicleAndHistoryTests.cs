using System.Collections.Generic;
using System.IO;
using System.Linq;
using CityChallenges.Core;
using Xunit;

namespace CityChallenges.Logic.Tests
{
    /// <summary>City Challenges 1.7, steps E and F: payment history, the save of it, status, year figures and chronicle. No game types.</summary>
    public class ChronicleAndHistoryTests
    {
        private static TextTable Texts()
        {
            return TextTable.Parse(File.ReadAllText(Path.Combine(System.AppContext.BaseDirectory, "English.json")));
        }

        private static MedalRecord Medal(string id, MedalLevel level, int month, bool fromHistory = false)
        {
            return new MedalRecord { ChallengeId = id, Level = level, Month = month, FromHistory = fromHistory };
        }

        [Fact]
        public void Payment_history_keeps_36_months_and_drops_the_oldest()
        {
            var state = new RewardsState();
            for (int month = 0; month < 40; month++) PaymentHistory.Record(state, month, 1, 2);

            Assert.Equal(36, state.Payments.Count);
            Assert.Equal(4, state.Payments.First().Month);
            Assert.Equal(39, state.Payments.Last().Month);
        }

        [Fact]
        public void Payment_history_replaces_a_month_that_is_recorded_twice()
        {
            var state = new RewardsState();
            PaymentHistory.Record(state, 7, 1, 0);
            PaymentHistory.Record(state, 7, 5, 3);

            Assert.Single(state.Payments);
            Assert.Equal(5, state.Payments[0].Path);
            Assert.Equal(3, state.Payments[0].Monuments);
        }

        [Fact]
        public void Save_round_trips_payments_and_path_choices()
        {
            var state = new RewardsState();
            PaymentHistory.Record(state, 10, 4.5, 1.25);
            state.Path = PathIds.Commerce;
            state.PathMonths.Add(new PathChoice { Path = PathIds.Commerce, Month = 3 });

            RewardsState back;
            string error;
            Assert.True(RewardsSave.TryRead(RewardsSave.Write(state), out back, out error), error);

            Assert.Single(back.Payments);
            Assert.Equal(10, back.Payments[0].Month);
            Assert.Equal(4.5, back.Payments[0].Path);
            Assert.Equal(1.25, back.Payments[0].Monuments);
            Assert.Single(back.PathMonths);
            Assert.Equal(PathIds.Commerce, back.PathMonths[0].Path);
            Assert.Equal(3, back.PathMonths[0].Month);
        }

        [Fact]
        public void Save_without_the_new_blocks_writes_none_and_loads_empty()
        {
            var plain = new RewardsState { Path = PathIds.Commerce };
            string text = RewardsSave.Write(plain);
            Assert.DoesNotContain("payments", text);
            Assert.DoesNotContain("pathMonths", text);

            RewardsState back;
            string error;
            Assert.True(RewardsSave.TryRead(text, out back, out error), error);
            Assert.Empty(back.Payments);
            Assert.Empty(back.PathMonths);
        }

        [Fact]
        public void A_wrong_payments_block_is_left_out_and_the_rest_loads()
        {
            const string text = "{\"format\":\"city-rewards\",\"version\":3,\"highestLevel\":2,\"payments\":\"bad\"}";

            RewardsState back;
            string error;
            Assert.True(RewardsSave.TryRead(text, out back, out error), error);
            Assert.Equal(2, back.HighestLevel);
            Assert.Empty(back.Payments);
        }

        [Fact]
        public void Year_gives_money_rows_only_when_all_12_months_are_recorded()
        {
            var rewards = new RewardsState();
            var medals = new CityState();
            for (int month = 12; month < 24; month++) PaymentHistory.Record(rewards, month, 10, 2);

            List<IDictionary<string, object>> rows = YearRules.Rows(rewards, medals, Texts(), 12, 23).ToList();

            Assert.Equal(3, rows.Count);
            Assert.Equal("path-money", rows[0]["id"]);
            Assert.Equal("money", rows[0]["unit"]);
            Assert.Equal(120f, (float)rows[0]["value"]);
            Assert.Equal(24f, (float)rows[1]["value"]);
            Assert.Equal("medals", rows[2]["id"]);
        }

        [Fact]
        public void Year_with_one_month_missing_has_no_money_rows()
        {
            var rewards = new RewardsState();
            for (int month = 12; month < 23; month++) PaymentHistory.Record(rewards, month, 10, 2);

            List<IDictionary<string, object>> rows = YearRules.Rows(rewards, new CityState(), Texts(), 12, 23).ToList();

            Assert.Single(rows);
            Assert.Equal("medals", rows[0]["id"]);
        }

        [Fact]
        public void Year_with_no_money_gives_no_money_rows_only_the_medal_row()
        {
            var rewards = new RewardsState();
            for (int month = 0; month < 12; month++) PaymentHistory.Record(rewards, month, 0, 0);

            List<IDictionary<string, object>> rows = YearRules.Rows(rewards, new CityState(), Texts(), 0, 11).ToList();

            Assert.Single(rows);
            Assert.Equal("medals", rows[0]["id"]);
        }

        [Fact]
        public void A_year_with_path_money_and_no_monument_money_has_only_the_path_row()
        {
            var rewards = new RewardsState();
            for (int month = 0; month < 12; month++) PaymentHistory.Record(rewards, month, 5, 0);

            List<IDictionary<string, object>> rows = YearRules.Rows(rewards, new CityState(), Texts(), 0, 11).ToList();

            Assert.Equal(new[] { "path-money", "medals" }, rows.Select(r => (string)r["id"]).ToArray());
        }

        [Fact]
        public void A_month_with_the_option_off_keeps_a_paid_month_and_adds_zeros_for_an_unpaid_one()
        {
            var state = new RewardsState();
            PaymentHistory.Record(state, 5, 7, 1);

            PaymentHistory.RecordNothing(state, 5);
            PaymentHistory.RecordNothing(state, 6);
            PaymentHistory.RecordNothing(state, -1);

            Assert.Equal(2, state.Payments.Count);
            Assert.Equal(7, state.Payments.First(p => p.Month == 5).Path);
            Assert.Equal(0, state.Payments.First(p => p.Month == 6).Path);
        }

        [Fact]
        public void A_path_chosen_in_month_5_keeps_the_first_choice_of_a_1_6_city()
        {
            var state = new RewardsState { Path = PathIds.Commerce, PathMonth = 3 };

            PathsRules.Choose(state, PathIds.Industry, 9);

            Assert.Equal(2, state.PathMonths.Count);
            Assert.Equal(PathIds.Commerce, state.PathMonths[0].Path);
            Assert.Equal(3, state.PathMonths[0].Month);
            Assert.Equal(PathIds.Industry, state.PathMonths[1].Path);
            Assert.Equal(9, state.PathMonths[1].Month);
        }

        [Fact]
        public void Status_texts_have_no_placeholder_left()
        {
            var rewards = new RewardsState { Path = PathIds.Commerce, PathMonth = 4, LastPath = 12.5 };

            List<IDictionary<string, object>> rows = StatusRules.Rows(rewards, new CityState(), null, null, Texts(), "City Challenges", true, 8, 20).ToList();

            foreach (IDictionary<string, object> row in rows)
            {
                foreach (object value in row.Values)
                {
                    string text = value as string;
                    if (text != null) Assert.DoesNotContain("{", text);
                }
            }
        }

        [Fact]
        public void A_month_unknown_gives_no_monument_state()
        {
            var rewards = new RewardsState();
            rewards.Wonders.Add(new WonderRecord { Id = "w1", StartMonth = 5 });

            List<IDictionary<string, object>> rows = StatusRules.Rows(rewards, new CityState(), null, null, Texts(), "x", true, 0, -1).ToList();

            Assert.DoesNotContain(rows, r => r.ContainsKey("state"));
        }

        [Fact]
        public void Medals_of_the_history_are_not_counted_in_the_year()
        {
            var medals = new CityState();
            medals.Medals["a"] = Medal("a", MedalLevel.Gold, 5);
            medals.Medals["b"] = Medal("b", MedalLevel.Silver, 5, fromHistory: true);

            IDictionary<string, object> count = YearRules.Rows(new RewardsState(), medals, Texts(), 0, 11).Last();

            Assert.Equal("medals", count["id"]);
            Assert.Equal(1f, (float)count["value"]);
            Assert.Equal("count", count["unit"]);
        }

        [Fact]
        public void Status_has_mod_level_path_and_medal_rows_with_typed_values()
        {
            var rewards = new RewardsState { Path = PathIds.Commerce, PathMonth = 4, HighestLevel = 0, LastPath = 12.5, LastInterest = 0.5 };
            var medals = new CityState();
            medals.Medals["a"] = Medal("a", MedalLevel.Gold, 5);

            List<IDictionary<string, object>> rows = StatusRules.Rows(rewards, medals, null, null, Texts(), "City Challenges", true).ToList();

            IDictionary<string, object> path = rows.First(r => (string)r["kind"] == "path");
            Assert.Equal(13f, (float)path["money"]);
            Assert.Equal(4, path["month"]);
            IDictionary<string, object> medal = rows.Last();
            Assert.Equal("medal", medal["kind"]);
            Assert.Contains("Gold 1", (string)medal["name"]);
        }

        [Fact]
        public void Status_has_no_path_money_when_the_benefits_are_off()
        {
            var rewards = new RewardsState { Path = PathIds.Commerce, PathMonth = 4, LastPath = 12.5 };

            List<IDictionary<string, object>> rows = StatusRules.Rows(rewards, new CityState(), null, null, Texts(), "x", false).ToList();

            IDictionary<string, object> path = rows.First(r => (string)r["kind"] == "path");
            Assert.False(path.ContainsKey("money"));
        }

        [Fact]
        public void Chronicle_is_newest_first_and_undated_facts_come_last()
        {
            var rewards = new RewardsState();
            rewards.Wonders.Add(new WonderRecord { Id = "w1", StartMonth = 5 });
            rewards.Wonders.Add(new WonderRecord { Id = "w2", StartMonth = -1 });
            rewards.Wonders.Add(new WonderRecord { Id = "w3", StartMonth = 30 });
            var medals = new CityState();
            medals.Medals["a"] = Medal("a", MedalLevel.Gold, 30);

            List<ChronicleEntry> facts = ChronicleRules.Build(rewards, medals, null, null, Texts(), 40).ToList();

            Assert.Equal(new[] { 30, 30, 5, -1 }, facts.Select(f => f.Month).ToArray());
        }

        [Fact]
        public void Chronicle_keeps_at_most_300_facts()
        {
            var rewards = new RewardsState();
            for (int month = 0; month < 320; month++) rewards.Wonders.Add(new WonderRecord { Id = "w", StartMonth = month });

            List<ChronicleEntry> facts = ChronicleRules.Build(rewards, new CityState(), null, null, Texts(), 400).ToList();

            Assert.Equal(300, facts.Count);
            Assert.Equal(319, facts.First().Month);
        }

        [Fact]
        public void Chronicle_of_an_empty_city_is_empty()
        {
            List<ChronicleEntry> facts = ChronicleRules.Build(new RewardsState(), new CityState(), null, null, Texts(), 0).ToList();

            Assert.Empty(facts);
        }

        [Fact]
        public void Old_medal_with_only_its_best_level_has_its_month_and_no_steps()
        {
            var medals = new CityState();
            medals.Medals["a"] = Medal("a", MedalLevel.Silver, 9);

            List<ChronicleEntry> facts = ChronicleRules.Build(new RewardsState(), medals, null, null, Texts(), 20).ToList();

            Assert.Single(facts);
            Assert.Equal(9, facts[0].Month);
            Assert.Equal("medal", facts[0].Kind);
        }
    }
}
