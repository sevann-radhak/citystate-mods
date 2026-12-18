using System;
using System.Collections.Generic;
using System.Linq;
using CityAdvisor.src.Core.Advising;
using CityAdvisor.src.Core.Analysis;
using CityAdvisor.src.Core.City;
using CityAdvisor.src.Core.Coverage;
using CityAdvisor.src.Core.Domain;
using CityAdvisor.src.Core.Localization;
using CityAdvisor.src.Core.Planning;
using CityAdvisor.src.Core.Rules;
using Xunit;

namespace CityAdvisor.Tests
{
    /// <summary>1.3.0, C4: the demand in plain words. States and their limits, business destinations, sentences and the three cards.</summary>
    public class DemandTests
    {
        private static readonly TaxClass[] AllClasses = (TaxClass[])Enum.GetValues(typeof(TaxClass));

        /// <summary>A class in balance with 1000 homes' people (or 100 for a business), tax 10.</summary>
        private static DemandLine Calm(TaxClass c) => new DemandLine(c, 0f, 100f, -100f, 0f, DemandSnapshot.IsHome(c) ? 1000 : 100, 10f);

        private static DemandLine Line(TaxClass c, float demand, float max = 100f, float min = -100f, float? forecast = null, int occupants = 0,
            float tax = 10f)
        {
            return new DemandLine(c, demand, max, min, forecast ?? demand, occupants, tax);
        }

        /// <summary>The nine classes: all in balance, except the given lines.</summary>
        private static DemandSnapshot City(params DemandLine[] changed)
        {
            return new DemandSnapshot(AllClasses.Select(c => changed.FirstOrDefault(l => l.Class == c) ?? Calm(c)).ToList());
        }

        private static List<Advice> Cards(DemandSnapshot demand)
        {
            var state = new CityState { Overview = new CityOverview { Demand = demand } };
            CityReport report = new CityAnalyzer(DiagnosisEngine.Default).Analyze(new BuildingSnapshot[0], state);
            return new DemandAdvisor().Evaluate(new CitySnapshot(report, state, new Dictionary<CoverageService, ServiceNumbers>())).ToList();
        }

        private static AdviceTexts Texts(string file = "English.json")
        {
            var formatter = new TextFormatter(new TestData.DictionarySource(LocFiles.Load(file)));
            return new AdviceTexts(formatter, new ProblemTexts(formatter), _ => "Elementary School");
        }

        private static bool Near(float expected, float actual) => Math.Abs(expected - actual) < 0.01f;

        // ---------- States ----------

        [Theory]
        [InlineData(-62f, DemandState.Risk)]
        [InlineData(-61f, DemandState.Surplus)]
        [InlineData(-60f, DemandState.Surplus)]
        [InlineData(-1f, DemandState.Surplus)]
        [InlineData(-0.5f, DemandState.Balance)]
        [InlineData(0f, DemandState.Balance)]
        [InlineData(0.9f, DemandState.Balance)]
        [InlineData(1f, DemandState.Need)]
        [InlineData(50f, DemandState.Need)]
        public void EachStateStartsAtItsLimit(float demand, DemandState expected)
        {
            Assert.Equal(expected, DemandMath.StateOf(Line(TaxClass.LowIncome, demand, max: 100f)));
        }

        [Theory]
        [InlineData(100f, DemandState.Max)]
        [InlineData(120f, DemandState.Max)]
        [InlineData(99f, DemandState.Need)]
        public void TheMaximumIsReachedAtTheMaximumDemand(float demand, DemandState expected)
        {
            Assert.Equal(expected, DemandMath.StateOf(Line(TaxClass.MiddleIncome, demand, max: 100f)));
        }

        [Fact]
        public void TheSameLimitsApplyToBusinesses()
        {
            Assert.Equal(DemandState.Risk, DemandMath.StateOf(Line(TaxClass.BasicOffice, -62f)));
            Assert.Equal(DemandState.Max, DemandMath.StateOf(Line(TaxClass.AdvancedIndustry, 100f, max: 100f)));
        }

        [Theory]
        [InlineData(10f, 12f, 1)]    // 2 more than now: rising
        [InlineData(10f, 11f, 0)]    // exactly the margin of 1: steady
        [InlineData(10f, 9f, 0)]
        [InlineData(10f, 8f, -1)]    // 2 less: falling
        public void TheDirectionHasAMarginOfOne(float demand, float forecast, int expected)
        {
            Assert.Equal(expected, DemandMath.Direction(Line(TaxClass.LowIncome, demand, forecast: forecast)));
        }

        [Fact]
        public void HomesAreTheThreeIncomeClasses()
        {
            Assert.Equal(3, AllClasses.Count(DemandSnapshot.IsHome));
            Assert.False(DemandSnapshot.IsHome(TaxClass.AdvancedIndustry));
        }

