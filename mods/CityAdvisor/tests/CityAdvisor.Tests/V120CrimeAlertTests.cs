using System.Collections.Generic;
using System.Linq;
using CityAdvisor.src.Core.Advising;
using CityAdvisor.src.Core.Analysis;
using CityAdvisor.src.Core.Domain;
using CityAdvisor.src.Core.Localization;
using CityAdvisor.src.Core.Outcomes;
using CityAdvisor.src.Core.Rules;
using Xunit;

namespace CityAdvisor.Tests
{
    /// <summary>Release 1.2.0, part C: the game's alerts as cards and the numbers behind them.</summary>
    public class V120CrimeAlertTests
    {
        // ---------- Severity ----------

        [Theory]
        [InlineData(GameAlert.Unemployed, Severity.Critical)]
        [InlineData(GameAlert.UnemployedWarning, Severity.Warning)]
        [InlineData(GameAlert.Parking, Severity.Warning)]
        [InlineData(GameAlert.Flood, Severity.Critical)]
        [InlineData(GameAlert.LandValue, Severity.Critical)]
        [InlineData(GameAlert.NoWorkforce, Severity.Critical)]
        [InlineData(GameAlert.NoWorkforceWarning, Severity.Warning)]
        [InlineData(GameAlert.DeadEnd, Severity.Warning)]
        public void TheGameBaseAlertIsCriticalAndItsWarningVariantIsAWarning(GameAlert alert, Severity expected)
        {
            Assert.Equal(expected, GameAlerts.SeverityOf(alert));
        }

        // ---------- Numbers ----------

        [Fact]
        public void JobsNeededAreTheJoblessThatTheFreeJobsDoNotTake()
        {
            Assert.Equal(2200, AlertMath.JobsNeeded(3000, 800));
            Assert.Equal(0, AlertMath.JobsNeeded(300, 800));
        }

        [Fact]
        public void JobsPerTaxPointFollowTheBusinessTarget()
        {
            Assert.Equal(118.75f, AlertMath.JobsPerTaxPoint(0, 8f, 100000f, 20000f, 0f), 2);
            Assert.Equal(0f, AlertMath.JobsPerTaxPoint(0, 2f, 100000f, 20000f, 0f));
        }

        [Fact]
        public void TheWeakestPartOfALotIsTheOneThatLosesMostPoints()
        {
            Assert.Equal(LandPart.Air, AlertMath.WeakestPart(70f, 30f, 60f));
            Assert.Equal(LandPart.Security, AlertMath.WeakestPart(10f, 90f, 90f));
            Assert.Equal(LandPart.Road, AlertMath.WeakestPart(90f, 90f, 10f));
        }

        // ---------- Cards ----------

        private static CitySnapshot Snapshot(int[] counts, JobsSnapshot jobs = null, IReadOnlyList<AlertSpot> spots = null, IReadOnlyList<AlertLot> lots = null)
        {
            var city = new CityState
            {
                Population = 50000, GameAlerts = counts, Jobs = jobs,
                AlertSpots = spots ?? new List<AlertSpot>(), AlertLots = lots ?? new List<AlertLot>(),
            };
            CityReport report = new CityAnalyzer(DiagnosisEngine.Default).Analyze(new BuildingSnapshot[0], city);
            return new CitySnapshot(report, city, new Dictionary<CityAdvisor.src.Core.Coverage.CoverageService, CityAdvisor.src.Core.Planning.ServiceNumbers>());
        }

        private static int[] Counts(params (GameAlert Alert, int Count)[] items)
        {
            int[] counts = new int[(int)GameAlert.Expenses + 1];
            foreach ((GameAlert alert, int count) in items)
            {
                counts[(int)alert] = count;
            }
            return counts;
        }

        [Fact]
        public void EachTopicHasOneCardAndTheJobsCardIsCritical()
        {
            int[] counts = Counts((GameAlert.Unemployed, 36), (GameAlert.UnemployedWarning, 10), (GameAlert.Parking, 2), (GameAlert.LandValue, 1));

            IReadOnlyList<Advice> cards = new AlertAdvisor().Evaluate(Snapshot(counts));

            Assert.Equal(3, cards.Count);
            Advice jobs = cards.Single(c => c.Id == "alert|jobs");
            Assert.Equal(Severity.Critical, jobs.Severity);
            Assert.Equal(46, jobs.Args[0]);
            Assert.Equal(Severity.Warning, cards.Single(c => c.Id == "alert|parking").Severity);
            Assert.All(cards, c => Assert.True(c.AnyCategory));
        }

        [Fact]
        public void OnlyUnemploymentWarningIsAWarning()
        {
            IReadOnlyList<Advice> cards = new AlertAdvisor().Evaluate(Snapshot(Counts((GameAlert.UnemployedWarning, 10))));

            Assert.Equal(Severity.Warning, cards.Single().Severity);
        }

        private static JobsSnapshot Market(int jobless, int free, params SectorJobs[] sectors) => new()
        {
            Workforce = 20000, Jobless = jobless, Rate = 100f * jobless / 20000, FreeBusinessJobs = free, Sectors = sectors,
            ResidentialDemand = 10, LC = 100000, MC = 20000, UC = 0,
        };

