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
    /// <summary>1.3.0: buildings that are off are switched on before a new one is built.</summary>
    public class V130SwitchOnTests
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

        private static BuildingSnapshot Hospital(int lot, bool open, float jobs = 124f, float budget = 100f, float x = 0f, float z = 0f, float? workers = null, float users = 0f)
        {
            BuildingSnapshot b = TestData.Open(Category.Health, 0f, open ? 100f : 0f);
            return new BuildingSnapshot
            {
                LotIndex = lot,
                Category = Category.Health,
                TypeName = "Hospital",
                IsBuilt = true,
                IsOpen = open,
                Users = users,
                Capacity = b.Capacity,
                Workers = workers ?? (open ? jobs : 0f),
                X = x,
                Z = z,
                Jobs = jobs,
                BuildingBudget = budget,
                Service = CoverageService.Hospital,
                Floors = 1,
                MaxFloors = 3,
            };
        }

        private static HomeHealthInput Home(int lot) => new()
        {
            LotIndex = lot,
            Residents = 4,
            HasHospital = false,
            HospitalQuality = 10f,
            CommuteHospital = 20f,
            ParksNature = 30f,
            AirQuality = 40f,
            Quietness = 40f,
        };

        private static (Advice Card, CitySnapshot City) HealthCard(params BuildingSnapshot[] buildings)
        {
            CityState state = new() { Population = 22500, Homes = new[] { Home(1), Home(2) } };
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
        public void TheSwitchOnCostIsTheWagesAndLotCostAtFundingWageAndBudget()
        {
            Assert.Equal(((124f * 10f) + 100f) * 1.5f, BuildingAdvisor.SwitchOnCost(124f, 100f, Numbers), 2);
            Assert.Equal(((124f * 10f) + 100f) * 1.5f * 0.5f, BuildingAdvisor.SwitchOnCost(124f, 50f, Numbers), 2);
            Assert.Equal(0f, BuildingAdvisor.SwitchOnCost(124f, 0f, Numbers));
        }

        [Fact]
        public void AHospitalThatIsOffNearTheHomesMeansNoNewHospital()
        {
            (Advice near, _) = HealthCard(Hospital(10, false, x: 100f));
            Assert.Equal(TextKeys.HealthFixSwitchOnFirst, near.FixKey);
            Assert.Null(near.Plan);

            (Advice far, _) = HealthCard(Hospital(10, false, x: 5_000f));
            Assert.NotEqual(TextKeys.HealthFixSwitchOnFirst, far.FixKey);
        }

        [Fact]
        public void HospitalsThatAreOffComeFirstInTheHealthCard()
        {
            (Advice card, CitySnapshot city) = HealthCard(Hospital(10, false), Hospital(11, false, 60f), Hospital(12, true));

            Assert.NotNull(card.FixFirst);
            // 1.3.0: both off hospitals reach the 2 homes: one is enough ("switch on only the ones you need").
            // 1.3.0 one at a time: the one with the most homes for each ₼ (the small one, 60 jobs) is named first.
            Assert.Equal(TextKeys.SwitchOnOneHospital, card.FixFirst[0].Key);
            Assert.Equal(11, ((BuildingReport)card.FixFirst[0].Args[0]).Snapshot.LotIndex);
            Assert.Equal(2, card.FixFirst[0].Args[1]);
            float expected = BuildingAdvisor.SwitchOnCost(60f, 100f, Numbers);
            Assert.Equal(expected, ((MoneyArg)card.FixFirst[0].Args[2]).Value, 1);
            float all = expected + BuildingAdvisor.SwitchOnCost(124f, 100f, Numbers);
            Assert.Equal((2, all), (ServicesAdvisor.SwitchedOff(city, CoverageService.Hospital).Count, ServicesAdvisor.SwitchedOff(city, CoverageService.Hospital).Monthly));

            foreach (string language in new[] { "English", "Spanish" })
            {
                AdviceTexts texts = Texts(language);
                string fix = texts.Fix(card);
                string first = fix.Split('\n')[0];
                Assert.DoesNotContain("cityadvisor.", fix);
                Assert.Contains("2", first);
                Assert.Contains("$" + Rounding.Whole(expected), first);
                Assert.True(fix.Split('\n').Length >= 2, "the build step must follow the switch-on step");
            }
        }

        [Fact]
        public void TheHealthCauseSaysTheHospitalsAreOffNotThatThereIsNone()
        {
            (Advice card, _) = HealthCard(Hospital(10, false), Hospital(11, false));
            var causes = (IReadOnlyList<TextRef>)card.Args[2];
            Assert.Contains(causes, c => c.Key == TextKeys.HealthPartHospitalsOff && (int)c.Args[1] == 2);
            Assert.DoesNotContain(causes, c => c.Key == HealthKeys.Part(HealthCause.NoHospital));
            Assert.Contains("2 hospitals switched off", Texts("English").Cause(card));
        }

        [Fact]
        public void WithNoBuildingOffTheCardKeepsItsBuildFix()
        {
            (Advice card, _) = HealthCard(Hospital(12, true));
            Assert.Null(card.FixFirst);
            var causes = (IReadOnlyList<TextRef>)card.Args[2];
            Assert.DoesNotContain(causes, c => c.Key == TextKeys.HealthPartHospitalsOff);
            AdviceTexts texts = Texts("English");
            Assert.Equal(texts.Fix(card with { FixFirst = null }), texts.Fix(card));
        }

        [Fact]
        public void ACrimeCardAsksToSwitchOnThePoliceStationsThatAreOff()
        {
            BuildingSnapshot police = new()
            {
                LotIndex = 5,
                Category = Category.Security,
                IsBuilt = true,
                IsOpen = false,
                Jobs = 40f,
                BuildingBudget = 100f,
                Service = CoverageService.Police,
            };
            CityState state = new();
            CityReport report = new CityAnalyzer(DiagnosisEngine.Default).Analyze(new[] { police }, state);
            var city = new CitySnapshot(report, state, new Dictionary<CoverageService, ServiceNumbers> { [CoverageService.Police] = Numbers });

            // 1.3.0 round 3: the crime card is left alone; its own step "switch on" has the real crime cut (CrimeAction.SwitchOnPolice).
            Advice crime = ServicesAdvisor.WithSwitchOn(new Advice { Id = "crime|3", Service = CoverageService.Elementary }, city);
            Assert.Null(crime.FixFirst);
            Advice planned = ServicesAdvisor.WithSwitchOn(new Advice { Id = "services|police", Service = CoverageService.Police, Plan = new AdvicePlan() }, city);
            Assert.Equal(TextKeys.SwitchOnLater, planned.FixAfter[0].Key);   // A free plan costs less than 12 months of the station
            Assert.Equal(CoverageService.Police, planned.FixAfter[0].Args[1]);

            Advice other = ServicesAdvisor.WithSwitchOn(new Advice { Id = "other", Service = CoverageService.Police }, city);
            Assert.Null(other.FixFirst);   // No plan: nothing is built, so nothing to put before it
        }

        [Fact]
        public void TheBusFleetCardAsksToSwitchOnTheDepotsThatAreOff()
        {
            BuildingSnapshot depot = new() { LotIndex = 8, Category = Category.Transport, IsBuilt = true, IsOpen = false, IsFleet = true };
            BuildingSnapshot onDepot = new() { LotIndex = 9, Category = Category.Transport, IsBuilt = true, IsOpen = true, IsFleet = true };
            CityState state = new();
            CityReport report = new CityAnalyzer(DiagnosisEngine.Default).Analyze(new[] { depot, onDepot }, state);
            var city = new CitySnapshot(report, state, new Dictionary<CoverageService, ServiceNumbers>());
            var group = new ProblemGroup(Category.Transport, ProblemId.BusFleetShort, Severity.Critical, report.Buildings, 65f, 0f, networkLoad: 2f);

            Advice card = ServicesAdvisor.WithSwitchOn(new Advice { Id = "fleet", Group = group }, city);
            Assert.Equal(TextKeys.SwitchOnDepots, card.FixFirst[0].Key);
            Assert.Equal(1, card.FixFirst[0].Args[0]);
            string fix = Texts("Spanish").Fix(card);
            Assert.StartsWith("Primero enciende la", fix);
        }

        [Fact]
        public void AFullHospitalWithACutBudgetNearTheHomesIsImprovedFirst()
        {
            (Advice card, _) = HealthCard(Hospital(12, true, budget: 50f, x: 100f, z: 100f, users: 95f));
            Assert.Equal(TextKeys.HealthFixImproveNear, card.FixFirst[0].Key);
            Assert.Equal(50, card.FixFirst[0].Args[1]);
            foreach (string language in new[] { "English", "Spanish" })
            {
                string fix = Texts(language).Fix(card);
                Assert.DoesNotContain("cityadvisor.", fix);
                Assert.Contains("50%", fix.Split('\n')[0]);
            }
        }

        [Fact]
        public void AHospitalWithEmptyJobsNearTheHomesIsImprovedFirst()
        {
            (Advice card, _) = HealthCard(Hospital(12, true, workers: 30f));
            Assert.Equal(TextKeys.HealthFixImproveNear, card.FixFirst[0].Key);
        }

        [Fact]
        public void AFarHospitalOrOneWithFreePlacesDoesNotStopTheNewHospital()
        {
            (Advice far, _) = HealthCard(Hospital(12, true, budget: 50f, x: 401f, users: 95f));
            Assert.Null(far.FixFirst);
            (Advice room, _) = HealthCard(Hospital(12, true, budget: 50f, users: 20f));
            Assert.Null(room.FixFirst);   // Free places: more money does not bring it closer
            (Advice full, _) = HealthCard(Hospital(12, true, users: 100f));
            Assert.Null(full.FixFirst);
        }

        [Fact]
        public void TheValueIsTheReductionForEachCoinAndAFreeOptionIsWorthTheMost()
        {
            Assert.Equal(0.001, ServicesAdvisor.Value(10, 10_000), 9);
            Assert.Equal(double.MaxValue, ServicesAdvisor.Value(1, 0));
            Assert.Equal(0.0, ServicesAdvisor.Value(0, 100));
            Assert.Equal(1_000 + (12 * 50), ServicesAdvisor.YearCost(1_000, 50));
        }

        private static CrimeStep Step(CrimeAction a, float cut) => new(a, cut, 1, new object[] { 50 });

        private static List<CrimeAction> Order(Dictionary<CrimeAction, double?> cost, bool cannotPay, params CrimeStep[] steps) =>
            ServicesAdvisor.OrderByValue(steps, s => cost.TryGetValue(s.Action, out double? c) ? c : null,
                s => cannotPay && s.Action == CrimeAction.NewPolice).Select(x => x.Action).ToList();

        [Fact]
        public void ABudgetRaiseWinsWhenItCutsMoreForEachCoin()
        {
            var cost = new Dictionary<CrimeAction, double?> { [CrimeAction.NewPolice] = 100_000, [CrimeAction.PoliceBudget] = 6_000 };
            List<CrimeAction> order = Order(cost, false, Step(CrimeAction.NewPolice, 0.40f), Step(CrimeAction.Wait, 0.30f), Step(CrimeAction.PoliceBudget, 0.10f));
            Assert.Equal(new[] { CrimeAction.PoliceBudget, CrimeAction.Wait, CrimeAction.NewPolice }, order);   // The free step keeps its place
        }

        [Fact]
        public void ANewStationWinsWhenItCutsMoreForEachCoin()
        {
            var cost = new Dictionary<CrimeAction, double?> { [CrimeAction.NewPolice] = 20_000, [CrimeAction.PoliceBudget] = 30_000 };
            List<CrimeAction> order = Order(cost, false, Step(CrimeAction.NewPolice, 0.40f), Step(CrimeAction.PoliceBudget, 0.20f));
            Assert.Equal(new[] { CrimeAction.NewPolice, CrimeAction.PoliceBudget }, order);
        }

        [Fact]
        public void AStationTheCityCannotPayGoesAfter()
        {
            var cost = new Dictionary<CrimeAction, double?> { [CrimeAction.NewPolice] = 20_000, [CrimeAction.PoliceBudget] = 30_000 };
            List<CrimeAction> order = Order(cost, true, Step(CrimeAction.NewPolice, 0.40f), Step(CrimeAction.PoliceBudget, 0.20f));
            Assert.Equal(new[] { CrimeAction.PoliceBudget, CrimeAction.NewPolice }, order);
        }

        [Fact]
        public void AtTheSameValueTheExistingStationComesFirstFromHalfTheCut()
        {
            var cost = new Dictionary<CrimeAction, double?> { [CrimeAction.NewPolice] = 40_000, [CrimeAction.PoliceBudget] = 20_000 };
            List<CrimeAction> tie = Order(cost, false, Step(CrimeAction.NewPolice, 0.40f), Step(CrimeAction.PoliceBudget, 0.20f));
            Assert.Equal(new[] { CrimeAction.PoliceBudget, CrimeAction.NewPolice }, tie);
            cost[CrimeAction.PoliceBudget] = 19_000;
            List<CrimeAction> below = Order(cost, false, Step(CrimeAction.NewPolice, 0.40f), Step(CrimeAction.PoliceBudget, 0.19f));
            Assert.Equal(new[] { CrimeAction.NewPolice, CrimeAction.PoliceBudget }, below);   // Same value, but less than half the cut
        }

        [Fact]
        public void TheSwitchOnStepComesBeforeOtherFirstSteps()
        {
            BuildingSnapshot police = new() { LotIndex = 5, Category = Category.Security, IsBuilt = true, IsOpen = false, Service = CoverageService.Police };
            CityState state = new();
            CityReport report = new CityAnalyzer(DiagnosisEngine.Default).Analyze(new[] { police }, state);
            var city = new CitySnapshot(report, state, new Dictionary<CoverageService, ServiceNumbers>());
            var other = new TextRef(TextKeys.MoneyFirst);
            Advice card = ServicesAdvisor.WithSwitchOn(new Advice { Id = "services|police", Service = CoverageService.Police, Plan = new AdvicePlan(), FixFirst = new[] { other } }, city);
            Assert.Equal(new[] { TextKeys.SwitchOnFirstNoCost, TextKeys.MoneyFirst }, card.FixFirst.Select(t => t.Key));
        }

        // ---- 1.3.0 round 2: switch on is an option with a cost; not needed yet; police off cause; coach cost ----

        private static BuildingSnapshot Station(int lot, float x, float jobs) => new()
        {
            LotIndex = lot, Category = Category.Security, IsBuilt = true, IsOpen = false, Jobs = jobs, BuildingBudget = 100f,
            Service = CoverageService.Police, X = x,
        };

        private static CitySnapshot PoliceCity(float? flow, params BuildingSnapshot[] stations)
        {
            CityState state = new() { MonthlyCashFlow = flow };
            CityReport report = new CityAnalyzer(DiagnosisEngine.Default).Analyze(stations, state);
            return new CitySnapshot(report, state, new Dictionary<CoverageService, ServiceNumbers> { [CoverageService.Police] = Numbers });
        }

        // A new station: 20 workers -> (20 x 10 + 100) x 1.5 = 450/month, price 0 -> 5 400 a year.
        private static Advice CrimeCardWithPlan() => new()
        {
            Id = "services|police",
            Service = CoverageService.Police,
            FixKey = HealthKeys.Fix(HealthCause.NoHospital),
            Places = new[] { new MapTarget(0f, 0f, 0f) },
            Plan = new AdvicePlan { Building = BuildingAdvisor.Plan(10f, 1, Numbers, 0f) },
        };

        [Fact]
        public void SwitchingOnThatCostsMoreOverAYearThanTheNewStationGoesAfterTheFix()
        {
            // One station with 124 jobs: (1 240 + 100) x 1.5 = 2 010/month -> 24 120 a year, more than 5 400.
            Advice card = ServicesAdvisor.WithSwitchOn(CrimeCardWithPlan(), PoliceCity(42f, Station(5, 0f, 124f)));
            Assert.Null(card.FixFirst);
            Assert.Null(card.FirstMonthly);
            Assert.Equal(TextKeys.SwitchOnLater, card.FixAfter[0].Key);
            string fix = Texts("English").Fix(card);
            Assert.DoesNotContain("cityadvisor.", fix);
            Assert.Contains("Switch on only the ones you need", fix.Split('\n').Last());
        }

        [Fact]
        public void SwitchingOnThatCostsLessThanTheNewStationComesFirstWithTheBalanceWarning()
        {
            // 10 jobs: (100 + 100) x 1.5 = 300/month -> 3 600 a year, less than 5 400. Balance 42 -> -258.
            Advice card = ServicesAdvisor.WithSwitchOn(CrimeCardWithPlan(), PoliceCity(42f, Station(5, 0f, 10f)));
            Assert.Equal(TextKeys.SwitchOnOne, card.FixFirst[0].Key);
            Assert.Equal(TextKeys.SwitchOnNegative, card.FixFirst[1].Key);
            Assert.Equal(-258f, ((MoneyArg)card.FixFirst[1].Args[1]).Value, 1);
            Assert.Equal(300f, card.FirstMonthly.Value, 1);
            Assert.Null(card.FixAfter);
            Assert.DoesNotContain("cityadvisor.", Texts("Spanish").Fix(card));
        }

        [Fact]
        public void OnlyTheStationsNearTheAreaAreSwitchedOn()
        {
            Advice card = ServicesAdvisor.WithSwitchOn(CrimeCardWithPlan(), PoliceCity(10_000f, Station(5, 0f, 10f), Station(6, 5_000f, 10f)));
            Assert.Equal(TextKeys.SwitchOnOne, card.FixFirst[0].Key);
            Assert.Equal(5, ((BuildingReport)card.FixFirst[0].Args[0]).Snapshot.LotIndex);
            Assert.Single(card.FixFirst);   // The far one does not help here: no "then the others" step   // The balance stays positive: no warning
        }

        [Fact]
        public void TheCrimeCauseSaysTheStationsAreOffWhenNoneIsOn()
        {
            TextRef why = ServicesAdvisor.PoliceOffWhy(PoliceCity(0f, Station(5, 0f, 10f), Station(6, 10f, 10f)));
            Assert.Equal(TextKeys.CrimeWhyPoliceOff, why.Key);
            Assert.Equal(2, why.Args[0]);
            BuildingSnapshot on = Station(7, 0f, 10f);
            on = new BuildingSnapshot { LotIndex = 7, Category = Category.Security, IsBuilt = true, IsOpen = true, Jobs = 10f, Workers = 10f, Service = CoverageService.Police };
            Assert.Null(ServicesAdvisor.PoliceOffWhy(PoliceCity(0f, Station(5, 0f, 10f), on)));
        }

        [Fact]
        public void TheGoalCoachUsesTheCostOfTheFirstStepNotOfANewBuilding()
        {
            var cards = new[] { new Advice { Category = Category.Health, FirstMonthly = 300f } };
            CoachCost cost = GoalCoach.CostOf(cards, Category.Health);
            Assert.Equal(CoachCostKind.Monthly, cost.Kind);
            Assert.Equal(300.0, cost.Amount, 1);
            Assert.Equal(CoachCostKind.Free, GoalCoach.CostOf(new[] { new Advice { Category = Category.Health, FirstMonthly = 0f } }, Category.Health).Kind);
        }

        [Fact]
        public void NotNeededYetIsNotShownWithPopulationZeroOrWithBuiltHospitals()
        {
            foreach ((int population, BuildingSnapshot[] buildings) in new[]
            {
                (0, System.Array.Empty<BuildingSnapshot>()),
                (5_000, new[] { Hospital(10, false) }),
            })
            {
                CityState state = new() { Population = population };
                CityReport report = new CityAnalyzer(DiagnosisEngine.Default).Analyze(buildings, state);
                var city = new CitySnapshot(report, state, new Dictionary<CoverageService, ServiceNumbers> { [CoverageService.Hospital] = Numbers });
                Assert.DoesNotContain(new ServicesAdvisor().Evaluate(city), a => a.TitleKey == AdviceKeys.NotNeededTitle && a.Service == CoverageService.Hospital);
            }
        }

        [Fact]
        public void NotNeededYetStaysForASmallCityWithoutTheService()
        {
            CityState state = new() { Population = 5_000 };
            CityReport report = new CityAnalyzer(DiagnosisEngine.Default).Analyze(System.Array.Empty<BuildingSnapshot>(), state);
            var city = new CitySnapshot(report, state, new Dictionary<CoverageService, ServiceNumbers> { [CoverageService.Hospital] = Numbers });
            Assert.True(ServicesAdvisor.HasBuilt(city, CoverageService.Hospital) == false);
        }

        // ---- 1.3.0: a new police station serves only lots within 400 m, at the quality its places give ----

        private static CrimeInput Lot(int index, float x, int people, int police = -1) =>
            new() { LotIndex = index, X = x, Occupants = people, PoliceLot = police };

        [Fact]
        public void ANewStationServesOnlyTheLotsWithin400Metres()
        {
            CrimeInput[] lots = { Lot(1, 0f, 100), Lot(2, 300f, 100), Lot(3, 900f, 100), Lot(4, 100f, 100, police: 9) };
            (HashSet<int> served, float quality) = CrimeOutlook.NewStation(lots.Take(2), lots, 0f);
            Assert.Equal(new[] { 1, 2 }, served.OrderBy(i => i));   // 900 m is out; a lot with police keeps its own
            Assert.Equal(100f, quality, 1);
        }

        [Fact]
        public void ASmallNewStationForManyPeopleGivesALowQuality()
        {
            CrimeInput[] lots = Enumerable.Range(1, 30).Select(i => Lot(i, i * 10f, 100)).ToArray();   // 3 000 people
            (_, float quality) = CrimeOutlook.NewStation(lots, lots, 2_000f);
            Assert.Equal(50f, quality, 1);   // Game utilization: 200 - 100 x 3 000 / 2 000 = 50
            Assert.Equal(0f, CrimeOutlook.NewStation(lots, lots, 600f).Quality, 1);   // 5 times full: no quality
            Assert.True(quality * CrimeMath.MaxPoliceCut < 0.75f * 100f);
        }

        [Fact]
        public void WithoutMembersWithoutPoliceThereIsNoNewStation()
        {
            CrimeInput[] lots = { Lot(1, 0f, 100, police: 9) };
            (HashSet<int> served, _) = CrimeOutlook.NewStation(lots, lots, 600f);
            Assert.Empty(served);
        }

        // ---- 1.3.0 round 3: population while loading, real cut of switching on, depots before buses, distance text ----

        [Fact]
        public void ThePopulationComesFromTheHomesWhileTheGameSaysZero()
        {
            HomeHealthInput[] homes = { new() { Residents = 4 }, new() { Residents = 6 } };
            Assert.Equal(10, CityStage.PopulationOf(0, homes));
            Assert.Equal(97_704, CityStage.PopulationOf(97_704, homes));
            Assert.Null(CityStage.PopulationOf(0, System.Array.Empty<HomeHealthInput>()));
            Assert.Null(CityStage.PopulationOf(null, null));
        }

        [Fact]
        public void SwitchingOnAStationGivesTheCutOfItsOwnPlacesAndReach()
        {
            CrimeInput[] lots = Enumerable.Range(1, 30).Select(i => Lot(i, i * 10f, 100)).ToArray();   // 3 000 people
            var big = new OffStation(50, 0f, 0f, 3_000f);
            var small = new OffStation(51, 0f, 0f, 2_000f);
            var far = new OffStation(52, 5_000f, 0f, 3_000f);
            Dictionary<int, float> withBig = CrimeOutlook.SwitchOn(lots, lots, new[] { big }, out int[] used);
            Assert.Equal(new[] { 50 }, used);
            Assert.All(withBig.Values, q => Assert.Equal(100f, q, 1));   // 3 000 places for 3 000 people
            Dictionary<int, float> withSmall = CrimeOutlook.SwitchOn(lots, lots, new[] { small }, out _);
            Assert.All(withSmall.Values, q => Assert.Equal(50f, q, 1));   // Same as a new station of 2 000 places
            Assert.Empty(CrimeOutlook.SwitchOn(lots, lots, new[] { far }, out int[] none));
            Assert.Empty(none);
        }

        [Fact]
        public void ABigStationThatIsOffCanWinAgainstASmallNewOne()
        {
            // Value = cut / year cost: the stations that are off cut 60 % for 47 040 a year; the new one 8 % for 8 760.
            var cost = new Dictionary<CrimeAction, double?> { [CrimeAction.NewPolice] = 8_760, [CrimeAction.SwitchOnPolice] = 47_040 };
            List<CrimeAction> order = Order(cost, false, Step(CrimeAction.SwitchOnPolice, 0.60f), Step(CrimeAction.NewPolice, 0.08f));
            Assert.Equal(new[] { CrimeAction.SwitchOnPolice, CrimeAction.NewPolice }, order);
            List<CrimeAction> small = Order(cost, false, Step(CrimeAction.SwitchOnPolice, 0.10f), Step(CrimeAction.NewPolice, 0.08f));
            Assert.Equal(new[] { CrimeAction.NewPolice, CrimeAction.SwitchOnPolice }, small);
        }

        [Fact]
        public void ALineCardSaysToSwitchOnTheDepotsFirst()
        {
            BuildingSnapshot depot = new() { LotIndex = 8, Category = Category.Transport, IsBuilt = true, IsOpen = false, IsFleet = true };
            CityReport report = new CityAnalyzer(DiagnosisEngine.Default).Analyze(new[] { depot }, new CityState());
            var line = new Advice { Id = "transit|Bus|1|short", FixKey = "cityadvisor.transit.short.fix", Args = new object[] { 1, 9, 0, 9 } };
            var other = new Advice { Id = "transit|Bus|1|empty" };
            IReadOnlyList<Advice> cards = ServicesAdvisor.WithDepotsFirst(new[] { line, other }, report);
            Assert.Equal(TextKeys.SwitchOnDepots, cards[0].FixFirst[0].Key);
            Assert.Null(cards[1].FixFirst);
            string fix = Texts("English").Fix(cards[0]);
            Assert.StartsWith("First switch on the 1 bus depots", fix);
            Assert.EndsWith("Add buses to the line, or build another depot.", fix);
        }

        [Fact]
        public void AStationThatIsOffStillCountsWhenTheGameGivesTheLotsAFarOrFullStation()
        {
            // After 2 stations are switched on, the game gives every lot a station, but a weak one (quality 20).
            CrimeInput[] lots = Enumerable.Range(1, 10).Select(i => new CrimeInput { LotIndex = i, X = i * 10f, Occupants = 100, PoliceLot = 99, PoliceQuality = 20f }).ToArray();
            Dictionary<int, float> on = CrimeOutlook.SwitchOn(lots, lots, new[] { new OffStation(50, 0f, 0f, 1_000f) }, out int[] used);
            Assert.Equal(new[] { 50 }, used);
            Assert.Equal(10, on.Count);
            Assert.All(on.Values, q => Assert.True(q > 20f));

            // Lots that already have full police quality gain nothing.
            CrimeInput[] good = lots.Select(l => new CrimeInput { LotIndex = l.LotIndex, X = l.X, Occupants = 100, PoliceLot = 99, PoliceQuality = 100f }).ToArray();
            Assert.Empty(CrimeOutlook.SwitchOn(good, good, new[] { new OffStation(50, 0f, 0f, 1_000f) }, out int[] none));
            Assert.Empty(none);
        }

        [Fact]
        public void OneHomeAndOnePairUseTheSingular()
        {
            Dictionary<string, string> en = LocFiles.Load("English.json");
            Assert.StartsWith("1 pair of stops is", en[CityAdvisor.src.Core.Transit.BusAdviceKeys.CloseCauseOne]);
            Assert.StartsWith("1 home already has", en[CoachKeys.ClassReadyOne]);
            Assert.StartsWith("{1} pairs", en[CityAdvisor.src.Core.Transit.BusAdviceKeys.CloseCause]);
        }

        [Fact]
        public void OnlyTheFirstLineCardSaysToSwitchOnTheDepots()
        {
            BuildingSnapshot depot = new() { LotIndex = 8, Category = Category.Transport, IsBuilt = true, IsOpen = false, IsFleet = true };
            CityReport report = new CityAnalyzer(DiagnosisEngine.Default).Analyze(new[] { depot }, new CityState());
            var one = new Advice { Id = "transit|Bus|1|short" };
            var two = new Advice { Id = "transit|Bus|2|short" };
            IReadOnlyList<Advice> cards = ServicesAdvisor.WithDepotsFirst(new[] { one, two }, report);
            Assert.Equal(TextKeys.SwitchOnDepots, cards[0].FixFirst[0].Key);
            Assert.Null(cards[1].FixFirst);
        }

        [Fact]
        public void ThePlanShareSaysItIsOfThePeople()
        {
            Dictionary<string, string> en = LocFiles.Load("English.json");
            Assert.Contains("({3}% of the people)", en["cityadvisor.plan.whyFull"]);
            Assert.Contains("({3}% of the people)", en["cityadvisor.plan.why"]);
        }

        [Fact]
        public void ThePlanDistanceSaysNowAndWithTheNewBuilding()
        {
            Dictionary<string, string> en = LocFiles.Load("English.json");
            Dictionary<string, string> es = LocFiles.Load("Spanish.json");
            Assert.Equal("Current average distance to a {2}: {0} m. With the new one: {1} m.", en["cityadvisor.plan.distance"]);
            Assert.StartsWith("Distancia media actual a {2}: {0} m.", es["cityadvisor.plan.distance"]);
        }
    }
}
