using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CityChallenges.Core;
using CityChallenges.Logic;
using Xunit;

namespace CityChallenges.Tests
{
    /// <summary>
    /// The landmark point in the money (the money table), the prices of the six landmarks,
    /// and the card texts in English and Spanish.
    /// </summary>
    public class LandmarkPathMoneyTests
    {
        private static WonderCatalog Catalog()
        {
            return WonderCatalog.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "wonders.json")));
        }

        private static TextTable Table(string file)
        {
            return TextTable.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, file)));
        }

        /// <summary>A reading where the base of every path is 74,000 and the tax income is large, so the 3 % limit does not cut.</summary>
        private static PathReading Reading()
        {
            return new PathReading
            {
                TotalMonths = 100,
                TotalTaxRevenue = 1000000,
                DebtInterest = 0,
                TaxIndustry = 74000,
                TaxCommerce = 74000,
                TaxMiddle = 74000,
                ExpensesEducation = 74000,
                ExpensesTraffic = 74000,
                TransitCost = 0
            };
        }

        private static double Paid(string path, int level, int point)
        {
            var state = new RewardsState { Path = path, HighestLevel = level };
            PathsStep step = PathsMonth.Run(state, Reading(), -1, true, false, 0, point);
            return step.PathPaid;
        }

        [Theory]
        [InlineData("industry", 6, 4, 5)]
        [InlineData("industry", 7, 6, 7)]
        [InlineData("industry", 8, 6, 7)]
        [InlineData("commerce", 6, 4, 5)]
        [InlineData("commerce", 7, 6, 7)]
        [InlineData("middle", 6, 4, 5)]
        [InlineData("middle", 8, 6, 7)]
        [InlineData("education", 6, 6, 7)]
        [InlineData("education", 7, 9, 10)]
        [InlineData("education", 8, 9, 10)]
        [InlineData("traffic", 6, 6, 7)]
        [InlineData("traffic", 8, 9, 10)]
        public void The_path_pays_its_percent_with_the_landmark_point_as_in_the_table(string path, int level, int without, int with)
        {
            Assert.Equal(without / 100.0 * 74000, Paid(path, level, 0), 6);
            Assert.Equal(with / 100.0 * 74000, Paid(path, level, 1), 6);
        }

        [Fact]
        public void Two_landmarks_still_give_one_point_only()
        {
            WonderCatalog catalog = Catalog();
            var state = new RewardsState { Path = "commerce", HighestLevel = 6 };
            state.Wonders.Add(new WonderRecord { Id = "market", StartMonth = -1 });
            state.Wonders.Add(new WonderRecord { Id = "offices", StartMonth = -1 });
            int point = LandmarkRules.Point(state, catalog, 6, id => WonderPresence.Present, id => LandmarkOpen.Open);
            Assert.Equal(1, point);
            Assert.Equal(5 / 100.0 * 74000, Paid("commerce", 6, point), 6);
        }

        [Fact]
        public void The_point_does_not_pay_when_the_path_pays_nothing()
        {
            Assert.Equal(0, Paid(null, 6, 1), 9);
        }

        [Fact]
        public void At_the_three_percent_limit_the_sum_is_exactly_the_limit()
        {
            var reading = Reading();
            reading.TotalTaxRevenue = 74000;
            var state = new RewardsState { Path = "commerce", HighestLevel = 6 };
            PathsStep step = PathsMonth.Run(state, reading, -1, true, false, 0, 1);
            Assert.Equal(0.03 * 74000, step.PathPaid, 6);
        }

        [Theory]
        [InlineData(3200, 150000)]
        [InlineData(48000, 192000)]
        [InlineData(74000, 296000)]
        [InlineData(154000, 616000)]
        public void The_six_landmarks_cost_the_same_at_the_four_measured_incomes(double income, double price)
        {
            WonderCatalog catalog = Catalog();
            foreach (string id in new[] { "factory", "market", "offices", "palmhouse", "library", "arch" })
            {
                Assert.Equal(price, WonderRules.Price(catalog.Find(id), income), 6);
            }
        }

        private static List<WonderCard> Cards(TextTable texts, WonderStatus wanted)
        {
            WonderCatalog catalog = Catalog();
            var state = new RewardsState { Path = "industry", HighestLevel = 6 };
            if (wanted == WonderStatus.Asleep) state.Path = "commerce";
            state.Wonders.Add(new WonderRecord { Id = "factory", StartMonth = 0 });
            Func<string, WonderFacts> facts = id => new WonderFacts
            {
                Month = 6, TaxIncome = 3200, Balance = 0, Presence = WonderPresence.Present,
                Open = wanted == WonderStatus.Closed ? LandmarkOpen.Closed : LandmarkOpen.Open
            };
            return WondersView.Cards(state, catalog, 6, facts, texts, d => d.ToString("0"));
        }

        private static WonderCard Factory(List<WonderCard> cards)
        {
            return cards.Single(c => c.Id == "factory");
        }

        [Fact]
        public void The_card_texts_are_right_in_English()
        {
            TextTable en = Table("English.json");
            WonderCard complete = Factory(Cards(en, WonderStatus.Complete));
            Assert.Equal("Complete.", complete.StatusText);
            Assert.Contains("5 %", complete.EffectText);
            Assert.Contains("4 %", complete.EffectText);
            Assert.Equal("Show", complete.ShowButton);
            Assert.Null(complete.MoveButton);
            Assert.Equal("Back to normal", complete.BackButton);

            WonderCard closed = Factory(Cards(en, WonderStatus.Closed));
            Assert.Equal("Closed: no benefit until it opens again.", closed.StatusText);
            WonderCard asleep = Factory(Cards(en, WonderStatus.Asleep));
            Assert.StartsWith("Complete. Its benefit needs the", asleep.StatusText);
        }

        [Fact]
        public void The_card_texts_are_right_in_Spanish()
        {
            TextTable es = Table("Spanish.json");
            WonderCard complete = Factory(Cards(es, WonderStatus.Complete));
            Assert.Equal("Completo.", complete.StatusText);
            Assert.Contains("5 %", complete.EffectText);
            Assert.Equal(es.Get(TextKeys.WonderShow), complete.ShowButton);
            Assert.Equal("Volver a normal", complete.BackButton);

            WonderCard closed = Factory(Cards(es, WonderStatus.Closed));
            Assert.Equal("Cerrado: sin beneficio hasta que abra de nuevo.", closed.StatusText);
            WonderCard asleep = Factory(Cards(es, WonderStatus.Asleep));
            Assert.StartsWith("Completo. Su beneficio necesita el camino", asleep.StatusText);
        }
        [Fact]
        public void A_ready_real_landmark_asks_for_the_building_with_its_size_in_English_and_Spanish()
        {
            WonderCatalog catalog = Catalog();
            var state = new RewardsState { Path = "industry", HighestLevel = 6 };
            Func<string, WonderFacts> facts = id => new WonderFacts
            {
                Month = 0, TaxIncome = 3200, Balance = 200000, Presence = WonderPresence.Absent, Open = LandmarkOpen.Unknown
            };
            TextTable en = Table("English.json");
            WonderCard card = WondersView.Cards(state, catalog, 6, facts, en, d => d.ToString("0")).Single(c => c.Id == "factory");
            Assert.Contains("free of parking", card.StatusText);
            Assert.Contains("36 x 30 m", card.StatusText);
            Assert.Equal("Choose the building", card.BuildButton);
            Assert.True(card.BuildEnabled);

            WonderCard es = WondersView.Cards(state, catalog, 6, facts, Table("Spanish.json"), d => d.ToString("0")).Single(c => c.Id == "factory");
            Assert.Contains("Primero construye:", es.StatusText);
            Assert.Contains("36 x 30 m", es.StatusText);
            Assert.Equal("Elegir el edificio", es.BuildButton);
        }
    }
}
