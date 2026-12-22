using System.Collections.Generic;
using System.Linq;
using CityAdvisor.src.Core.Advising;
using CityAdvisor.src.Core.Analysis;
using CityAdvisor.src.Core.City;
using CityAdvisor.src.Core.Coverage;
using CityAdvisor.src.Core.Domain;
using CityAdvisor.src.Core.Localization;
using CityAdvisor.src.Core.Outcomes;
using CityAdvisor.src.Core.Planning;
using CityAdvisor.src.Core.Rules;
using Xunit;

namespace CityAdvisor.Tests
{
    /// <summary>Release 1.1.0: usage bands, the game's EXPAND rule, Expenses ("wasted money"), and the shown numbers.</summary>
    public class V110Tests
    {
        private static readonly DiagnosisEngine Engine = DiagnosisEngine.Default;

        private static BuildingSnapshot Make(float users = 50f, float capacity = 100f, bool? canExpand = null, float expandCapacity = 0f,
            float expandPrice = 0f, bool canAfford = true, float funding = 100f, float ppu = 1f, int lot = 0,
            Category category = Category.Education, bool open = true, bool fleet = false, bool subscribers = false,
            float blockCapacity = 0f, float expected = 0f, CoverageService? service = null, UsageTrend? trend = null)
        {
            return new BuildingSnapshot
            {
                LotIndex = lot,
                Category = category,
                Service = service,
                TypeName = "School",
                IsBuilt = true,
                IsOpen = open,
                IsFleet = fleet,
                Users = users,
                Capacity = capacity,
                ExpectedCapacity = expected,
                Workers = 10f,
                Jobs = 10f,
                FundingPercent = funding,
                Floors = 1,
                MaxFloors = 3,
                GameCanExpand = canExpand,
                ExpandCapacity = expandCapacity,
                ExpandPrice = expandPrice,
                CanAffordExpand = canAfford,
                PeoplePerUnit = ppu,
                HasSubscribers = subscribers,
                BlockCapacity = blockCapacity,
                Trend = trend ?? UsageTrend.Unknown,
            };
        }

        private static ProblemTexts Texts(string language = "English")
        {
            var f = new TextFormatter(new TestData.DictionarySource(LocFiles.Load(language + ".json")));
            f.SetLanguage(language);
            return new ProblemTexts(f, v => "$" + Rounding.Whole(v));
        }

        private static CityReport Analyze(CityState city, params BuildingSnapshot[] buildings) =>
            new CityAnalyzer(Engine).Analyze(buildings, city);

        // ---------- 1. Bands ----------

        [Theory]
        [InlineData(96f, ProblemId.NearlyFull, Severity.Warning)]
        [InlineData(100f, ProblemId.Full, Severity.Warning)]
        [InlineData(119f, ProblemId.Full, Severity.Warning)]
        [InlineData(120f, ProblemId.OverCapacity, Severity.Critical)]
        public void TheUsageBandsAreNearlyFullFullAndSaturated(float users, ProblemId problem, Severity severity)
        {
            Diagnosis d = Engine.Diagnose(Make(users, 100f), TestData.Calm());

            Assert.Equal(problem, d.Problem);
            Assert.Equal(severity, d.Severity);
        }

        // ---------- 2. The game's expansion rule ----------

        [Fact]
        public void WithoutTheGameAnswerTheOldRuleStillApplies()
        {
            Assert.True(Make().CanExpand);   // Floors 1 of 3
            Assert.False(new BuildingSnapshot { Floors = 3, MaxFloors = 3 }.CanExpand);
        }

        [Theory]
        [InlineData(96f)]    // NearlyFull
        [InlineData(105f)]   // Full
        [InlineData(130f)]   // OverCapacity
        public void WhenTheGameSaysNoExpandTheDiagnosisCannotExpand(float users)
        {
            BuildingSnapshot b = Make(users, 100f, canExpand: false);

            Assert.False(b.CanExpand);
            Assert.False(Engine.Diagnose(b, TestData.Calm()).CanExpand);
        }

