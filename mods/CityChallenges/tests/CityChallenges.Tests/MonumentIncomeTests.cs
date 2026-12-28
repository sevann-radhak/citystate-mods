using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using CityChallenges.Core;
using CityChallenges.Logic;
using Xunit;

namespace CityChallenges.Tests
{
    /// <summary>The monthly income of the monuments, and its place in the path payment.</summary>
    public class MonumentIncomeTests
    {
        private const int Month = 20;

        private static WonderCatalog Real()
        {
            return WonderCatalog.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "wonders.json")));
        }

        private static WonderPresence Present(string id) { return WonderPresence.Present; }

        private static RewardsState StateWith(params WonderRecord[] records)
        {
            var state = new RewardsState();
            state.Wonders.AddRange(records);
            return state;
        }

        private static WonderRecord Done(string id) { return new WonderRecord { Id = id, StartMonth = -1 }; }

        private static RewardsState AllFive()
        {
            return StateWith(Done("obelisk"), Done("stonehenge"), Done("moai"), Done("pisa"), Done("lighthouse"));
        }

        private static WonderCatalog Catalog(string json)
        {
            return WonderCatalog.Parse(json);
        }

        private static string Three(int share)
        {
            return "{\"format\":\"city-wonders\",\"version\":1,\"wonders\":["
                + "{\"id\":\"m1\",\"incomeShare\":" + share + ",\"kind\":\"monument\",\"level\":0,\"needsPath\":false,\"priceMonths\":0,\"minPrice\":0,\"stageMonths\":[]},"
                + "{\"id\":\"m2\",\"incomeShare\":" + share + ",\"kind\":\"monument\",\"level\":1,\"needsPath\":false,\"priceMonths\":0,\"minPrice\":0,\"stageMonths\":[]},"
                + "{\"id\":\"m3\",\"incomeShare\":" + share + ",\"kind\":\"monument\",\"level\":2,\"needsPath\":false,\"priceMonths\":0,\"minPrice\":0,\"stageMonths\":[]}"
                + "]}";
        }

        [Fact]
        public void Each_share_and_all_five_at_four_tax_incomes()
        {
            WonderCatalog catalog = Real();
            RewardsState state = AllFive();
            Assert.Equal(0.80, MonumentIncome.Percent(state, catalog, Month, Present), 9);
            Assert.Equal(592, MonumentIncome.Amount(0.80, 74000), 6);
            Assert.Equal(25.6, MonumentIncome.Amount(0.80, 3200), 6);
            Assert.Equal(384, MonumentIncome.Amount(0.80, 48000), 6);
            Assert.Equal(1232, MonumentIncome.Amount(0.80, 154000), 6);

            Assert.Equal(37, MonumentIncome.Amount(0.05, 74000), 6);
            Assert.Equal(74, MonumentIncome.Amount(0.10, 74000), 6);
            Assert.Equal(111, MonumentIncome.Amount(0.15, 74000), 6);
            Assert.Equal(148, MonumentIncome.Amount(0.20, 74000), 6);
            Assert.Equal(222, MonumentIncome.Amount(0.30, 74000), 6);
        }

        [Fact]
        public void Lighthouse_in_works_absent_or_unknown_pays_nothing_and_a_start_of_minus_one_pays()
        {
            WonderCatalog catalog = Real();
            var inWorks = StateWith(new WonderRecord { Id = "lighthouse", StartMonth = 15 });
            Assert.Equal(0, MonumentIncome.Percent(inWorks, catalog, Month, Present), 9);

            var unknownStart = StateWith(new WonderRecord { Id = "lighthouse", StartMonth = -1 });
            Assert.Equal(0.30, MonumentIncome.Percent(unknownStart, catalog, Month, Present), 9);
            Assert.Equal(0, MonumentIncome.Percent(unknownStart, catalog, Month, id => WonderPresence.Absent), 9);
            Assert.Equal(0, MonumentIncome.Percent(unknownStart, catalog, Month, id => WonderPresence.Unknown), 9);
        }

        [Fact]
        public void No_path_and_an_obelisk_is_paid_once_per_month()
        {
            RewardsState state = StateWith(Done("obelisk"));
            var reading = Reading(5, 74000);

            PathsStep first = PathsMonth.Run(state, reading, 6, true, false, MonumentIncome.Percent(state, Real(), 5, Present));
            Assert.Equal(37, first.MonumentsPaid, 6);
            Assert.Equal(37, first.PaymentTotal, 6);
            Assert.Equal(5, state.LastPaidMonth);
            Assert.Equal(37, state.LastMonuments, 6);

            PathsStep same = PathsMonth.Run(state, reading, 6, true, false, 0.05);
            Assert.Equal(0, same.PaymentTotal, 9);
        }

        [Fact]
        public void A_path_chosen_in_a_paid_month_adds_nothing_then_the_next_month_pays_both()
        {
            RewardsState state = StateWith(Done("obelisk"));
            PathsMonth.Run(state, Reading(5, 74000), 6, true, false, 0.05);

            state.Path = PathIds.Industry;
            PathsStep same = PathsMonth.Run(state, Reading(5, 74000), 6, true, false, 0.05);
            Assert.Equal(0, same.PaymentTotal, 9);

            PathsStep next = PathsMonth.Run(state, Reading(6, 74000), 6, true, false, 0.05);
            Assert.Equal(37, next.MonumentsPaid, 6);
            Assert.True(next.PathPaid > 0);
        }

        [Fact]
        public void Benefits_off_pays_nothing_and_clears_the_last_monuments()
        {
            RewardsState state = StateWith(Done("obelisk"));
            state.LastMonuments = 37;
            PathsStep step = PathsMonth.Run(state, Reading(5, 74000), 6, false, false, 0.05);
            Assert.Equal(0, step.PaymentTotal, 9);
            Assert.Equal(0, state.LastMonuments, 9);
        }

        [Fact]
        public void Path_money_is_the_same_with_and_without_the_monuments_and_the_limits_stay_apart()
        {
            var plain = new RewardsState { Path = PathIds.Industry };
            var withMonuments = AllFive();
            withMonuments.Path = PathIds.Industry;

            PathReading reading = Reading(5, 74000);
            reading.DebtInterest = 100;
            PathsStep without = PathsMonth.Run(plain, reading, 6, true, false, 0);
            PathsStep with = PathsMonth.Run(withMonuments, Reading(5, 74000, 100), 6, true, false, 0.80);

            Assert.Equal(without.PathPaid, with.PathPaid, 9);
            Assert.Equal(without.InterestPaid, with.InterestPaid, 9);
            Assert.Equal(592, with.MonumentsPaid, 6);
            Assert.Equal(without.PaymentTotal + 592, with.PaymentTotal, 6);
        }

        [Fact]
        public void Path_money_at_its_limit_and_all_five_monuments_give_exactly_the_two_limits_together()
        {
            RewardsState state = AllFive();
            state.Path = PathIds.Industry;
            PathReading reading = Reading(5, 74000, 1000000);
            PathsStep step = PathsMonth.Run(state, reading, 6, true, false, 0.80);

            Assert.Equal(74000 * 0.03, step.PathPaid + step.InterestPaid, 6);
            Assert.Equal(592, step.MonumentsPaid, 6);
            Assert.Equal(74000 * 0.038, step.PaymentTotal, 6);
        }

        [Fact]
        public void The_last_amount_is_cleared_when_the_only_monument_is_gone_and_there_is_no_path()
        {
            var state = new RewardsState { LastMonuments = 37, LastPaidMonth = 5 };
            PathsStep step = PathsMonth.Run(state, null, 6, true, false);
            Assert.Equal(0, step.PaymentTotal, 9);
            Assert.Equal(0, state.LastMonuments, 9);
        }

        [Fact]
        public void Shares_above_two_percent_together_are_cut_to_exactly_two_percent()
        {
            WonderCatalog catalog = Catalog(Three(100));
            var state = StateWith(Done("m1"), Done("m2"), Done("m3"));
            double percent = MonumentIncome.Percent(state, catalog, Month, Present);
            Assert.Equal(3.0, percent, 9);
            Assert.Equal(2000, MonumentIncome.Amount(percent, 100000), 6);
        }

        [Theory]
        [InlineData(double.NaN)]
        [InlineData(0)]
        [InlineData(-5)]
        [InlineData(double.PositiveInfinity)]
        public void Tax_income_that_is_not_usable_gives_nothing(double tax)
        {
            Assert.Equal(0, MonumentIncome.Amount(0.80, tax), 9);
        }

        [Fact]
        public void Month_not_known_or_no_catalog_gives_nothing()
        {
            Assert.Equal(0, MonumentIncome.Percent(AllFive(), Real(), -1, Present), 9);
            Assert.Equal(0, MonumentIncome.Percent(AllFive(), null, Month, Present), 9);
            Assert.Equal(0, MonumentIncome.Percent(new RewardsState { Unreadable = "x" }, Real(), Month, Present), 9);
        }

        [Fact]
        public void The_shares_rise_with_the_level()
        {
            IReadOnlyList<WonderDefinition> wonders = Real().Wonders;
            // Six landmarks share level 6 and one share (40): a higher level must pay more, equal levels may pay the same.
            for (int i = 1; i < wonders.Count; i++)
            {
                if (wonders[i].Level > wonders[i - 1].Level)
                {
                    Assert.True(wonders[i].IncomeShare > wonders[i - 1].IncomeShare);
                }
            }
        }

        [Theory]
        [InlineData("\"incomeShare\":-1")]
        [InlineData("\"incomeShare\":201")]
        [InlineData("\"incomeShare\":1.5")]
        public void A_bad_income_share_stops_the_file_with_the_id(string share)
        {
            string json = "{\"format\":\"city-wonders\",\"version\":1,\"wonders\":[{\"id\":\"zeta\"," + share
                + ",\"kind\":\"monument\",\"level\":0,\"needsPath\":false,\"priceMonths\":0,\"minPrice\":0,\"stageMonths\":[]}]}";
            FormatException error = Assert.Throws<FormatException>(() => WonderCatalog.Parse(json));
            Assert.Contains("zeta", error.Message);
        }

        [Fact]
        public void A_missing_income_share_stops_the_file()
        {
            string json = "{\"format\":\"city-wonders\",\"version\":1,\"wonders\":[{\"id\":\"zeta\","
                + "\"kind\":\"monument\",\"level\":0,\"needsPath\":false,\"priceMonths\":0,\"minPrice\":0,\"stageMonths\":[]}]}";
            FormatException error = Assert.Throws<FormatException>(() => WonderCatalog.Parse(json));
            Assert.Contains("zeta", error.Message);
        }

        [Fact]
        public void Income_text_has_two_decimals_at_most_in_the_culture_of_the_player()
        {
            CultureInfo saved = CultureInfo.CurrentCulture;
            try
            {
                CultureInfo.CurrentCulture = new CultureInfo("en-US");
                Assert.Equal("0.05", WondersView.IncomeText(5));
                Assert.Equal("0.1", WondersView.IncomeText(10));
                Assert.Equal("0.3", WondersView.IncomeText(30));
                Assert.Equal("0.15", WondersView.IncomeText(15));

                CultureInfo.CurrentCulture = new CultureInfo("es-ES");
                Assert.Equal("0,05", WondersView.IncomeText(5));
                Assert.Equal("0,3", WondersView.IncomeText(30));
            }
            finally
            {
                CultureInfo.CurrentCulture = saved;
            }
        }

        [Fact]
        public void Last_monuments_round_trip_and_an_old_file_reads_as_zero()
        {
            var state = AllFive();
            state.LastMonuments = 37;
            string text = RewardsSave.Write(state);
            RewardsState back;
            string error;
            Assert.True(RewardsSave.TryRead(text, out back, out error));
            Assert.Equal(37, back.LastMonuments, 9);

            string old = "{\"format\":\"city-rewards\",\"version\":2,\"highestLevel\":0,\"path\":null,\"pathMonth\":-1,\"askedPath\":false,"
                + "\"lastPaidMonth\":-1,\"lastPath\":0,\"lastInterest\":0,\"lastFestival\":0,\"wonders\":[{\"id\":\"obelisk\",\"startMonth\":-1}]}";
            Assert.True(RewardsSave.TryRead(old, out back, out error));
            Assert.Equal(0, back.LastMonuments, 9);
        }

        [Fact]
        public void A_bad_last_monuments_value_refuses_the_file_and_keeps_its_text()
        {
            string bad = "{\"format\":\"city-rewards\",\"version\":2,\"lastMonuments\":-1,\"wonders\":[{\"id\":\"obelisk\",\"startMonth\":-1}]}";
            RewardsState state;
            string error;
            Assert.False(RewardsSave.TryRead(bad, out state, out error));
            Assert.Equal(bad, state.Unreadable);
            Assert.Equal(bad, RewardsSave.Write(state));
        }

        [Fact]
        public void The_version_is_one_without_a_monument_and_two_with_one()
        {
            Assert.Equal(1.0, VersionOf(RewardsSave.Write(new RewardsState())), 9);
            Assert.Equal(2.0, VersionOf(RewardsSave.Write(StateWith(Done("obelisk")))), 9);
        }

        private static double VersionOf(string text)
        {
            var root = (Dictionary<string, object>)Json.Parse(text);
            return (double)root["version"];
        }

        private static PathReading Reading(int month, double tax, double interest = 0)
        {
            return new PathReading
            {
                TotalMonths = month,
                TotalTaxRevenue = tax,
                DebtInterest = interest,
                Population = 50000,
                TaxIndustry = 20000,
                TaxCommerce = 20000,
                TaxMiddle = 20000
            };
        }
    }
}
