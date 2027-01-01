using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using CityAdvisor.src.Core.Advising;
using CityAdvisor.src.Core.Analysis;
using CityAdvisor.src.Core.City;
using CityAdvisor.src.Core.Coverage;
using CityAdvisor.src.Core.Domain;
using CityAdvisor.src.Core.Localization;
using CityAdvisor.src.Core.Planning;
using CityAdvisor.src.Core.Rules;
using CityAdvisor.src.Core.Outside;
using CityAdvisor.src.Core.Transit;
using Xunit;

namespace CityAdvisor.Tests
{
    /// <summary>2.7.0 part C: the achievements card (C2), the fire row (C5) and the money of other mods (C4).</summary>
    public class V270AchievementsTests
    {
        private static StatusRow Row(string id, string kind, string name, string state = null, int? level = null, int? month = null,
            string benefit = null, double? money = null, double? progress = null, MapPoint? at = null, double? total = null, string mod = "cc") =>
            new(mod, id, kind, name, level, state, month, benefit, money, progress, at, total);

        private static string Text(string key, object[] args) => key + "(" + string.Join(",", args.Select(a => a?.ToString())) + ")";
        private static string Money(double v) => "$" + v.ToString("0", CultureInfo.InvariantCulture);

        private static readonly StatusRow Mod = Row("mod", "mod", "City Challenges");

        [Fact]
        public void NoModRowMeansNoCard()
        {
            Assert.Null(AchievementsCard.Build(new[] { Row("l", "level", "Level", level: 4) }, Text, Money));
            Assert.Null(AchievementsCard.Build(null, Text, Money));
        }

        [Fact]
        public void TheCardHasTheLevelMedalsPathAndBuildings()
        {
            var rows = new[]
            {
                Mod,
                Row("lvl", "level", "Mayor level title", level: 4),
                Row("med", "medal", "Gold 3, silver 1, bronze 0"),
                Row("path", "path", "Industry", benefit: "Better output", money: 1200),
                Row("bridge", "monument", "Bridge", state: "building", progress: 0.6),
            };
            AchievementsPanel card = AchievementsCard.Build(rows, Text, Money);
            Assert.Equal("City Challenges", card.Title);
            Assert.Equal(3, card.Lines.Count);
            Assert.Equal("cityadvisor.achievements.level(4,Mayor level title) · Gold 3, silver 1, bronze 0", card.Lines[0].Text);
            Assert.Equal("Industry. Better output · cityadvisor.achievements.money($1200)", card.Lines[1].Text);
            Assert.Equal("cityadvisor.achievements.building(Bridge,60)", card.Lines[2].Text);
        }

        [Fact]
        public void ABuildingWithoutProgressUsesThePlainWords()
        {
            AchievementsPanel card = AchievementsCard.Build(new[] { Mod, Row("tower", "landmark", "Tower", state: "building") }, Text, Money);
            Assert.Equal("cityadvisor.achievements.buildingPlain(Tower)", Assert.Single(card.Lines).Text);
            Assert.Null(Assert.Single(card.Lines).At);
        }

        [Fact]
        public void BuiltMonumentsCountOnceAndOneNameIsShownAsIs()
        {
            var rows = new[]
            {
                Mod,
                Row("faro", "monument", "Lighthouse", state: "done", month: 10),
                Row("faro", "monument", "Lighthouse", state: "done", month: 10),   // the same id: counted once
                Row("pyr", "landmark", "Pyramid", state: "done", month: 12, at: new MapPoint(1f, float.NaN, 2f)),
                Row("arch", "landmark", "Arch", state: "done", month: 20, at: new MapPoint(3f, 4f, 5f)),
            };
            AchievementsPanel card = AchievementsCard.Build(rows, Text, Money);
            Assert.Equal("Lighthouse", card.Lines[0].Text);
            Assert.Equal("cityadvisor.achievements.landmarks(2)", card.Lines[1].Text);
            // Two landmarks built: the click goes to the one built last (the largest month)
            Assert.Equal(new MapPoint(3f, 4f, 5f), card.Lines[1].At);
        }