        [Fact]
        public void BusinessesThatAskForLandMakeTheFixAZoneOfJobs()
        {
            JobsSnapshot jobs = Market(3000, 800, new SectorJobs(0, 30f, 8f, 100), new SectorJobs(1, 5f, 9f, 100), new SectorJobs(2, -10f, 14f, 100));

            Advice card = new AlertAdvisor().Evaluate(Snapshot(Counts((GameAlert.Unemployed, 36)), jobs)).Single();

            Assert.Equal(AlertKeys.JobsFixZone, card.FixKey);
            Assert.Equal(2200, card.Args[4]);
            Assert.Equal(2, ((IReadOnlyList<TextRef>)card.Args[5]).Count);
        }

        [Fact]
        public void BusinessesThatAskForNothingMakeTheFixATaxCut()
        {
            JobsSnapshot jobs = Market(3000, 800, new SectorJobs(0, 0f, 8f, 100), new SectorJobs(2, -10f, 14f, 100));

            Advice card = new AlertAdvisor().Evaluate(Snapshot(Counts((GameAlert.Unemployed, 36)), jobs)).Single();

            Assert.Equal(AlertKeys.JobsFixTax, card.FixKey);
            Assert.Equal(new TextRef(AlertKeys.Sector(2)), card.Args[5]);
            Assert.Equal(14, card.Args[6]);
            Assert.Equal(Rounding.Whole(AlertMath.JobsPerTaxPoint(2, 14f, 100000f, 20000f, 0f)), card.Args[7]);
        }

        [Fact]
        public void EnoughFreeJobsPointToTheRoads()
        {
            JobsSnapshot jobs = Market(500, 800, new SectorJobs(0, 30f, 8f, 100));

            Assert.Equal(AlertKeys.JobsFixRoute, new AlertAdvisor().Evaluate(Snapshot(Counts((GameAlert.Unemployed, 36)), jobs)).Single().FixKey);
        }

        [Fact]
        public void TheLandValueCardNamesTheWeakestPartOfTheWorstLot()
        {
            var spots = new List<AlertSpot> { new(GameAlert.LandValue, 7, 10f, 0f, 10f), new(GameAlert.LandValue, 8, 20f, 0f, 20f) };
            var lots = new List<AlertLot>
            {
                new() { LotIndex = 7, LandValue = 40f, Needed = 45f, Security = 70f, Air = 30f, Road = 60f },
                new() { LotIndex = 8, LandValue = 50f, Needed = 52f, Security = 10f, Air = 90f, Road = 90f },
            };

            Advice card = new AlertAdvisor().Evaluate(Snapshot(Counts((GameAlert.LandValue, 2)), null, spots, lots)).Single();

            Assert.Equal(AlertKeys.LandFixAir, card.FixKey);
            Assert.Equal(new TextRef(AlertKeys.PartAir), card.Args[3]);
            Assert.Equal(2, card.Places.Count);
            Assert.Equal(Severity.Critical, card.PlaceLevels[0]);
        }

        [Fact]
        public void WithoutTheSpotsTheCardsStillHaveTheNumbers()
        {
            Advice card = new AlertAdvisor().Evaluate(Snapshot(Counts((GameAlert.Flood, 4)))).Single();

            Assert.Empty(card.Places);
            Assert.Null(card.Target);
            Assert.Equal(4, card.Args[0]);
        }

        [Fact]
        public void NoAlertsNoCardsAndNoOtherAlertsCard()
        {
            Assert.Empty(new AlertAdvisor().Evaluate(Snapshot(Counts())));
            Assert.Empty(GameAlerts.Uncovered(Counts((GameAlert.Unemployed, 3), (GameAlert.Parking, 2), (GameAlert.Flood, 1))));
        }

        [Fact]
        public void TheCardTextsAreWrittenInEnglishAndSpanish()
        {
            JobsSnapshot jobs = Market(3000, 800, new SectorJobs(0, 30f, 8f, 100));
            Advice card = new AlertAdvisor().Evaluate(Snapshot(Counts((GameAlert.Unemployed, 36)), jobs)).Single();

            foreach (string language in new[] { "English", "Spanish" })
            {
                var formatter = new TextFormatter(new TestData.DictionarySource(LocFiles.Load(language + ".json")));
                formatter.SetLanguage(language);
                var texts = new AdviceTexts(formatter, new ProblemTexts(formatter), s => s.ToString());
                foreach (string text in new[] { texts.Title(card), texts.Cause(card), texts.Fix(card) })
                {
                    Assert.DoesNotContain("cityadvisor.", text);
                    Assert.DoesNotContain("{", text);
                }
            }
        }

        [Fact]
        public void NoTextHasATildeBeforeANumber()
        {
            foreach (string language in LocFiles.AllFiles())
            {
                Assert.DoesNotContain(LocFiles.Load(language).Values, v => v.Contains("~{"));
            }
        }
    }
}