        // ---------- Business destination (the game's weights) ----------

        private static DemandSnapshot Income(int low, int middle, int high)
        {
            return City(Line(TaxClass.LowIncome, 0f, occupants: low), Line(TaxClass.MiddleIncome, 0f, occupants: middle),
                Line(TaxClass.HighIncome, 0f, occupants: high));
        }

        [Fact]
        public void EachBusinessClassWantsJobsFromItsOwnWeights()
        {
            // Income: LC 1000, MC 500, UC 250. Tax 2 gives investment 1: (a LC + b MC + c UC) × 0.5, with the game's weights.
            DemandSnapshot city = Income(1000, 500, 250);
            Assert.True(Near(227.5f, DemandMath.Destination(city, Line(TaxClass.BasicRetail, 0f, min: -1000f, max: 1000f, tax: 2f)).Value));   // (330 + 125) / 2
            Assert.True(Near(215f, DemandMath.Destination(city, Line(TaxClass.BasicOffice, 0f, min: -1000f, max: 1000f, tax: 2f)).Value));    // (330 + 100) / 2
            Assert.True(Near(220f, DemandMath.Destination(city, Line(TaxClass.BasicIndustry, 0f, min: -1000f, max: 1000f, tax: 2f)).Value));  // (330 + 110) / 2
            Assert.True(Near(75f, DemandMath.Destination(city, Line(TaxClass.AdvancedRetail, 0f, min: -1000f, max: 1000f, tax: 2f)).Value));  // (50 + 100) / 2
            Assert.True(Near(87.5f, DemandMath.Destination(city, Line(TaxClass.AdvancedOffice, 0f, min: -1000f, max: 1000f, tax: 2f)).Value)); // (75 + 100) / 2
            Assert.True(Near(45f, DemandMath.Destination(city, Line(TaxClass.AdvancedIndustry, 0f, min: -1000f, max: 1000f, tax: 2f)).Value));  // (40 + 50) / 2
        }

        [Fact]
        public void TheInvestmentFallsOneSixtiethOfAPointOverTwo()
        {
            // Tax 42: investment 1 - 40 / 160 = 0.75. Retail: 330 × 0.5 × 0.75 = 123.75 before the people of the business.
            DemandSnapshot city = Income(1000, 500, 250);
            Assert.True(Near(170.625f, DemandMath.Destination(city, Line(TaxClass.BasicRetail, 0f, min: -1000f, max: 1000f, tax: 42f)).Value));
        }

        [Fact]
        public void TheBusinessPeopleAreTakenOffAndTheDestinationIsClamped()
        {
            DemandSnapshot city = Income(1000, 500, 250);
            Assert.True(Near(207.5f, DemandMath.Destination(city, Line(TaxClass.BasicRetail, 0f, min: -1000f, max: 1000f, tax: 2f, occupants: 20)).Value));
            Assert.Equal(100f, DemandMath.Destination(city, Line(TaxClass.BasicRetail, 0f, min: -1000f, max: 100f, tax: 2f)).Value);
            Assert.Equal(-5f, DemandMath.Destination(city, Line(TaxClass.BasicRetail, 0f, min: -5f, max: 100f, tax: 2f, occupants: 100000)).Value);
        }

        [Fact]
        public void NoDestinationForHomesOrWithoutTheIncomeClasses()
        {
            DemandSnapshot city = Income(1000, 500, 250);
            Assert.Null(DemandMath.Destination(city, Line(TaxClass.LowIncome, 0f)));
            Assert.Null(DemandMath.Destination(new DemandSnapshot(new[] { Line(TaxClass.BasicRetail, 0f) }), Line(TaxClass.BasicRetail, 0f)));
            Assert.Null(DemandMath.Destination(null, Line(TaxClass.BasicRetail, 0f)));
        }

        [Fact]
        public void TheDestinationIsShownOnlyWhenItDiffersByFiveOrMore()
        {
            DemandSnapshot city = Income(1000, 500, 250);
            Assert.True(DemandMath.Toward(city, Line(TaxClass.BasicRetail, 0f, min: -1000f, max: 1000f, tax: 2f)).HasValue);
            Assert.Null(DemandMath.Toward(city, Line(TaxClass.BasicRetail, 223f, min: -1000f, max: 1000f, tax: 2f)));   // 4.5 away
            Assert.Null(DemandMath.Toward(city, Line(TaxClass.LowIncome, 0f)));
        }

        // ---------- Sentences ----------