        [Fact]
        public void ALineWithoutAPlaceIsNotAButton()
        {
            AchievementsPanel card = AchievementsCard.Build(new[] { Mod, Row("path", "path", "Industry", money: 10) }, Text, Money);
            Assert.Null(card.Lines.Single().At);
        }

        [Fact]
        public void AnOnlyMedalOrLevelIsEnoughForTheFirstLine()
        {
            AchievementsPanel card = AchievementsCard.Build(new[] { Mod, Row("med", "medal", "Gold 1") }, Text, Money);
            Assert.Equal("Gold 1", Assert.Single(card.Lines).Text);
        }

        [Fact]
        public void UncoveredFireIsTheNameOfItsRowOnly()
        {
            Assert.Equal("Old Mill", AchievementsCard.UncoveredFire(new[] { Row("uncovered", "fire", "Old Mill", mod: "fd") }));
            Assert.Null(AchievementsCard.UncoveredFire(new[] { Row("other", "fire", "Other", mod: "fd") }));
            Assert.Null(AchievementsCard.UncoveredFire(null));
        }

        private static FinanceSnapshot Finance(double flow, double other = 0.0, double balance = 1000) => new()
        {
            Balance = balance, MonthlyCashFlow = flow, OtherModsIncome = other, AutoLoan = false,
        };

        [Fact]
        public void TheMoneyOfOtherModsCoversTheDeficitWithoutMonths()
        {
            Assert.True(FinanceMath.CoveredByOtherMods(Finance(-100, 150)));
            Assert.Null(FinanceMath.MonthsOfCash(Finance(-100, 150)));
            Assert.False(FinanceMath.CoveredByOtherMods(Finance(-100, 50)));   // still short: months, as before
            Assert.Equal(20, FinanceMath.MonthsOfCash(Finance(-100, 50)));     // 1000 / 50
            Assert.False(FinanceMath.CoveredByOtherMods(Finance(-100)));
            Assert.False(FinanceMath.CoveredByOtherMods(Finance(50, 500)));     // no deficit to cover
            Assert.False(FinanceMath.CoveredByOtherMods(Finance(-100, 150) with { Provisional = true }));
        }

        [Fact]
        public void TheGameFlowItselfIsNotChanged()
        {
            Assert.Equal(-100.0, Finance(-100, 150).MonthlyCashFlow);
        }

        private static List<Advice> Cards(FinanceSnapshot finance)
        {
            var state = new CityState { Overview = new CityOverview { Finance = finance } };
            CityReport report = new CityAnalyzer(DiagnosisEngine.Default).Analyze(new BuildingSnapshot[0], state);
            return new FinanceAdvisor().Evaluate(new CitySnapshot(report, state, new Dictionary<CoverageService, ServiceNumbers>())).ToList();
        }

        [Fact]
        public void ACoveredDeficitIsAWatchCardAndNotAWarning()
        {
            // Balance 100 and a deficit of 100 would be a warning (1 month) without the other mods' money.
            Advice card = Assert.Single(Cards(Finance(-100, 150, balance: 100)).Where(a => a.TitleKey == TextKeys.FinanceNegativeTitle));
            Assert.Equal(Severity.Watch, card.Severity);
            Advice plain = Assert.Single(Cards(Finance(-100, 0, balance: 100)).Where(a => a.TitleKey == TextKeys.FinanceNegativeTitle));
            Assert.Equal(Severity.Warning, plain.Severity);
        }

        [Fact]
        public void ANegativeFlowWithoutOtherModsKeepsItsCard()
        {
            Advice card = Assert.Single(Cards(Finance(-100)).Where(a => a.TitleKey == TextKeys.FinanceNegativeTitle));
            Assert.Equal(Severity.Watch, card.Severity);   // 10 months of cash: 6 or more is a watch, as before
        }
    }
}
