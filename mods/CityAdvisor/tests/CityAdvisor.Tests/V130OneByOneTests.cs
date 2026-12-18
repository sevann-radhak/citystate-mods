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
    /// <summary>1.3.0: buildings that are off are switched on one at a time, the one with the most for each ₼ first.</summary>
    public class V130OneByOneTests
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

        private static BuildingSnapshot Off(CoverageService service, Category category, int lot, float x, float jobs) => new()
        {
            LotIndex = lot, Category = category, TypeName = service.ToString(), IsBuilt = true, IsOpen = false, Jobs = jobs,
            BuildingBudget = 100f, Service = service, X = x, Capacity = 100f, Floors = 1, MaxFloors = 3,
        };

        private static HomeHealthInput Home(int lot, float x) => new()
        {
            LotIndex = lot, X = x, Residents = 4, HasHospital = false, HospitalQuality = 10f, CommuteHospital = 20f,
            ParksNature = 30f, AirQuality = 40f, Quietness = 40f,
        };

        private static AdviceTexts Texts(string language)
        {
            var f = new TextFormatter(new TestData.DictionarySource(LocFiles.Load(language + ".json")));
            f.SetLanguage(language);
            return new AdviceTexts(f, new ProblemTexts(f), s => s.ToString(), v => "$" + Rounding.Whole(v));
        }

        [Fact]
        public void WithFiveHospitalsOffTheFirstStepNamesOneAndItsOwnCost()
        {
            // Five groups of 10 homes, each near one hospital (x 0, 1000, ... 4000). The hospital at 2000 has the fewest jobs.
            List<HomeHealthInput> homes = Enumerable.Range(0, 50).Select(i => Home(1000 + i, (i / 10) * 1000f + 50f)).ToList();
            float[] jobs = { 124f, 100f, 40f, 90f, 124f };
            BuildingSnapshot[] hospitals = Enumerable.Range(0, 5).Select(i => Off(CoverageService.Hospital, Category.Health, 10 + i, i * 1000f, jobs[i])).ToArray();
            CityState state = new() { Population = 22500, Homes = homes.ToArray(), MonthlyCashFlow = 100_000f };
            CityReport report = new CityAnalyzer(DiagnosisEngine.Default).Analyze(hospitals, state);
            var city = new CitySnapshot(report, state, new Dictionary<CoverageService, ServiceNumbers> { [CoverageService.Hospital] = Numbers });
            Advice card = new ServicesAdvisor().Evaluate(city).Single(a => a.Id == "outcomes|health");

            Assert.Equal(TextKeys.SwitchOnOneHospital, card.FixFirst[0].Key);
            Assert.Equal(12, ((BuildingReport)card.FixFirst[0].Args[0]).Snapshot.LotIndex);
            Assert.Equal(10, card.FixFirst[0].Args[1]);
            float one = BuildingAdvisor.SwitchOnCost(40f, 100f, Numbers);
            Assert.Equal(one, ((MoneyArg)card.FixFirst[0].Args[2]).Value, 1);
            Assert.Equal(one, card.FirstMonthly.Value, 1);

            Assert.Equal(TextKeys.SwitchOnMoreHospitals, card.FixFirst[1].Key);
            Assert.Equal(4, card.FixFirst[1].Args[0]);
            Assert.Equal(40, card.FixFirst[1].Args[1]);

            foreach (string language in new[] { "English", "Spanish" })
            {
                string fix = Texts(language).Fix(card);
                Assert.DoesNotContain("cityadvisor.", fix);
                Assert.Contains("$" + Rounding.Whole(one), fix.Split('\n')[0]);
            }
        }

        [Theory]
        [InlineData(CoverageService.Elementary, Category.Education)]
        [InlineData(CoverageService.HighSchool, Category.Education)]
        [InlineData(CoverageService.University, Category.Education)]
        [InlineData(CoverageService.Police, Category.Security)]
        [InlineData(CoverageService.Fire, Category.Security)]
        [InlineData(CoverageService.Hospital, Category.Health)]
        public void EveryServiceWithPlacesSwitchesOnOneAtATime(CoverageService service, Category category)
        {
            // Three off near the card's place: 100, 30 and 60 jobs. The cheapest that reaches the place comes first.
            BuildingSnapshot[] off = { Off(service, category, 5, 0f, 100f), Off(service, category, 6, 50f, 30f), Off(service, category, 7, 90f, 60f) };
            CityState state = new() { MonthlyCashFlow = 100_000f };
            CityReport report = new CityAnalyzer(DiagnosisEngine.Default).Analyze(off, state);
            var city = new CitySnapshot(report, state, new Dictionary<CoverageService, ServiceNumbers> { [service] = Numbers });
            var card = new Advice
            {
                Id = "services|test",
                FixKey = HealthKeys.Fix(HealthCause.NoHospital),
                Service = service,
                Places = new[] { new MapTarget(0f, 0f, 0f) },
                Plan = new AdvicePlan { Building = BuildingAdvisor.Plan(1_000f, 50, Numbers, 0f) },   // a big new one: switching on is cheaper
            };

            Advice result = ServicesAdvisor.WithSwitchOn(card, city);

            Assert.Equal(TextKeys.SwitchOnOne, result.FixFirst[0].Key);
            Assert.Equal(6, ((BuildingReport)result.FixFirst[0].Args[0]).Snapshot.LotIndex);
            float one = BuildingAdvisor.SwitchOnCost(30f, 100f, Numbers);
            Assert.Equal(one, ((MoneyArg)result.FixFirst[0].Args[1]).Value, 1);
            Assert.Equal(one, result.FirstMonthly.Value, 1);
            // The others reach no new place: no "then the others" step.
            Assert.Single(result.FixFirst);
            Assert.DoesNotContain("cityadvisor.", Texts("English").Fix(result));
        }

        [Fact]
        public void WithoutPlacesTheOthersComeAfterTheBestWithTheirCost()
        {
            BuildingSnapshot[] off = { Off(CoverageService.Elementary, Category.Education, 5, 0f, 100f), Off(CoverageService.Elementary, Category.Education, 6, 5_000f, 30f) };
            CityState state = new() { MonthlyCashFlow = 100_000f };
            CityReport report = new CityAnalyzer(DiagnosisEngine.Default).Analyze(off, state);
            var city = new CitySnapshot(report, state, new Dictionary<CoverageService, ServiceNumbers> { [CoverageService.Elementary] = Numbers });
            var card = new Advice
            {
                Id = "services|test",
                FixKey = HealthKeys.Fix(HealthCause.NoHospital),
                Service = CoverageService.Elementary,
                Plan = new AdvicePlan { Building = BuildingAdvisor.Plan(1_000f, 50, Numbers, 0f) },   // a big new one: switching on is cheaper
            };

            Advice result = ServicesAdvisor.WithSwitchOn(card, city);

            Assert.Equal(TextKeys.SwitchOnOne, result.FixFirst[0].Key);
            Assert.Equal(6, ((BuildingReport)result.FixFirst[0].Args[0]).Snapshot.LotIndex);   // same places, fewer jobs
            Assert.Equal(TextKeys.SwitchOnMore, result.FixFirst[1].Key);
            Assert.Equal(1, result.FixFirst[1].Args[0]);
            Assert.Equal(BuildingAdvisor.SwitchOnCost(100f, 100f, Numbers), ((MoneyArg)result.FixFirst[1].Args[2]).Value, 1);
        }

        [Theory]
        [InlineData(100_000f, false)]
        [InlineData(-17_758f, true)]
        public void WithANegativeBalanceTheOthersWaitUntilItIsPositive(float flow, bool negative)
        {
            BuildingSnapshot[] off = { Off(CoverageService.Elementary, Category.Education, 5, 0f, 100f), Off(CoverageService.Elementary, Category.Education, 6, 5_000f, 30f) };
            CityState state = new() { MonthlyCashFlow = flow };
            CityReport report = new CityAnalyzer(DiagnosisEngine.Default).Analyze(off, state);
            var city = new CitySnapshot(report, state, new Dictionary<CoverageService, ServiceNumbers> { [CoverageService.Elementary] = Numbers });
            var card = new Advice
            {
                Id = "services|test",
                FixKey = HealthKeys.Fix(HealthCause.NoHospital),
                Service = CoverageService.Elementary,
                Plan = new AdvicePlan { Building = BuildingAdvisor.Plan(1_000f, 50, Numbers, 0f) },
            };

            Advice result = ServicesAdvisor.WithSwitchOn(card, city);

            string expected = negative ? TextKeys.SwitchOnMoreNegative : TextKeys.SwitchOnMore;
            Assert.Contains(result.FixFirst, t => t.Key == expected);
            foreach (string language in new[] { "English", "Spanish" })
            {
                string fix = Texts(language).Fix(result);
                Assert.DoesNotContain("cityadvisor.", fix);
                if (negative)
                {
                    Assert.DoesNotContain(language == "English" ? "stays positive" : "siga positivo", fix);
                }
            }
        }

        [Fact]
        public void EveryLanguageHasTheNegativeBalanceTexts()
        {
            foreach (string file in LocFiles.AllFiles())
            {
                Dictionary<string, string> loc = LocFiles.Load(file);
                Assert.True(loc.ContainsKey(TextKeys.SwitchOnMoreNegative), file);
                Assert.True(loc.ContainsKey(TextKeys.SwitchOnMoreHospitalsNegative), file);
                Assert.Contains("{3}", loc[CrimeKeys.StepSwitchOnPoliceOneMoreNegative]);
            }
        }

        [Fact]
        public void ThePoliceStepNamesOneStationWhenSeveralAreOffNearTheArea()
        {
            var classes = new CrimeClasses(new Dictionary<int, float> { [0] = 0.3f, [1] = 0.6f }, 0, 1);
            CrimeInput[] lots = Enumerable.Range(1, 5).Select(i => new CrimeInput
            {
                LotIndex = i, X = i * 10f, Z = 0f, Radius = 32f, Occupants = 100, IsHome = true, Resilience = 0.3f,
                Education = 60f, EducationTarget = 60f, PoliceLot = -1, Security = 10f,
                Elementary = new SchoolLink(3, 90f, 0.8f, 90f), HighSchool = new SchoolLink(4, 90f, 0.8f, 90f),
            }).ToArray();
            OffStation[] stations = { new(50, 0f, 0f, 3_000f, 124f), new(51, 20f, 0f, 3_000f, 30f), new(52, 40f, 0f, 3_000f, 90f) };
            CrimeZone zone = CrimeOutlook.Evaluate(lots, classes, 3_000f, stations).Zones[0];

            CrimeStep step = zone.Steps.Single(s => s.Action == CrimeAction.SwitchOnPolice);
            Assert.Equal(51, step.TargetLot);          // the same cut for the fewest jobs
            Assert.Equal(1, step.Args[0]);
            Assert.Equal(new[] { 51 }, (int[])step.Args[1]);
            Assert.Equal(2, step.Args[2]);             // the other two come after it
        }

        [Fact]
        public void AStationThatCutsAlmostDoubleGoesFirst()
        {
            var classes = new CrimeClasses(new Dictionary<int, float> { [0] = 0.3f, [1] = 0.6f }, 0, 1);
            CrimeInput[] lots = Enumerable.Range(1, 20).Select(i => new CrimeInput
            {
                LotIndex = i, X = i * 10f, Z = 0f, Radius = 32f, Occupants = 100, IsHome = true, Resilience = 0.3f,
                Education = 60f, EducationTarget = 60f, PoliceLot = -1, Security = 10f,
                Elementary = new SchoolLink(3, 90f, 0.8f, 90f), HighSchool = new SchoolLink(4, 90f, 0.8f, 90f),
            }).ToArray();
            // Small station: few places (serves few lots), 10 jobs: best cut per job. Big one cuts almost double or more: it goes first.
            OffStation[] stations = { new(50, 0f, 0f, 150f, 10f), new(51, 100f, 0f, 3_000f, 18f) };
            CrimeZone zone = CrimeOutlook.Evaluate(lots, classes, 3_000f, stations).Zones[0];

            CrimeStep step = zone.Steps.Single(s => s.Action == CrimeAction.SwitchOnPolice);
            Assert.Equal(51, step.TargetLot);
        }

        [Fact]
        public void ThePoliceCutIsRightAfterTheFirstStationInEveryLanguage()
        {
            foreach (string file in LocFiles.AllFiles())
            {
                string text = LocFiles.Load(file)[CrimeKeys.StepSwitchOnPoliceOneMore];
                Assert.Contains("{3}", text);
                Assert.True(text.IndexOf("{3}", System.StringComparison.Ordinal) < text.IndexOf("{2}", System.StringComparison.Ordinal), file);
            }
            string english = LocFiles.Load("English.json")[TextKeys.HealthFixSwitchOnThenBuild];
            Assert.DoesNotContain("Switch on", english);
        }
    }
}