        [Fact]
        public void FillingSoonFollowsTheGameAnswerToo()
        {
            var trend = new UsageTrend(true, 0.1f, 2);
            Assert.False(Engine.Diagnose(Make(70f, 100f, canExpand: false, trend: trend), TestData.Calm()).CanExpand);
            Assert.True(Engine.Diagnose(Make(70f, 100f, canExpand: null, trend: trend), TestData.Calm()).CanExpand);
        }

        [Fact]
        public void FillingSoonAsAWarningHasAMaximumSizeFix()
        {
            var trend = new UsageTrend(true, 0.1f, 2);
            Diagnosis d = Engine.Diagnose(Make(70f, 100f, canExpand: false, trend: trend), TestData.Calm());

            Assert.Equal(ProblemId.FillingSoon, d.Problem);
            Assert.Equal("It is at maximum size. Plan another building now.", Texts().Fix(d));
        }

        // ---------- 3. Fix texts ----------

        [Theory]
        [InlineData(96f, "It is at maximum size. Plan another building near it.")]
        [InlineData(105f, "It is at maximum size. Build another building near it.")]
        public void WithoutExpandTheFixIsAnotherBuilding(float users, string expected)
        {
            Assert.Equal(expected, Texts().Fix(Engine.Diagnose(Make(users, 100f, canExpand: false), TestData.Calm())));
        }

        [Fact]
        public void TheFixSaysWhatExpandGivesAndCosts()
        {
            Diagnosis d = Engine.Diagnose(Make(105f, 100f, canExpand: true, expandCapacity: 150f, expandPrice: 1234f, expected: 100f), TestData.Calm());

            Assert.Equal(50f, d.ExpandPlaces);
            Assert.Equal("Use EXPAND in the inspector. EXPAND gives +50 places for $1234 (about +$0/month).", Texts().Fix(d));
        }

        [Fact]
        public void TheFixSaysWhenTheCashCannotPayExpand()
        {
            Diagnosis d = Engine.Diagnose(Make(130f, 100f, canExpand: true, expandCapacity: 200f, expandPrice: 500f, canAfford: false), TestData.Calm());

            Assert.EndsWith("You cannot pay for EXPAND now.", Texts().Fix(d));
        }

        [Fact]
        public void TheFundingHintFollowsEveryCapacityFix()
        {
            Diagnosis d = Engine.Diagnose(Make(96f, 100f, canExpand: false, funding: 80f), TestData.Calm());

            Assert.EndsWith("Raise funding (now 80%, about +$0/month).", Texts().Fix(d));
        }

        // ---------- 4. Groups ----------

        [Fact]
        public void AGroupWithOneBuildingAtMaximumSizeSaysSo()
        {
            CityReport report = Analyze(TestData.Calm(), Make(97f, 100f, canExpand: true, lot: 1), Make(98f, 100f, canExpand: false, lot: 2));
            ProblemGroup group = report.Problems.Single(g => g.Problem == ProblemId.NearlyFull);

            Assert.EndsWith("1 of them are at maximum size.", Texts().Fix(group));
        }

        [Fact]
        public void AGroupWhereNoneCanExpandHasOnlyTheMaximumSizeFix()
        {
            CityReport report = Analyze(TestData.Calm(), Make(97f, 100f, canExpand: false, lot: 1), Make(98f, 100f, canExpand: false, lot: 2));
            ProblemGroup group = report.Problems.Single(g => g.Problem == ProblemId.NearlyFull);

            Assert.Equal("It is at maximum size. Plan another building near it.", Texts().Fix(group));
        }

