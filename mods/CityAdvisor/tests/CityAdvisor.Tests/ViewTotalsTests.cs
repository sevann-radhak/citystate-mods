using System.Collections.Generic;
using System.Linq;
using CityAdvisor.src.Core.Analysis;
using CityAdvisor.src.Core.Domain;
using CityAdvisor.src.Core.Localization;
using Xunit;

namespace CityAdvisor.Tests
{
    /// <summary>Cost, workers and vacancies of the header: they follow the filter.</summary>
    public class ViewTotalsTests
    {
        private static BuildingReport Building(Category category, float workers, float jobs, float cost, bool open = true)
        {
            var snapshot = new BuildingSnapshot
            {
                Category = category, IsBuilt = true, IsOpen = open, Workers = workers, Jobs = jobs, MonthlyCost = cost,
            };
            return new BuildingReport(snapshot, 1, Diagnosis.Ok, 0.5f);
        }

        private static readonly BuildingReport[] City =
        {
            Building(Category.Education, 8f, 10f, 100f),
            Building(Category.Education, 12f, 10f, 200f),          // More workers than jobs hides no vacancy elsewhere
            Building(Category.Health, 0f, 5f, 50f),
            Building(Category.Health, 0f, 40f, 7f, open: false),   // Closed: it looks for nobody
        };

        private static ViewTotals Totals(params Category[] categories)
        {
            return ViewTotals.Of(new ViewFilter(categories, null, BuildingFilter.All).Buildings(City));
        }

        [Fact]
        public void WithoutAFilterTheTotalsAreOfTheWholeCity()
        {
            ViewTotals all = Totals();

            Assert.Equal(357f, all.Cost);
            Assert.Equal(20f, all.Workers);
            Assert.Equal(25f, all.Jobs);
            Assert.Equal(7f, all.Vacancies);
            Assert.Equal(18f, all.Filled);   // 8 + 10 + 0: the two extra workers fill no other job
            Assert.Equal(all.Jobs, all.Filled + all.Vacancies);
            Assert.Equal(2f, all.Extra);
            Assert.Equal(all.Workers, all.Filled + all.Extra);
        }

        [Fact]
        public void TheTotalsFollowTheFilter()
        {
            Assert.Equal(300f, Totals(Category.Education).Cost);
            Assert.Equal(2f, Totals(Category.Education).Vacancies);
            Assert.Equal(57f, Totals(Category.Health).Cost);
            Assert.Equal(5f, Totals(Category.Health).Vacancies);
            Assert.Equal(0f, Totals(Category.Nature).Cost);
        }

        [Fact]
        public void TheStaffLineHidesWhatIsZero()
        {
            var texts = new InsightTexts(new TextFormatter(new TestData.DictionarySource(new Dictionary<string, string>
            {
                [TextKeys.PanelStaff] = "Workers: {0} for {1} jobs",
                [TextKeys.PanelStaffVacant] = "{0} unfilled",
                [TextKeys.PanelStaffExtra] = "{0} extra",
            })));

            Assert.Equal("Workers: 20 for 25 jobs · 7 unfilled · 2 extra", texts.Staff(ViewTotals.Of(City)));
            Assert.Equal("Workers: 8 for 10 jobs · 2 unfilled", texts.Staff(ViewTotals.Of(City.Take(1))));
            Assert.Equal("Workers: 12 for 10 jobs · 2 extra", texts.Staff(ViewTotals.Of(City.Skip(1).Take(1))));
            Assert.Equal("Workers: 10 for 10 jobs", texts.Staff(ViewTotals.Of(new[] { Building(Category.Health, 10f, 10f, 1f) })));
        }

        [Theory]
        [InlineData("Spanish.json", "Personal de servicios: 20 · Puestos: 25 · Faltan 7 · Sobran 2", "Faltan:", "Sobran:", "Coste mensual")]
        [InlineData("English.json", "Service staff: 20 · Jobs: 25 · 7 missing · 2 extra", "Missing:", "Extra:", "Monthly cost")]
        public void TheHelpExplainsTheWordsOfTheLine(string file, string line, string missing, string extra, string cost)
        {
            Dictionary<string, string> loc = LocFiles.Load(file);
            var texts = new InsightTexts(new TextFormatter(new TestData.DictionarySource(loc)));

            Assert.Equal(line, texts.Staff(ViewTotals.Of(City)));
            Assert.Contains(missing, loc[TextKeys.PanelStaffTooltip]);
            Assert.Contains(extra, loc[TextKeys.PanelStaffTooltip]);
            Assert.Contains(cost, loc[TextKeys.PanelCostTooltip]);
        }

        [Fact]
        public void VacanciesOfOneBuildingAreNeverNegative()
        {
            Assert.Equal(new[] { 2f, 0f, 5f, 0f }, City.Select(ViewTotals.VacanciesOf));
        }
    }
}