        [Fact]
        public void EachStateSentenceHasItsNumberInEnglish()
        {
            AdviceTexts t = Texts();
            Assert.Equal("Too many homes. The game can abandon buildings with fewer than 10 residents.",
                t.Text(DemandText.Sentence(null, Line(TaxClass.LowIncome, -70f))));
            Assert.Equal("Homes for about 20 residents too many. Do not zone more of this class.",
                t.Text(DemandText.Sentence(null, Line(TaxClass.LowIncome, -20f))));
            Assert.Equal("Homes are missing for about 30 residents.", t.Text(DemandText.Sentence(null, Line(TaxClass.LowIncome, 30f))));
            Assert.Equal("In balance.", t.Text(DemandText.Sentence(null, Line(TaxClass.LowIncome, 0f))));
            Assert.Equal("Demand is at its maximum. Zone now: at the maximum, demand goes down by itself.",
                t.Text(DemandText.Sentence(null, Line(TaxClass.LowIncome, 100f, max: 100f))));
        }

        [Fact]
        public void TheBusinessSentencesSayJobs()
        {
            AdviceTexts t = Texts();
            Assert.Equal("Too many jobs. The game can abandon businesses with fewer than 20 jobs.",
                t.Text(DemandText.Sentence(null, Line(TaxClass.BasicRetail, -80f))));
            Assert.Equal("About 20 jobs too many. Do not zone more of this type.",
                t.Text(DemandText.Sentence(null, Line(TaxClass.BasicRetail, -20f))));
            Assert.Equal("Room is missing for about 30 jobs.", t.Text(DemandText.Sentence(null, Line(TaxClass.AdvancedRetail, 30f))));
        }

        [Fact]
        public void TheDirectionComesAfterTheSentence()
        {
            AdviceTexts t = Texts();
            Assert.Equal("In balance. Rising.", t.Text(DemandText.Sentence(null, Line(TaxClass.LowIncome, 0f, forecast: 5f))));
            Assert.Equal("Homes are missing for about 30 residents. Falling.",
                t.Text(DemandText.Sentence(null, Line(TaxClass.LowIncome, 30f, forecast: 20f))));
        }

        [Fact]
        public void ABusinessGoingSomewhereSaysWhere()
        {
            AdviceTexts t = Texts();
            DemandSnapshot city = Income(1000, 500, 250);
            DemandLine retail = Line(TaxClass.BasicRetail, 0f, min: -1000f, max: 1000f, tax: 2f);
            DemandSnapshot withRetail = new DemandSnapshot(city.Lines.Append(retail).ToList());
            Assert.Equal("In balance. Where it is going: room missing for about 228 jobs.", t.Text(DemandText.Sentence(withRetail, retail)));
            DemandLine rising = Line(TaxClass.BasicRetail, 0f, min: -1000f, max: 1000f, tax: 2f, forecast: 5f);
            Assert.Equal("In balance. Rising. Where it is going: room missing for about 228 jobs.", t.Text(DemandText.Sentence(
                new DemandSnapshot(city.Lines.Append(rising).ToList()), rising)));
        }

        [Fact]
        public void TheSentencesHaveASpanishText()
        {
            Assert.Equal("Sobran viviendas para unos 20 residentes. No zonifiques más de esta clase.",
                Texts("Spanish.json").Text(DemandText.Sentence(null, Line(TaxClass.LowIncome, -20f))));
            Assert.Equal("En equilibrio. Sube.", Texts("Spanish.json").Text(DemandText.Sentence(null, Line(TaxClass.LowIncome, 0f, forecast: 5f))));
        }

        // ---------- Cards ----------

        [Fact]
        public void ABusinessAtRiskGivesTheAbandonCardWithTheBusinessFix()
        {
            English(out Dictionary<string, string> en);
            DemandSnapshot city = City(Line(TaxClass.BasicRetail, -80f));
            Advice card = Assert.Single(Cards(city));
            AdviceTexts t = Texts();

            Assert.Equal("demand|abandon", card.Id);
            Assert.Equal(Severity.Warning, card.Severity);
            Assert.Equal("Too much built: " + en[TextKeys.CityTaxBasicRetail], t.Title(card));
            Assert.Equal(en[TextKeys.DemandAbandonFixJobs], t.Fix(card));
            Assert.Equal(en[TextKeys.ConsequenceDemandAbandon], t.Consequence(card));
            Assert.Equal(en[TextKeys.CityTaxBasicRetail] + ": " + t.Text(DemandText.Sentence(city, city.Of(TaxClass.BasicRetail))), t.Cause(card));
        }

        [Fact]
        public void AHomeAtRiskGivesTheHomesFix()
        {
            English(out Dictionary<string, string> en);
            Advice card = Assert.Single(Cards(City(Line(TaxClass.LowIncome, -70f))));
            Assert.Equal(en[TextKeys.DemandAbandonFixHomes], Texts().Fix(card));
        }

