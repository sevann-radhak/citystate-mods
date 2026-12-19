using System.Collections.Generic;
using System.Linq;
using CityAdvisor.src.Core.Advising;
using CityAdvisor.src.Core.City;
using CityAdvisor.src.Core.Domain;
using CityAdvisor.src.Core.Localization;
using Xunit;

namespace CityAdvisor.Tests
{
    /// <summary>1.3.0: "1 month" and "less than 1 month", not "1 months" and "0 months".</summary>
    public class V130MonthsTests
    {
        private static string Render(string language, string key, int months)
        {
            var f = new TextFormatter(new TestData.DictionarySource(LocFiles.Load(language + ".json")));
            f.SetLanguage(language);
            return f.Get(MonthKeys.Of(key, months), months);
        }

        [Theory]
        [InlineData("Spanish", 0, "La caja y el préstamo automático duran menos de 1 mes.")]
        [InlineData("Spanish", 1, "La caja y el préstamo automático duran alrededor de 1 mes.")]
        [InlineData("Spanish", 2, "La caja y el préstamo automático duran unos 2 meses.")]
        [InlineData("English", 0, "Cash and automatic loan last less than 1 month.")]
        [InlineData("English", 1, "Cash and automatic loan last about 1 month.")]
        [InlineData("English", 2, "Cash and automatic loan last about 2 months.")]
        public void TheMonthsAgreeWithTheNumber(string language, int months, string expected)
        {
            Assert.Equal(expected, Render(language, TextKeys.MoneyMonthsAfter, months));
        }

        [Fact]
        public void TheFormsKeepTheOtherNumbersOfTheText()
        {
            foreach (string file in LocFiles.AllFiles())
            {
                Dictionary<string, string> values = LocFiles.Load(file);
                foreach (string key in MonthKeys.Keys.Where(k => k.EndsWith(HealthKeys.OneSuffix)))
                {
                    string plural = values[key.Substring(0, key.Length - HealthKeys.OneSuffix.Length)];
                    for (int i = 0; i < 9; i++)
                    {
                        Assert.Equal(plural.Contains("{" + i + "}"), values[key].Contains("{" + i + "}"));
                    }
                }
            }
        }

        [Fact]
        public void ABuildingThatFillsInOneMonthSaysOneMonth()
        {
            var f = new TextFormatter(new TestData.DictionarySource(LocFiles.Load("Spanish.json")));
            f.SetLanguage("Spanish");
            Assert.Equal(TextKeys.CauseFillingSoon, ProblemKeys.Cause(ProblemId.FillingSoon));
            Assert.Equal("Llenos en alrededor de 1 mes al ritmo actual.", new ProblemTexts(f).Cause(Diagnosis.Watch(ProblemId.FillingSoon, 1)));
        }

        [Fact]
        public void TheLossCardWithOneMonthOfCashUsesTheSingular()
        {
            var finance = new FinanceSnapshot { Balance = 150, MonthlyCashFlow = -100, ServiceCosts = 10 };
            var city = new CityState { Overview = new CityOverview { Finance = finance } };
            Advice card = new FinanceAdvisor().Evaluate(new CitySnapshot(null, city, new Dictionary<src.Core.Coverage.CoverageService, src.Core.Planning.ServiceNumbers>()))
                .Single(a => a.Id == "finance|negative");

            Assert.Equal(TextKeys.FinanceNegativeCause + HealthKeys.OneSuffix, card.CauseKey);
            Assert.Equal(TextKeys.ConsequenceFinanceNegative + HealthKeys.OneSuffix, card.ConsequenceKey);
        }
    }
}
