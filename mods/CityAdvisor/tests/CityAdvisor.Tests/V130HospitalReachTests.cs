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
    /// <summary>1.3.0: the health card switches on only the hospitals near the homes; "1 month" in the singular.</summary>
    public class V130HospitalReachTests
    {
        private static readonly ServiceNumbers Numbers = new()
        {
            CostPerWorker = 10f,
            CostPerLot = 100f,
            FundingPercent = 100f,
            WageIndex = 1.5f,
            WorkersPerBlock = 20f,
            CapacityPerWorker = 1f,
        };

        private static BuildingSnapshot OffHospital(int lot, float x, float jobs = 124f)
        {
            BuildingSnapshot b = TestData.Open(Category.Health, 0f, 0f);
            return new BuildingSnapshot
            {
                LotIndex = lot,
                Category = Category.Health,
                TypeName = "Hospital",
                IsBuilt = true,
                IsOpen = false,
                Capacity = b.Capacity,
                Workers = 0f,
                X = x,
                Jobs = jobs,
                BuildingBudget = 100f,
                Service = CoverageService.Hospital,
                Floors = 1,
                MaxFloors = 3,
            };
        }

        private static HomeHealthInput Home(int lot, float x) => new()
        {
            LotIndex = lot,
            X = x,
            Residents = 4,
            HasHospital = false,
            HospitalQuality = 10f,
            CommuteHospital = 20f,
            ParksNature = 30f,
            AirQuality = 40f,
            Quietness = 40f,
        };

        private static (Advice Card, CitySnapshot City) HealthCard(IEnumerable<HomeHealthInput> homes, params BuildingSnapshot[] buildings)
        {
            CityState state = new() { Population = 22500, Homes = homes.ToArray() };
            CityReport report = new CityAnalyzer(DiagnosisEngine.Default).Analyze(buildings, state);
            var services = new Dictionary<CoverageService, ServiceNumbers> { [CoverageService.Hospital] = Numbers };
            var city = new CitySnapshot(report, state, services);
            return (new ServicesAdvisor().Evaluate(city).Single(a => a.Id == "outcomes|health"), city);
        }

        private static AdviceTexts Texts(string language)
        {
            var f = new TextFormatter(new TestData.DictionarySource(LocFiles.Load(language + ".json")));
            f.SetLanguage(language);
            return new AdviceTexts(f, new ProblemTexts(f), s => s.ToString(), v => "$" + Rounding.Whole(v));
        }

        [Fact]
        public void OnlyTheOffHospitalsNearTheHomesAreSwitchedOnAndTheFarHomesKeepTheBuildStep()
        {
            // 323 homes near two off hospitals (x 0 and 300), 154 homes far (x 3000). Three more off hospitals are far from all.
            List<HomeHealthInput> homes = Enumerable.Range(0, 323).Select(i => Home(1000 + i, 100f + (i % 200)))
                .Concat(Enumerable.Range(0, 154).Select(i => Home(2000 + i, 3000f + (i % 50))))
                .ToList();
            (Advice card, CitySnapshot city) = HealthCard(homes,
                OffHospital(1, 0f), OffHospital(2, 300f, 60f), OffHospital(3, 9000f), OffHospital(4, 9500f), OffHospital(5, -9000f));

            Assert.Equal(5, ServicesAdvisor.SwitchedOff(city, CoverageService.Hospital).Count);
            (int count, float monthly, int reached) = ServicesAdvisor.HospitalsToSwitchOn(city, card.Places);
            Assert.Equal(1, count);            // both reach all 323: the cheaper one (60 jobs) is enough
            Assert.Equal(323, reached);
            Assert.Equal(BuildingAdvisor.SwitchOnCost(60f, 100f, Numbers), monthly, 1);

            Assert.Equal(TextKeys.SwitchOnOneHospital, card.FixFirst[0].Key);
            Assert.Equal(323, card.FixFirst[0].Args[1]);
            Assert.Equal(monthly, card.FirstMonthly.Value, 1);
            Assert.Null(card.FixAfter);          // not compared with the cost of all 5 hospitals
            Assert.NotEqual(HealthKeys.Fix(HealthCause.NoHospital), card.FixKey);
            Assert.Contains(card.FixKey, new[] { TextKeys.HealthFixSwitchOnFirst, TextKeys.HealthFixSwitchOnThenBuild });

            string fix = Texts("English").Fix(card);
            Assert.Contains("near 323 of these homes", fix);
            Assert.DoesNotContain("more hospitals", fix);   // the second one adds no home
            Assert.DoesNotContain("cityadvisor.", fix);
        }

        [Fact]
        public void WithNoOffHospitalNearTheHomesNothingIsSwitchedOnByReach()
        {
            List<HomeHealthInput> homes = Enumerable.Range(0, 10).Select(i => Home(1000 + i, 0f)).ToList();
            (Advice card, CitySnapshot city) = HealthCard(homes, OffHospital(1, 5000f));
            Assert.Equal(0, ServicesAdvisor.HospitalsToSwitchOn(city, card.Places).Count);
            Assert.NotEqual(TextKeys.SwitchOnOneHospital, card.FixFirst?.FirstOrDefault()?.Key);
        }

        [Fact]
        public void TheGoalStepCostsTheSameAsTheHealthCardFirstStep()
        {
            List<HomeHealthInput> homes = Enumerable.Range(0, 20).Select(i => Home(1000 + i, 50f)).ToList();
            (Advice card, _) = HealthCard(homes, OffHospital(1, 0f));
            CoachCost cost = GoalCoach.CostOf(new[] { card }, Category.Health);
            Assert.Equal(CoachCostKind.Monthly, cost.Kind);
            Assert.Equal(card.FirstMonthly.Value, cost.Amount, 1);
        }

        [Theory]
        [InlineData("English", 1, "about 1 month.")]
        [InlineData("English", 2, "about 2 months.")]
        [InlineData("English", 0, "less than 1 month.")]
        [InlineData("Spanish", 1, "alrededor de 1 mes.")]
        [InlineData("Spanish", 3, "unos 3 meses.")]
        public void CashMonthsUseTheSingularForOne(string language, int months, string expected)
        {
            var f = new TextFormatter(new TestData.DictionarySource(LocFiles.Load(language + ".json")));
            f.SetLanguage(language);
            Assert.EndsWith(expected, f.Get(MonthKeys.Of(TextKeys.MoneyMonthsAfter, months), months));
        }

        [Fact]
        public void EveryMonthTextHasItsSingularInEveryLanguage()
        {
            foreach (string file in LocFiles.AllFiles())
            {
                IReadOnlyDictionary<string, string> loc = LocFiles.Load(file); string language = file;
                foreach (string key in MonthKeys.Keys)
                {
                    Assert.True(loc.ContainsKey(key), language + " " + key);
                }
                Assert.True(loc.ContainsKey(TextKeys.SwitchOnOneHospital), language);
                Assert.True(loc.ContainsKey(TextKeys.SwitchOnMoreHospitals), language);
                Assert.True(loc.ContainsKey(TextKeys.SwitchOnOne), language);
                Assert.True(loc.ContainsKey(TextKeys.SwitchOnMore), language);
                Assert.True(loc.ContainsKey(CrimeKeys.StepSwitchOnPoliceOne), language);
                Assert.True(loc.ContainsKey(CrimeKeys.StepSwitchOnPoliceOneMore), language);
                Assert.True(loc.ContainsKey(TextKeys.HealthFixSwitchOnThenBuild), language);
            }
            var en = new TextFormatter(new TestData.DictionarySource(LocFiles.Load("English.json")));
            Assert.EndsWith("about 1 month.", en.Get(MonthKeys.Of(TextKeys.CityVerdictDeficit, 1), "$5", 1));
            Assert.Contains("last about 1 month.", en.Get(MonthKeys.Of(TextKeys.MoneyFirst, 1), 1));
            Assert.Contains("about 4 months.", en.Get(TextKeys.MoneyFirst, 4));
        }
    }
}