        [Fact]
        public void AGroupOfTwoGivesTheTotalAndTheFullestBuilding()
        {
            CityReport report = Analyze(TestData.Calm(), Make(110f, 100f, lot: 1), Make(104f, 100f, lot: 2));
            ProblemGroup group = report.Problems.Single(g => g.Problem == ProblemId.Full);

            Assert.Equal(2, group.Buildings.Count);
            Assert.Equal("Total: 214 users for 200 places (107%). Most full: School #1 at 110%.", Texts().Cause(group));
        }

        // ---------- 5. Expenses ----------

        [Fact]
        public void AnOversizedBuildingWithSubscribersIsWastedMoney()
        {
            Diagnosis d = Engine.Diagnose(Make(10f, 200f, subscribers: true, blockCapacity: 20f, expected: 200f), TestData.Calm());

            Assert.Equal(ProblemId.Expenses, d.Problem);
            Assert.Equal(Severity.Warning, d.Severity);
        }

        [Fact]
        public void ExpensesNeedSubscribersAnOpenServiceBuildingAndNoDepot()
        {
            BuildingSnapshot noSubscribers = Make(10f, 200f, subscribers: false, blockCapacity: 20f, expected: 200f);
            BuildingSnapshot closed = Make(10f, 200f, open: false, subscribers: true, blockCapacity: 20f, expected: 200f);
            BuildingSnapshot utility = Make(10f, 200f, category: Category.Energy, subscribers: true, blockCapacity: 20f, expected: 200f);
            BuildingSnapshot depot = Make(10f, 200f, category: Category.Transport, fleet: true, subscribers: true, blockCapacity: 20f, expected: 200f);

            foreach (BuildingSnapshot b in new[] { noSubscribers, closed, utility, depot })
            {
                Assert.NotEqual(ProblemId.Expenses, Engine.Diagnose(b, TestData.Calm()).Problem);
            }
        }

        [Fact]
        public void ExpensesStopAtAQuarterOfTheCapacity()
        {
            // 30 + 20 = 50 = a quarter of 200: not below it.
            Assert.NotEqual(ProblemId.Expenses, Engine.Diagnose(Make(30f, 200f, subscribers: true, blockCapacity: 20f, expected: 200f), TestData.Calm()).Problem);
        }

        // ---------- 6. Network expenses ----------

        private static CityState Network(float load, float capacity) => new CityState
        {
            PowerLoad = load,
            NetworkUse = new Dictionary<Category, (float Consumption, float Capacity)> { [Category.Energy] = (load * capacity, capacity) },
        };

        private static BuildingSnapshot Plant() => Make(0f, 0f, category: Category.Energy, blockCapacity: 100f);

        [Fact]
        public void ALargeEmptyNetworkIsWastedMoney()
        {
            CityReport report = Analyze(Network(0.1f, 1000f), Plant());
            ProblemGroup group = report.Problems.Single(g => g.Problem == ProblemId.NetworkExpenses);

            // 1.3.2: the only building of the network: nothing to do but grow, so it is a Watch.
            Assert.Equal(Severity.Watch, group.Severity);
            Assert.False(group.IsNetwork);
            Assert.Equal(Severity.Watch, report.Categories[(int)Category.Energy].Level);

            CityReport two = Analyze(Network(0.1f, 1000f), Plant(), Plant());
            Assert.Equal(Severity.Warning, two.Problems.Single(g => g.Problem == ProblemId.NetworkExpenses).Severity);
        }

        [Fact]
        public void ANetworkWithMoreLoadIsNotWastedMoney()
        {
            // 0.2 + 100 / 1000 = 0.3: above the quarter.
            Assert.DoesNotContain(Analyze(Network(0.2f, 1000f), Plant()).Problems, g => g.Problem == ProblemId.NetworkExpenses);
        }

