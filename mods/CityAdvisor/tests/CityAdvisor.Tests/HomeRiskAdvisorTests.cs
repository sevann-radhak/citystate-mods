using System.Collections.Generic;
using System.Linq;
using CityAdvisor.src.Core.Advising;
using CityAdvisor.src.Core.Analysis;
using CityAdvisor.src.Core.City;
using CityAdvisor.src.Core.Domain;
using CityAdvisor.src.Core.Localization;
using CityAdvisor.src.Core.Outcomes;
using CityAdvisor.src.Core.Robustness;
using Xunit;

namespace CityAdvisor.Tests
{
    /// <summary>P2 and P3: the cards of the homes at risk now and of the classes that will lose homes (view spec V5).</summary>
    public class HomeRiskAdvisorTests
    {
        private static readonly TextFormatter Text = new(new TestData.DictionarySource(LocFiles.Load("English.json")));
        private static readonly AdviceTexts Texts = new(Text, new ProblemTexts(Text), s => s.ToString());

        private static HomeWealthInput Home(int lot, HomeClass c = HomeClass.Middle) =>
            new() { LotIndex = lot, Class = c, Residents = 100, Occupants = 100, GameWealth = 45f, X = lot, Y = 1f, Z = 2f };

        private static HomeRiskLine Risk(int lot, RiskCause cause, Severity level, int counter = 0, HomeClass c = HomeClass.Middle) =>
            new(Home(lot, c), cause, counter, level);

        private static CitySnapshot City(CityOverview overview, IReadOnlyList<ClassLine> classes, params HomeRiskLine[] risks)
        {
            var report = new CityReport(new List<BuildingReport>(), new List<CategorySummary>(), new List<ProblemGroup>()) { HomeRisks = risks, Classes = classes };
            return new CitySnapshot(report, new CityState { Overview = overview, WealthHomes = risks.Select(r => r.Home).ToList() }, null);
        }

        private static IReadOnlyList<Advice> Cards(params HomeRiskLine[] risks) => new HomeRiskAdvisor().Evaluate(City(null, null, risks));

        [Fact]
        public void TheFloodedHomesMakeOneCardWithTheirCounters()
        {
            Advice card = Assert.Single(Cards(Risk(1, RiskCause.Flood, Severity.Critical, 2), Risk(2, RiskCause.Flood, Severity.Critical, 4)));
            Assert.Equal(("outcomes|risk|flood", Severity.Critical, 2), (card.Id, card.Severity, card.Homes));
            Assert.Equal(new int?[] { 2, 4 }, card.HomeList.Select(h => h.Counter));
            Assert.Equal(new[] { 1f, 2f }, card.Places.Select(p => p.X));
            Assert.Equal(4, card.CauseArgs[0]);
            Assert.EndsWith(": 2", Texts.Title(card));
            Assert.Contains("4 of 5", Texts.Cause(card));
            Assert.True(card.IsCityProblem);
            Assert.Equal(TextKeys.ActionShowHomes, PlaceNames.ButtonKey(card));
        }

        [Fact]
        public void HomesThatCannotMoveDownHaveOneCardPerClass()
        {
            IReadOnlyList<Advice> cards = Cards(Risk(1, RiskCause.CannotMoveDown, Severity.Warning),
                Risk(2, RiskCause.CannotMoveDown, Severity.Critical, c: HomeClass.Low));
            Assert.Equal(new[] { "outcomes|risk|noDown|Low", "outcomes|risk|noDown|Middle" }, cards.Select(c => c.Id));
            Assert.Equal(WealthKeys.RiskNoDownCauseLow, cards[0].CauseKey);
            Assert.Equal(Severity.Critical, cards[0].Severity);
            Assert.Equal(Severity.Warning, cards[1].Severity);
            Assert.Contains("too many middle income homes", Texts.Cause(cards[1]));
            Assert.Contains("does not allow low income", Texts.Cause(cards[1]));
            Assert.StartsWith("Middle income homes", Texts.Title(cards[1]));
            Assert.Null(cards[1].HomeList[0].Counter);
        }

