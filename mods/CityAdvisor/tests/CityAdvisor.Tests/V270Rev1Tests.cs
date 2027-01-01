using System.Collections.Generic;
using System.Linq;
using CityAdvisor.src.Core.Advising;
using CityAdvisor.src.Core.Analysis;
using CityAdvisor.src.Core.City;
using CityAdvisor.src.Core.Coverage;
using CityAdvisor.src.Core.Domain;
using CityAdvisor.src.Core.Localization;
using CityAdvisor.src.Core.Outside;
using CityAdvisor.src.Core.Transit;
using CityAdvisor.src.Core.Planning;
using CityAdvisor.src.Core.Rules;
using Xunit;

namespace CityAdvisor.Tests
{
    // 2.7.0 review 1: the other mods' money (C4), the covered deficit card and verdict, the achievements card rules.
    public class V270Rev1Tests
    {
        private static FinanceSnapshot Finance(double flow, double other, double costs = 100) => new()
        {
            Balance = 1000, MonthlyCashFlow = flow, OtherModsIncome = other, ServiceCosts = costs, AutoLoan = false,
        };

        private static List<Advice> Cards(FinanceSnapshot finance)
        {
            var state = new CityState { Population = 50000, Overview = new CityOverview { Finance = finance } };
            CityReport report = new CityAnalyzer(DiagnosisEngine.Default).Analyze(new BuildingSnapshot[0], state);
            return new FinanceAdvisor().Evaluate(new CitySnapshot(report, state, new Dictionary<CoverageService, ServiceNumbers>())).ToList();
        }

        private static StatusRow Row(string mod, string id, string kind, string name, string state = null, double? progress = null, int? month = null,
            double? money = null, double? total = null, MapPoint? at = null) =>
            new(mod, id, kind, name, null, state, month, null, money, progress, at, total);

        [Fact]
        public void TheCoveredDeficitCardKeepsTheNumbersAndPutsTheModsMoneyInTheCause()
        {
            Advice card = Assert.Single(Cards(Finance(-100, 150)).Where(a => a.Id == "finance|negative"));
            Assert.Equal(TextKeys.FinanceCovered, card.CauseKey);
            Assert.NotNull(card.CauseArgs);
            Assert.Single(card.CauseArgs);
            Assert.Equal(4, card.Args.Count);   // the loss, the months, the debt payment and interest: as the other branch
            Assert.Null(card.NoteKey);
        }

        [Fact]
        public void APartCoveredDeficitSaysSoAfterTheMonths()
        {
            Advice card = Assert.Single(Cards(Finance(-300, 50)).Where(a => a.Id == "finance|negative"));
            Assert.Equal(TextKeys.DemandFixLines, card.CauseKey);
            Assert.NotNull(card.CauseArgs);
        }

        [Fact]
        public void ACoveredDeficitIsADeficitNotUrgent()
        {
            FinanceSnapshot f = Finance(-100, 150);
            Assert.True(FinanceMath.CoveredByOtherMods(f));
            Assert.Equal(FinanceVerdict.Deficit, FinanceView.Verdict(f));
        }

        [Fact]
        public void OutsideIncomeTakesTheModTotalOrThePositiveMoney()
        {
            var total = new List<StatusRow> { Row("a", "mod", "mod", "A", total: 120), Row("a", "p", "path", "P", money: 500) };
            Assert.Equal(120.0, OutsideIncome.Of(total));   // the mod's total wins

            var sum = new List<StatusRow> { Row("b", "x", "path", "X", money: 30), Row("b", "y", "path", "Y", money: -10), Row("b", "z", "path", "Z", money: 20) };
            Assert.Equal(50.0, OutsideIncome.Of(sum));      // only the positive money

            var both = new List<StatusRow> { Row("a", "mod", "mod", "A", total: 100), Row("b", "x", "path", "X", money: 40) };
            Assert.Equal(140.0, OutsideIncome.Of(both));

            var negative = new List<StatusRow> { Row("c", "mod", "mod", "C", total: -80) };
            Assert.Equal(0.0, OutsideIncome.Of(negative));  // a negative total counts as 0

            Assert.Equal(0.0, OutsideIncome.Of(new List<StatusRow>()));
            Assert.Equal(0.0, OutsideIncome.Of(null));
        }

        [Fact]
        public void AnUnfinishedWorkNeverShowsOneHundredPercent()
        {
            var rows = new List<StatusRow>
            {
                Row("cc", "mod", "mod", "City Challenges"),
                Row("cc", "m1", "monument", "Dome", state: "building", progress: 0.996),
            };
            AchievementsPanel panel = AchievementsCard.Build(rows,
                (key, args) => key + ":" + string.Join(",", args.Select(a => a.ToString())), v => v.ToString());
            Assert.NotNull(panel);
            AchievementLine line = Assert.Single(panel.Lines);
            Assert.Contains("99", line.Text);
            Assert.DoesNotContain("100", line.Text);
        }

        [Fact]
        public void TheAchievementsCardUsesOnlyTheRowsOfItsOwnMod()
        {
            var rows = new List<StatusRow>
            {
                Row("other", "path", "path", "Foreign path", money: 999),
                Row("cc", "mod", "mod", "City Challenges"),
                Row("cc", "p", "path", "Own path", money: 5),
            };
            AchievementsPanel panel = AchievementsCard.Build(rows, (key, args) => key, v => v.ToString());
            Assert.NotNull(panel);
            Assert.DoesNotContain(panel.Lines, l => l.Text.Contains("Foreign"));
            Assert.Equal(1, panel.Lines.Count(l => l.Text.Contains("Own path")));
        }
    }
}