        [Fact]
        public void ANetworkWithNoUseYetAfterALoadIsNotWastedMoney()
        {
            // 1.3.0: just after a load the game gives 0 use while people live in the city: wait for the data.
            CityState loading = new CityState
            {
                Population = 65259,
                NetworkUse = new Dictionary<Category, (float Consumption, float Capacity)> { [Category.Energy] = (0f, 1000f) },
            };
            Assert.DoesNotContain(Analyze(loading, Plant()).Problems, g => g.Problem == ProblemId.NetworkExpenses);

            // A city with no people and an empty network still gets the card ("normal at the start").
            Assert.Contains(Analyze(Network(0f, 1000f), Plant()).Problems, g => g.Problem == ProblemId.NetworkExpenses);
        }

        [Fact]
        public void ANetworkWithoutCapacityIsNotWastedMoney()
        {
            Assert.DoesNotContain(Analyze(Network(0.1f, 0f), Plant()).Problems, g => g.Problem == ProblemId.NetworkExpenses);
        }

        [Fact]
        public void TheNetworkExpensesGroupHasItsOwnTexts()
        {
            ProblemGroup group = Analyze(Network(0.1f, 1000f), Plant()).Problems.Single(g => g.Problem == ProblemId.NetworkExpenses);
            ProblemTexts texts = Texts();

            Assert.Equal("1 of Energy: network too large", texts.Title(group));
            Assert.Equal("The network uses only 10% of its capacity. The game marks these buildings as wasted money.", texts.Cause(group));
        }

        // ---------- 7. One card for one fact ----------

        private static readonly ServiceNumbers Numbers = new()
        {
            CapacityPerWorker = 5f, WorkersPerBlock = 10f, CostPerWorker = 2f, CostPerLot = 100f,
        };

        private static List<Advice> Advise(CityState state, BuildingSnapshot[] buildings, IReadOnlyList<LotNeedSnapshot> lots = null)
        {
            CityReport report = new CityAnalyzer(Engine).Analyze(buildings, state, lots ?? new LotNeedSnapshot[0]);
            var services = System.Enum.GetValues(typeof(CoverageService)).Cast<CoverageService>().ToDictionary(s => s, _ => Numbers);
            return new ServicesAdvisor().Evaluate(new CitySnapshot(report, state, services)).ToList();
        }

        [Fact]
        public void TheOversupplyCardStepsAsideForTheExpensesCard()
        {
            BuildingSnapshot b = Make(10f, 1000f, subscribers: true, blockCapacity: 50f, expected: 1000f, service: CoverageService.Elementary);
            var lots = new[] { new LotNeedSnapshot(0, true, 0f, 0f, 0f, new[] { new ServiceNeed(CoverageService.Elementary, 10f, 0, 50f) }) };
            CityState state = new() { Population = 100000 };

            List<Advice> cards = Advise(state, new[] { b }, lots);

            Assert.DoesNotContain(cards, a => a.TitleKey == AdviceKeys.OversupplyTitle);
            Assert.Contains(cards, a => a.Group != null && a.Group.Problem == ProblemId.Expenses);
        }

        [Fact]
        public void WithoutSubscribersTheOversupplyCardStays()
        {
            BuildingSnapshot b = Make(10f, 1000f, subscribers: false, blockCapacity: 50f, expected: 1000f, service: CoverageService.Elementary);
            var lots = new[] { new LotNeedSnapshot(0, true, 0f, 0f, 0f, new[] { new ServiceNeed(CoverageService.Elementary, 10f, 0, 50f) }) };

            Assert.Contains(Advise(new CityState { Population = 100000 }, new[] { b }, lots), a => a.TitleKey == AdviceKeys.OversupplyTitle);
        }

        [Fact]
        public void ImproveAtMaximumSizeUsesTheNoExpandFix()
        {
            // One building well above 150 % that cannot expand and has a free place elsewhere: improve it, do not expand.
            BuildingSnapshot full = Make(300f, 100f, canExpand: false, lot: 0, service: CoverageService.Elementary, funding: 50f);
            BuildingSnapshot free = Make(100f, 150f, canExpand: false, lot: 1, service: CoverageService.Elementary);
            var lots = new[] { new LotNeedSnapshot(0, true, 0f, 0f, 0f, new[] { new ServiceNeed(CoverageService.Elementary, 10f, 0, 50f) }) };

            List<Advice> cards = Advise(new CityState { Population = 100000 }, new[] { full, free }, lots);

            Advice shortage = cards.Single(a => a.Id == "services|Elementary|shortage");
            Assert.Equal(AdviceKeys.FixImproveNoExpand, shortage.FixKey);
        }