        [Fact]
        public void HomesThatWillMoveDownAreToWatch()
        {
            Advice card = Assert.Single(Cards(Risk(1, RiskCause.WillMoveDown, Severity.Critical, c: HomeClass.High)));
            Assert.Equal(("outcomes|risk|down|High", Severity.Watch), (card.Id, card.Severity));
            Assert.Contains("move down to middle income", Texts.Cause(card));
            Assert.Equal(string.Empty, Texts.Consequence(card));
        }

        [Fact]
        public void LowDemandIsTheListOfTheDemandCard()
        {
            var overview = new CityOverview { Demand = new DemandSnapshot(new[] { new DemandLine(TaxClass.MiddleIncome, -900f, 1000f, -1000f, 0f, 1000, 10f) }) };
            HomeRiskLine low = Risk(5, RiskCause.LowDemand, Severity.Critical);
            CitySnapshot city = City(overview, null, low);
            Assert.Empty(new HomeRiskAdvisor().Evaluate(city));
            Advice card = new DemandAdvisor().Evaluate(city).Single(a => a.Id == "demand|abandon");
            Assert.Equal(5, Assert.Single(card.HomeList).Home.LotIndex);
            Assert.Single(card.Places);
        }

        [Fact]
        public void WithoutRisksThereIsNoCard()
        {
            Assert.Empty(Cards());
            Assert.Empty(new HomeRiskAdvisor().Evaluate(null));
        }

        [Fact]
        public void AFormulaThatChangedTakesItsCardsAway()
        {
            var cards = new[] { "demand|outlook|Low", "outcomes|risk|flood", "outcomes|risk|noDown|Low", "outcomes|risk|down|High", "demand|abandon" }
                .Select(id => new Advice { Id = id }).ToList();
            Assert.Same(cards, CardContract.Apply(cards, ContractState.Ok));
            Assert.Equal(new[] { "outcomes|risk|flood", "outcomes|risk|noDown|Low", "outcomes|risk|down|High", "demand|abandon" },
                CardContract.Apply(cards, ContractState.Ok with { Classes = false }).Select(a => a.Id));
            Assert.Equal(new[] { "demand|outlook|Low", "outcomes|risk|flood", "demand|abandon" },
                CardContract.Apply(cards, ContractState.Ok with { Wealth = false }).Select(a => a.Id));
        }

        // ---------- P2: ClassOutlookAdvisor ----------

        private static IReadOnlyList<Advice> Outlook(ClassState state, float? down, float? abandon = null) =>
            new ClassOutlookAdvisor().Evaluate(City(null, new[]
            {
                new ClassLine(HomeClass.Middle, 1200, -50f, 800f, -400f, -2.14f, state, down, abandon, 0.8f, new[] { Home(3), Home(4) }),
            }));

        [Fact]
        public void AClassThatWillMoveDownHasACardWithItsDate()
        {
            Advice card = Assert.Single(Outlook(ClassState.DowngradeRisk, 30f));
            Assert.Equal(("demand|outlook|Middle", Severity.Warning), (card.Id, card.Severity));
            Assert.Contains("30 days", Texts.Consequence(card));
            Assert.Contains("1,200", Texts.Cause(card));
            Assert.Contains("800", Texts.Cause(card));
            Assert.Contains("2.1 a day", Texts.Cause(card));
            Assert.Equal(new[] { 3, 4 }, card.HomeList.Select(h => h.Home.LotIndex));
            Assert.Equal(2, card.Places.Count);
            Assert.Contains("3 months", Texts.Consequence(Assert.Single(Outlook(ClassState.DowngradeRisk, 95f))));
            Assert.Equal(WealthKeys.ClassCardTitleAbandon, Assert.Single(Outlook(ClassState.AbandonRisk, 0f, 20f)).TitleKey);
        }

        [Fact]
        public void WhatHappensNowOrNeverHasNoOutlookCard()
        {
            Assert.Empty(Outlook(ClassState.DowngradeRisk, 0f));
            Assert.Empty(Outlook(ClassState.Stable, null));
            Assert.Empty(Outlook(ClassState.Falling, null));
            Assert.Empty(new ClassOutlookAdvisor().Evaluate(City(null, null)));
        }
    }
}
