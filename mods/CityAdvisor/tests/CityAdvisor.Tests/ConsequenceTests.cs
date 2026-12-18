using CityAdvisor.src.Core.Advising;
using CityAdvisor.src.Core.Analysis;
using CityAdvisor.src.Core.Domain;
using CityAdvisor.src.Core.Localization;
using CityAdvisor.src.Core.Rules;
using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace CityAdvisor.Tests
{
    /// <summary>
    /// The "If you do nothing" line of the cards (1.3.0, C2): the key each card gets, the text of a key, and an empty
    /// line for a card without a key.
    /// </summary>
    public class ConsequenceTests
    {
        private static AdviceTexts Texts()
        {
            var formatter = new TextFormatter(new TestData.DictionarySource(LocFiles.Load("English.json")));
            return new AdviceTexts(formatter, new ProblemTexts(formatter), _ => "Elementary School");
        }

        [Theory]
        [InlineData(ProblemId.Full, Category.Education, "cityadvisor.consequence.full.education")]
        [InlineData(ProblemId.Full, Category.Health, "cityadvisor.consequence.full.health")]
        [InlineData(ProblemId.OverCapacity, Category.Security, "cityadvisor.consequence.full.security")]
        [InlineData(ProblemId.Full, Category.Water, "cityadvisor.consequence.full")]
        [InlineData(ProblemId.NearlyFull, Category.Water, "cityadvisor.consequence.fillingSoon")]
        [InlineData(ProblemId.FillingSoon, Category.Energy, "cityadvisor.consequence.fillingSoon")]
        [InlineData(ProblemId.GettingFull, Category.Transport, "cityadvisor.consequence.fillingSoon")]
        [InlineData(ProblemId.FewWorkers, Category.Education, "cityadvisor.consequence.fewWorkers")]
        [InlineData(ProblemId.NoWorkers, Category.Health, "cityadvisor.consequence.noWorkers")]
        [InlineData(ProblemId.NetworkOverloaded, Category.Energy, "cityadvisor.consequence.network")]
        [InlineData(ProblemId.NetworkOverloaded, Category.Water, "cityadvisor.consequence.network")]
        [InlineData(ProblemId.Expenses, Category.Education, "cityadvisor.consequence.expenses")]
        [InlineData(ProblemId.NetworkExpenses, Category.Water, "cityadvisor.consequence.expenses")]
        [InlineData(ProblemId.BusFleetShort, Category.Transport, "cityadvisor.consequence.busFleetShort")]
        public void EachBuildingProblemGivesItsKey(ProblemId problem, Category category, string key)
        {
            Assert.Equal(key, ProblemKeys.Consequence(problem, category));
        }

        [Theory]
        [InlineData(ProblemId.NetworkOverloaded, Category.Waste)]   // the game gives no fact for the waste network (C2)
        [InlineData(ProblemId.NetworkNearLimit, Category.Energy)]
        [InlineData(ProblemId.BusFleetTight, Category.Transport)]
        [InlineData(ProblemId.AbandonedPower, Category.Energy)]
        [InlineData(ProblemId.DepotFull, Category.Transport)]   // a depot with all buses in use is not a problem (1.3.0)
        [InlineData(ProblemId.None, Category.Education)]
        public void ProblemsWithoutAFactGiveNoKey(ProblemId problem, Category category)
        {
            Assert.Null(ProblemKeys.Consequence(problem, category));
        }

        [Fact]
        public void ACardWithoutAKeyGivesAnEmptyLine()
        {
            var card = new Advice { Id = "services|Police|shortage" };
            Assert.Equal(string.Empty, Texts().Consequence(card));
        }

        [Fact]
        public void ACardWithAKeyGivesItsText()
        {
            var card = new Advice { Id = "services|Police|shortage", ConsequenceKey = "cityadvisor.consequence.full" };
            Assert.StartsWith("The quality of the service goes down", Texts().Consequence(card), StringComparison.Ordinal);
        }

        [Fact]
        public void TheSyntheticCityCardsCarryTheirConsequence()
        {
            SyntheticCity c = SyntheticCity.Build(1500, SyntheticCity.CalibratedDemand(1500));
            var analyzer = new CityAnalyzer(DiagnosisEngine.Default);
            CityReport report = analyzer.Analyze(c.Buildings, c.City, c.Needs);
            var snapshot = new CitySnapshot(report, c.City, c.Numbers);
            var advisors = new IAdvisor[] { new ServicesAdvisor(), new AlertAdvisor(), new FinanceAdvisor(), new DemandAdvisor() };
            IReadOnlyList<Advice> cards = advisors.SelectMany(a => a.Evaluate(snapshot)).ToList();
            cards = MoneyPass.Apply(cards, report.Overview?.Finance);

            // Each card of the table gives its key. The synthetic city has one card of each of these.
            (string IdPrefix, string Key)[] table =
            {
                ("alert|jobs", "cityadvisor.consequence.alert.jobs"),
                ("alert|parking", "cityadvisor.consequence.alert.parking"),
                ("alert|flood", "cityadvisor.consequence.alert.flood"),
                ("alert|land", "cityadvisor.alert.land.note"),
                ("finance|negative", "cityadvisor.consequence.finance.negative"),
                ("crime|", "cityadvisor.consequence.crime"),
                ("outcomes|health", "cityadvisor.consequence.health"),
            };
            foreach ((string prefix, string key) in table)
            {
                Advice card = cards.FirstOrDefault(a => a.Id != null && a.Id.StartsWith(prefix, StringComparison.Ordinal));
                Assert.NotNull(card);
                Assert.Equal(key, card.ConsequenceKey);
            }

            // alert.land.note became the consequence of the land card: the card has no note any more.
            Advice land = cards.First(a => a.Id != null && a.Id.StartsWith("alert|land", StringComparison.Ordinal));
            Assert.Null(land.NoteKey);

            // {1} of the finance consequence is the months of cash (the card's second argument).
            Advice negative = cards.First(a => a.Id == "finance|negative");
            Assert.Contains(negative.Args[1].ToString(), Texts().Consequence(negative));
        }
    }
}