        // ---------- 8. Game alerts ----------

        [Fact]
        public void TheExpensesAlertIsCoveredByTheMod()
        {
            int[] counts = new int[(int)GameAlert.Expenses + 1];
            counts[(int)GameAlert.Expenses] = 5;

            Assert.DoesNotContain(GameAlerts.Uncovered(counts), x => x.Alert == GameAlert.Expenses);
        }

        // ---------- 9. Security ----------

        [Fact]
        public void TheGenericSecurityCardKeepsTheGameFix()
        {
            int[] counts = new int[(int)GameAlert.Security + 1];
            counts[(int)GameAlert.Security] = 4;

            Advice card = ServicesAdvisor.GameAlertAdvice(counts, new Advice[0]).Single(a => a.Category == Category.Security);

            Assert.Equal(HealthKeys.GameAlertFix(GameAlert.Security), card.FixKey);
        }

        // ---------- 10. People per unit ----------

        [Fact]
        public void ThePeoplePerUnitChangesTheShownNumbersNotTheUsage()
        {
            BuildingSnapshot b = Make(19f, 20f, ppu: 300f, category: Category.Health);
            CityReport report = Analyze(TestData.Calm(), b);
            BuildingReport r = report.Buildings.Single();

            Assert.Equal(0.95f, r.Usage);
            Assert.Equal(ProblemId.NearlyFull, r.Diagnosis.Problem);
            Assert.Equal("5700 of 6000 places used.", Texts().Cause(r.Diagnosis).Replace(",", string.Empty));
        }

        // ---------- 11. The overview reaches the report ----------

        [Fact]
        public void TheReportKeepsTheOverviewOfTheCity()
        {
            var overview = new CityOverview { Finance = new FinanceSnapshot { Balance = 5 } };

            CityReport report = Analyze(new CityState { Overview = overview });

            Assert.Same(overview, report.Overview);
        }

        // ---------- 12. The planner follows the game's EXPAND rule ----------

        [Theory]
        [InlineData(true, ServiceAction.Expand)]
        [InlineData(false, ServiceAction.Wait)]
        public void AFullBuildingIsExpandedOnlyWhenTheGameAllowsIt(bool canExpand, ServiceAction expected)
        {
            BuildingSnapshot b = Make(150f, 100f, canExpand: canExpand, lot: 1, service: CoverageService.Elementary);
            CityReport report = Analyze(TestData.Calm(), b);
            CapacityBalance balance = CapacityBalance.Of(CoverageService.Elementary, report.Buildings, new LotNeedSnapshot[0], Numbers);

            ServiceDecision decision = ServicePlanner.Decide(balance, new LotNeedSnapshot[0], Numbers, 0f);

            Assert.Equal(expected, decision.Action);
        }

        // ---------- Localization of the new keys ----------

        [Theory]
        [InlineData("English")]
        [InlineData("Spanish")]
        public void TheNewProblemKeysHaveTexts(string language)
        {
            ProblemTexts texts = Texts(language);
            Diagnosis expenses = Diagnosis.Warning(ProblemId.Expenses, 10, 200);
            Diagnosis full = Diagnosis.Warning(ProblemId.Full, 100, 100, 100);

            Assert.DoesNotContain("cityadvisor.", texts.Cause(expenses));
            Assert.DoesNotContain("cityadvisor.", texts.Cause(full));
            Assert.DoesNotContain("cityadvisor.", texts.Status(expenses));
        }
    }
}
