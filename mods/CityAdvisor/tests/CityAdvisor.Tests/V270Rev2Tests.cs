using System.Collections.Generic;
using System.IO;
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
    // 2.7.0 review 2: the texts of the deficit card, as the player reads them, in every language.
    public class V270Rev2Tests
    {
        private static Advice Negative(double other)
        {
            var finance = new FinanceSnapshot
            {
                Balance = 1000, MonthlyCashFlow = -100, OtherModsIncome = other, TaxRevenue = 300, ServiceCosts = 400, AutoLoan = false,
                Taxes = new[] { new TaxLine(TaxClass.LowIncome, 5f, 300f) },
            };
            var state = new CityState { Population = 50000, Overview = new CityOverview { Finance = finance } };
            CityReport report = new CityAnalyzer(DiagnosisEngine.Default).Analyze(new BuildingSnapshot[0], state);
            return new FinanceAdvisor().Evaluate(new CitySnapshot(report, state, new Dictionary<CoverageService, ServiceNumbers>()))
                .Single(a => a.Id == "finance|negative");
        }

        [Theory]
        [InlineData(150)]   // covered
        [InlineData(50)]    // in part
        public void TheDeficitCardHasItsNumbersAndNoOpenArgumentInEveryLanguage(double other)
        {
            Advice card = Negative(other);
            foreach (string path in Directory.GetFiles(LocFiles.Folder(), "*.json"))
            {
                string file = Path.GetFileName(path);
                var formatter = new TextFormatter(new TestData.DictionarySource(LocFiles.Load(file)));
                var texts = new AdviceTexts(formatter, new ProblemTexts(formatter), _ => "-", v => "$" + (int)v);
                Assert.Contains("$100", texts.Title(card));                 // the loss of the city, never the money of the other mods
                Assert.Contains("$" + other, texts.Cause(card));
                string all = texts.Title(card) + texts.Cause(card) + texts.Fix(card) + texts.Note(card) + texts.Consequence(card);
                Assert.False(all.Contains('{') || all.Contains("cityadvisor."), file + ": " + all);
            }
        }
    }
}
