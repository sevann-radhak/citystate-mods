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
    /// <summary>Release 1.3.0, C5: the unemployment in one sentence, the growth card and the note of a small city.</summary>
    public class V130JobsTests
    {
        private static CitySnapshot Snapshot(int[] counts, JobsSnapshot jobs, int? population = 50000)
        {
            var city = new CityState
            {
                Population = population, GameAlerts = counts, Jobs = jobs,
                AlertSpots = new List<AlertSpot>(), AlertLots = new List<AlertLot>(),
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

        /// <summary>A market of 20 000 workers; the real rate is the jobless share; the shown rate is the game's own number.</summary>
        private static JobsSnapshot Market(int jobless, int free, float shown, float? real = null)
        {
            return new JobsSnapshot
            {
                Workforce = 20000, Jobless = jobless, Rate = real ?? 100f * jobless / 20000f, ShownRate = shown, FreeBusinessJobs = free,
                Sectors = new List<SectorJobs>(), ResidentialDemand = 10, LC = 100000, MC = 20000, UC = 0,
            };
        }

        private static IReadOnlyList<Advice> Cards(int[] counts, JobsSnapshot jobs, int? population = 50000)
        {
            return new AlertAdvisor().Evaluate(Snapshot(counts, jobs, population));
        }

        [Fact]
        public void TheCauseSaysHowManyFreeJobsThereArePer100Jobless()
        {
            Advice card = Cards(Counts((GameAlert.Unemployed, 36)), Market(3000, 800, 10f)).Single(a => a.Id == "alert|jobs");

            Assert.Equal(AlertKeys.JobsCause, card.CauseKey);
            Assert.Equal(27, card.Args[9]);   // 100 x 800 / 3000 = 26.7, rounded
        }

        [Fact]
        public void TheCauseSaysZeroWithNoJobless()
        {
            Advice card = Cards(Counts((GameAlert.Unemployed, 36)), Market(0, 800, 10f)).Single(a => a.Id == "alert|jobs");

            Assert.Equal(0, card.Args[9]);
        }

        [Fact]
        public void NoGrowthCardBelowEightPercent()
        {
            IReadOnlyList<Advice> cards = Cards(Counts(), Market(1580, 0, 7.9f));

            Assert.DoesNotContain(cards, a => a.Id == "jobs|growth");
        }

        [Fact]
        public void EightPercentIsAWatchCard()
        {
            Advice card = Cards(Counts(), Market(1600, 0, 8f)).Single(a => a.Id == "jobs|growth");

            Assert.Equal(Severity.Watch, card.Severity);
            Assert.Equal(AlertKeys.JobsGrowthTitle, card.TitleKey);
            Assert.Equal(AlertKeys.JobsCause, card.CauseKey);
            Assert.Equal(TextKeys.ConsequenceAlertJobs, card.ConsequenceKey);
            Assert.Equal(8, card.Args[0]);
            Assert.False(card.IsProblem);
        }

        [Fact]
        public void TwelvePercentIsAWarningCard()
        {
            Advice card = Cards(Counts(), Market(2400, 0, 12f)).Single(a => a.Id == "jobs|growth");

            Assert.Equal(Severity.Warning, card.Severity);
            Assert.Equal(AlertKeys.JobsStopTitle, card.TitleKey);
            Assert.True(card.IsProblem);
            Assert.True(card.IsCityProblem);
        }

        [Fact]
        public void NoGrowthCardWhenTheGameAlreadyGivesItsUnemploymentAlert()
        {
            IReadOnlyList<Advice> cards = Cards(Counts((GameAlert.Unemployed, 36)), Market(2400, 0, 12f));

            Assert.Contains(cards, a => a.Id == "alert|jobs");
            Assert.DoesNotContain(cards, a => a.Id == "jobs|growth");
        }

        [Fact]
        public void NoGrowthCardBelowTwoThousandResidents()
        {
            Assert.DoesNotContain(Cards(Counts(), Market(2400, 0, 12f), population: 1999), a => a.Id == "jobs|growth");
            Assert.Contains(Cards(Counts(), Market(2400, 0, 12f), population: 2000), a => a.Id == "jobs|growth");
        }

        [Fact]
        public void TheSmallCityNoteAppearsWhenTheTwoRatesDifferByTwoPoints()
        {
            // Shown 10 %, real 7.5 %: a city under 8 000 residents, the difference is 2.5 points.
            Advice card = Cards(Counts(), Market(1500, 0, 10f, 7.5f), population: 5000).Single(a => a.Id == "jobs|growth");

            Assert.Equal(AlertKeys.JobsNoteSmall, card.NoteKey);
            Assert.Equal(10, card.Args[10]);   // the shown rate
            Assert.Equal(8, card.Args[11]);    // the real rate, rounded (7.5 -> 8)
        }

        [Fact]
        public void TheSmallCityNoteAlsoGoesOnTheUnemploymentAlert()
        {
            Advice card = Cards(Counts((GameAlert.Unemployed, 36)), Market(3000, 800, 12f, 8f), population: 5000).Single(a => a.Id == "alert|jobs");

            Assert.Equal(AlertKeys.JobsNoteSmall, card.NoteKey);
        }

        [Fact]
        public void NoSmallCityNoteWhenTheRatesAreClose()
        {
            Advice card = Cards(Counts(), Market(1500, 0, 10f, 8.5f), population: 5000).Single(a => a.Id == "jobs|growth");

            Assert.Null(card.NoteKey);
        }

        [Fact]
        public void NoSmallCityNoteFromEightThousandResidents()
        {
            Advice card = Cards(Counts(), Market(1500, 0, 10f, 7f), population: 8000).Single(a => a.Id == "jobs|growth");

            Assert.Null(card.NoteKey);
        }

        [Fact]
        public void TheGrowthCardAndItsNoteReadInEnglishWithTheRightNumbers()
        {
            var formatter = new TextFormatter(new TestData.DictionarySource(LocFiles.Load("English.json")));
            var texts = new AdviceTexts(formatter, new ProblemTexts(formatter), _ => "Elementary School");
            Advice card = Cards(Counts(), Market(1500, 0, 10f, 7.5f), population: 5000).Single(a => a.Id == "jobs|growth");

            Assert.Equal("Unemployment 10%: the city grows more slowly", texts.Title(card));
            Assert.Equal("The game shows 10%. In a city with fewer than 8 000 residents it softens the number. The real unemployment is 8%.",
                texts.Note(card));
        }
    }
}