        [Fact]
        public void HomesAndBusinessesAtRiskGiveOneCardWithBothFixes()
        {
            English(out Dictionary<string, string> en);
            DemandSnapshot city = City(Line(TaxClass.LowIncome, -70f), Line(TaxClass.BasicRetail, -80f));
            Advice card = Assert.Single(Cards(city));
            AdviceTexts t = Texts();
            Assert.Equal("Too much built: " + en[TextKeys.CityTaxLowIncome] + " and 1 more", t.Title(card));
            Assert.Equal(en[TextKeys.DemandAbandonFixHomes] + "\n" + en[TextKeys.DemandAbandonFixJobs], t.Fix(card));
            Assert.Equal(en[TextKeys.CityTaxLowIncome] + ": " + t.Text(DemandText.Sentence(city, city.Of(TaxClass.LowIncome))) + "\n"
                + en[TextKeys.CityTaxBasicRetail] + ": " + t.Text(DemandText.Sentence(city, city.Of(TaxClass.BasicRetail))), t.Cause(card));
        }

        [Fact]
        public void ASurplusGivesTheWatchCardOnlyBelowHalfTheMinimum()
        {
            English(out Dictionary<string, string> en);
            Advice card = Assert.Single(Cards(City(Line(TaxClass.LowIncome, -55f))));   // min -100: half is -50
            AdviceTexts t = Texts();
            Assert.Equal("demand|surplus", card.Id);
            Assert.Equal(Severity.Watch, card.Severity);
            Assert.Equal("Do not zone more: " + en[TextKeys.CityTaxLowIncome], t.Title(card));
            Assert.Equal(en[TextKeys.DemandSurplusFix], t.Fix(card));
            Assert.Equal(string.Empty, t.Consequence(card));
            Assert.Empty(Cards(City(Line(TaxClass.LowIncome, -40f))));
        }

        [Fact]
        public void HomesAtTheMaximumGiveTheMaxCardWithItsConsequence()
        {
            English(out Dictionary<string, string> en);
            Advice card = Assert.Single(Cards(City(Line(TaxClass.MiddleIncome, 100f, max: 100f))));
            AdviceTexts t = Texts();
            Assert.Equal("demand|max", card.Id);
            Assert.Equal(Severity.Watch, card.Severity);
            Assert.Equal("Homes are missing: " + en[TextKeys.CityTaxMiddleIncome], t.Title(card));
            Assert.Equal(en[TextKeys.DemandMaxFix], t.Fix(card));
            Assert.Equal(en[TextKeys.ConsequenceDemandMax], t.Consequence(card));
        }

        [Fact]
        public void BusinessesAtTheMaximumGiveNoCard()
        {
            Assert.Empty(Cards(City(Line(TaxClass.BasicRetail, 100f, max: 100f))));
        }

        [Fact]
        public void EachCardHasItsOwnIdAndTheOrderIsAbandonSurplusMax()
        {
            List<Advice> cards = Cards(City(Line(TaxClass.LowIncome, -70f), Line(TaxClass.MiddleIncome, -55f),
                Line(TaxClass.HighIncome, 100f, max: 100f)));
            Assert.Equal(new[] { "demand|abandon", "demand|surplus", "demand|max" }, cards.Select(c => c.Id));
        }

        [Fact]
        public void ABalancedCityHasNoCards()
        {
            Assert.Empty(Cards(City()));
        }

        [Fact]
        public void WithoutDemandDataThereAreNoCards()
        {
            Assert.Empty(Cards(null));
            Assert.Empty(new DemandAdvisor().Evaluate(new CitySnapshot(null, new CityState(), new Dictionary<CoverageService, ServiceNumbers>())));
        }

        [Fact]
        public void TheDemandCardsAreCityProblems()
        {
            Assert.True(new Advice { Id = "demand|abandon" }.IsCityProblem);
            Assert.True(new Advice { Id = "demand|max" }.IsCityProblem);
        }

        [Fact]
        public void ReadingTheDemandOfEveryClassKeepsItsValues()
        {
            DemandSnapshot city = City(Line(TaxClass.AdvancedOffice, 12f, max: 60f, min: -80f, forecast: 15f, occupants: 42, tax: 17f));
            DemandLine line = city.Of(TaxClass.AdvancedOffice);
            Assert.Equal(12f, line.Demand);
            Assert.Equal(60f, line.Max);
            Assert.Equal(-80f, line.Min);
            Assert.Equal(15f, line.Forecast);
            Assert.Equal(42, line.Occupants);
            Assert.Equal(17f, line.TaxRate);
            Assert.Equal(9, city.Lines.Count);
        }

        private static void English(out Dictionary<string, string> en)
        {
            en = LocFiles.Load("English.json");
        }
    }
}
