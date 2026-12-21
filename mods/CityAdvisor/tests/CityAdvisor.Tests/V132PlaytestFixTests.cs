using CityAdvisor.src.Core.Transit;
using System;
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
    /// <summary>1.3.2: fixes from the 1.3.1 playtest (docs/SPEC-v1.3.2.md).</summary>
    public class V132PlaytestFixTests
    {
        // ---------- F7: the pulse does not improve what is already good ----------

        [Fact]
        public void APartAtNinetyOrMoreIsNotTheWeakest()
        {
            PulseCatalog.Indicator power = PulseCatalog.Indicators.Single(i => i.NameKey == "infrast");
            float[] values = new float[69];
            values[27] = 100f;   // Electricity, as in the playtest
            values[28] = 100f;
            values[29] = 100f;
            values[30] = 100f;
            values[31] = 100f;

            Assert.Null(PulseCatalog.Weakest(power.Parts, values));
        }

        [Fact]
        public void APartJustBelowNinetyIsStillTheWeakest()
        {
            PulseCatalog.Indicator power = PulseCatalog.Indicators.Single(i => i.NameKey == "infrast");
            float[] values = new float[69];
            values[27] = 100f;
            values[28] = 89.9f;
            values[29] = 100f;
            values[30] = 100f;
            values[31] = 100f;

            var weakest = PulseCatalog.Weakest(power.Parts, values);

            Assert.Equal("wat", weakest.Value.Part.Key);
        }

        [Fact]
        public void TheGoodEnoughLimitIsNinety()
        {
            Assert.Equal(90f, PulseCatalog.GoodEnough);
        }

        // ---------- F4: goals do not contradict the demand ----------

        private static MilestoneGoalView F4Goal(string label, float target = 70f) =>
            new MilestoneGoalView { LabelKey = label, Target = target, AtMost = false, Met = false, Value = 40f, Unit = "%" };

        private static PulseSnapshot Pulse(int variable, params PulsePart[] parts) =>
            new PulseSnapshot { Indicators = new[] { new PulseIndicator { Variable = variable, Parts = parts } } };

        private static CoachInputs Demand(float basic, float advanced, PulseSnapshot pulse = null, CityEconomy economy = null)
        {
            var demand = new DemandSnapshot(new[]
            {
                new DemandLine(TaxClass.BasicRetail, basic, 100f, -100f, basic, 0, 10f),
                new DemandLine(TaxClass.AdvancedRetail, advanced, 100f, -100f, advanced, 0, 10f),
            });
            CityReport report = new CityAnalyzer(DiagnosisEngine.Default).Analyze(new BuildingSnapshot[0], new CityState { Overview = new CityOverview { Demand = demand } });
            return new CoachInputs(null, economy, pulse, report);
        }

        private static CityEconomy Economy(float unemployment, float residentialDemand) =>
            new CityEconomy(null, null, null, new List<SchoolStats>(), unemployment, residentialDemand, 0f);

        [Fact]
        public void NoShopWhenTheRetailDemandIsZeroOrLess()
        {
            CoachInputs input = Demand(-16f, -5f, Pulse(14, new PulsePart("rby", 20f)));

            IReadOnlyList<CoachAction> actions = GoalCoach.Actions(F4Goal("ms_qol70"), input);

            Assert.DoesNotContain(actions, a => a.Do.Key == CoachKeys.DoShops);
        }

        [Fact]
        public void AShopIsStillProposedWhenThereIsRetailDemand()
        {
            CoachInputs input = Demand(12f, -5f, Pulse(14, new PulsePart("rby", 20f)));

            Assert.Contains(GoalCoach.Actions(F4Goal("ms_qol70"), input), a => a.Do.Key == CoachKeys.DoShops);
        }

        [Fact]
        public void WithoutTheGameDemandTheShopIsProposedAsBefore()
        {
            CoachInputs input = new CoachInputs(null, null, Pulse(14, new PulsePart("rby", 20f)), null);

            Assert.Contains(GoalCoach.Actions(F4Goal("ms_qol70"), input), a => a.Do.Key == CoachKeys.DoShops);
        }

        [Fact]
        public void NoHomesForJobsWithoutResidentialDemandOrWithHighUnemployment()
        {
            PulsePart jobs = new("labsup", 20f);
            CoachInputs noDemand = Demand(0f, 0f, Pulse(33, jobs), Economy(5f, 0f));
            CoachInputs highUnemployment = Demand(0f, 0f, Pulse(33, jobs), Economy(8f, 30f));
            CoachInputs normal = Demand(0f, 0f, Pulse(33, jobs), Economy(5f, 30f));

            Assert.DoesNotContain(GoalCoach.Actions(F4Goal("ms_unemployment", 10f), noDemand), a => a.Do.Key == CoachKeys.DoHomesForJobs);
            Assert.DoesNotContain(GoalCoach.Actions(F4Goal("ms_unemployment", 10f), highUnemployment), a => a.Do.Key == CoachKeys.DoHomesForJobs);
            Assert.Contains(GoalCoach.Actions(F4Goal("ms_unemployment", 10f), normal), a => a.Do.Key == CoachKeys.DoHomesForJobs);
        }

        [Fact]
        public void AGoalPartAtNinetyOrMoreIsNotAnAction()
        {
            CoachInputs input = Demand(12f, 5f, Pulse(14, new PulsePart("cspeed", 95f), new PulsePart("nat", 60f)));

            IReadOnlyList<CoachAction> actions = GoalCoach.Actions(F4Goal("ms_qol70"), input);

            Assert.DoesNotContain(actions, a => a.Do.Key == CoachKeys.DoTraffic);
            Assert.Contains(actions, a => a.Do.Key == CoachKeys.DoNature);
        }

        // ---------- F5: "no workers" says what to do ----------

        /// <summary>A workers alert for one business lot with the given jobs and workers, and the given jobless people.</summary>
        private static Advice WorkerCard(int jobs, int workers, int jobless)
        {
            int[] counts = new int[(int)GameAlert.Expenses + 1];
            counts[(int)GameAlert.NoWorkforce] = 1;
            var market = new JobsSnapshot
            {
                Workforce = 20000, Jobless = jobless, Rate = 100f * jobless / 20000f, ShownRate = 8f, FreeBusinessJobs = 0,
                Sectors = new List<SectorJobs>(), ResidentialDemand = 10, LC = 100000, MC = 20000, UC = 0,
            };
            var city = new CityState
            {
                Population = 50000, GameAlerts = counts, Jobs = market,
                AlertSpots = new List<AlertSpot> { new AlertSpot(GameAlert.NoWorkforce, 1, 0f, 0f, 0f) },
                AlertLots = new List<AlertLot> { new AlertLot { LotIndex = 1, Jobs = jobs, Workers = workers } },
            };
            CityReport report = new CityAnalyzer(DiagnosisEngine.Default).Analyze(new BuildingSnapshot[0], city);
            var snapshot = new CitySnapshot(report, city, new Dictionary<CoverageService, ServiceNumbers>());
            return new AlertAdvisor().Evaluate(snapshot).Single(a => a.Id == "alert|workers");
        }

        [Fact]
        public void WhenEveryWorkerIsHiredTheCardSaysToWait()
        {
            Advice card = WorkerCard(jobs: 10, workers: 10, jobless: 0);

            Assert.Equal(Severity.Watch, card.Severity);
            Assert.Equal(AlertKeys.WorkersCauseHired, card.CauseKey);
            Assert.Equal(AlertKeys.WorkersFixWait, card.FixKey);
            Assert.Null(card.NoteKey);
        }

        [Fact]
        public void WhenTheJoblessCoverTheMissingJobsTheFixIsTheRoute()
        {
            Advice card = WorkerCard(jobs: 10, workers: 0, jobless: 30);

            Assert.Equal(AlertKeys.WorkersFixRoute, card.FixKey);
            Assert.Null(card.NoteKey);
            Assert.Equal(AlertKeys.WorkersCause, card.CauseKey);
        }

        [Fact]
        public void OtherwiseTheWorkersCardIsAsBefore()
        {
            Advice card = WorkerCard(jobs: 10, workers: 0, jobless: 3);

            Assert.Equal(AlertKeys.WorkersFix, card.FixKey);
            Assert.Equal(AlertKeys.WorkersJobless, card.NoteKey);
        }

        // ---------- F3: the network numbers and words ----------

        [Fact]
        public void TheNeedIsGivenInPercentOfTheCapacityRoundedUp()
        {
            // The playtest: 1 585 of 1 640 used. 1 585 x 1.15 - 1 640 = 182.75, which is 11.1 % of 1 640: 12 %.
            Assert.Equal(12, NetworkNeed.NeededPercent(1585f, 1640f));
        }

        [Fact]
        public void TheSamePercentInAnotherUnit()
        {
            // Half of every number: the percent does not change.
            Assert.Equal(12, NetworkNeed.NeededPercent(792.5f, 820f));
        }

        [Fact]
        public void NoPercentWithoutCapacityOrWithoutNeed()
        {
            Assert.Null(NetworkNeed.NeededPercent(10f, 0f));
            Assert.Null(NetworkNeed.NeededPercent(80f, 100f));   // below the warning load: no need shown, as before
        }

        [Fact]
        public void BelowFullLoadTheNetworkIsAlmostFull()
        {
            Assert.Equal(ProblemKeys.NetworkFullCause, ProblemKeys.NetworkCause(ProblemId.NetworkOverloaded, Category.Water, 0.97f));
            Assert.Equal(ProblemKeys.NetworkFullCause, ProblemKeys.NetworkCause(ProblemId.NetworkOverloaded, Category.Energy, 0.97f));
        }

        [Fact]
        public void AtFullLoadTheGameSCauseStays()
        {
            Assert.Equal(ProblemKeys.Cause(ProblemId.NetworkOverloaded), ProblemKeys.NetworkCause(ProblemId.NetworkOverloaded, Category.Water, 1.02f));
        }

        [Fact]
        public void WasteBelowFullLoadUsesTheNearLimitCause()
        {
            Assert.Equal(ProblemKeys.Cause(ProblemId.NetworkNearLimit), ProblemKeys.NetworkCause(ProblemId.NetworkOverloaded, Category.Waste, 0.97f));
        }

        // ---------- F2: a full network: expand or build ----------

        private static BuildingReport Plant(float price, float monthly, float factor, float expandMonthly, float copy, bool open = true, bool canExpand = true, int lot = 1)
        {
            var snapshot = new BuildingSnapshot
            {
                LotIndex = lot, Category = Category.Water, IsBuilt = true, IsOpen = open, GameCanExpand = canExpand,
                ExpandPrice = price, MonthlyCost = monthly, ExpandMonthlyCost = expandMonthly, ExpandFactor = factor, CopyPrice = copy,
                X = lot, Y = 1f, Z = 2f,
            };
            return new BuildingReport(snapshot, lot, Diagnosis.Ok, 0.5f);
        }

        [Fact]
        public void TheExpansionOfThePlaytestIsChosen()
        {
            // Price 200, cost 300 a month becomes 500, capacity x2, load 0.97. Expanding costs 200 + 12 x 200 = 2 600; a new one 3 000 + 12 x 300.
            BuildingReport b = Plant(200f, 300f, 2f, 500f, 3000f);

            Assert.Same(b, NetworkChoice.Best(new[] { b }, 0.97f));
        }

        [Fact]
        public void NoExpansionWhenTheBuildingCannotExpand()
        {
            Assert.Null(NetworkChoice.Best(new[] { Plant(200f, 300f, 2f, 500f, 3000f, canExpand: false) }, 0.97f));
        }

        [Fact]
        public void BuildingANewOneIsCheaperThanExpanding()
        {
            // Expanding costs 5 000 + 12 x 200 = 7 400; a new one 1 000 + 12 x 300 = 4 600.
            Assert.Null(NetworkChoice.Best(new[] { Plant(5000f, 300f, 2f, 500f, 1000f) }, 0.97f));
        }

        [Fact]
        public void WithoutThePriceOfANewOneExpandingIsStillProposed()
        {
            Assert.NotNull(NetworkChoice.Best(new[] { Plant(5000f, 300f, 2f, 500f, 0f) }, 0.97f));
        }

        [Fact]
        public void LowLoadOrNoGrowthGivesNoExpansion()
        {
            Assert.Null(NetworkChoice.Best(new[] { Plant(200f, 300f, 2f, 500f, 3000f) }, 0.40f));   // 0.40 / 2 is below 25 %
            Assert.Null(NetworkChoice.Best(new[] { Plant(200f, 300f, 1f, 500f, 3000f) }, 0.97f));   // no more capacity
        }

        [Fact]
        public void TheCheapestPerUnitWins()
        {
            BuildingReport dear = Plant(900f, 300f, 2f, 500f, 9000f, lot: 1);
            BuildingReport cheap = Plant(200f, 300f, 2f, 500f, 9000f, lot: 2);

            Assert.Same(cheap, NetworkChoice.Best(new[] { dear, cheap }, 0.97f));
        }

        [Fact]
        public void TheNetworkCardOffersTheExpansionOfThePlaytest()
        {
            var numbers = new ServiceNumbers { CapacityPerWorker = 5f, WorkersPerBlock = 10f, CostPerWorker = 2f, CostPerLot = 100f };
            var use = new Dictionary<Category, (float, float)> { [Category.Water] = (97f, 100f) };
            var state = new CityState { Population = 5000, WaterLoad = 0.97f, NetworkUse = use };
            var building = new BuildingSnapshot
            {
                LotIndex = 1, Category = Category.Water, TypeName = "Water pump", IsBuilt = true, IsOpen = true, GameCanExpand = true,
                Users = 10f, Capacity = 100f, ExpectedCapacity = 100f, Workers = 5f, Jobs = 5f, FundingPercent = 100f, Floors = 1, MaxFloors = 2,
                ExpandPrice = 200f, MonthlyCost = 300f, ExpandMonthlyCost = 500f, ExpandFactor = 2f, CopyPrice = 3000f, X = 1f, Y = 0f, Z = 2f,
            };
            CityReport report = new CityAnalyzer(DiagnosisEngine.Default).Analyze(new[] { building }, state, new LotNeedSnapshot[0]);
            var services = Enum.GetValues(typeof(CoverageService)).Cast<CoverageService>().ToDictionary(s => s, _ => numbers);
            Advice card = new ServicesAdvisor().Evaluate(new CitySnapshot(report, state, services))
                .Single(a => a.Group != null && a.Group.IsNetwork && a.Category == Category.Water);

            Assert.Equal(ProblemKeys.NetworkExpand, card.FixKey);
            Assert.NotNull(card.Target);
            Assert.Equal(100, card.Args[4]);   // +100 % capacity in that building
        }

        // ---------- F1: the university is not the first thing to build ----------

        private static CityEconomy Schools(bool elementary, bool highSchool, float noUniversity) =>
            new CityEconomy(null, null, null, new List<SchoolStats>(), 0f, 0f, 0f) { HasElementary = elementary, HasHighSchool = highSchool, NoUniversityShare = noUniversity };

        private static IReadOnlyList<CoachAction> EducationActions(string goal, CityEconomy economy, IReadOnlyList<Advice> cards = null) =>
            GoalCoach.Actions(F4Goal(goal, goal == "ms_education90" ? 90f : 60f), new CoachInputs(null, economy, null, null, cards));

        [Fact]
        public void WithoutHighSchoolTheSixtyGoalAsksForTheHighSchoolNotTheUniversity()
        {
            IReadOnlyList<CoachAction> actions = EducationActions("ms_education60", Schools(elementary: true, highSchool: false, noUniversity: 50f));

            Assert.Contains(actions, a => a.Do.Key == CoachKeys.DoHighSchool);
            Assert.DoesNotContain(actions, a => a.Do.Key == CoachKeys.DoUniversity);
        }

        [Fact]
        public void WithAHighSchoolTheSixtyGoalNeverAsksForTheUniversity()
        {
            IReadOnlyList<CoachAction> actions = EducationActions("ms_education60", Schools(elementary: true, highSchool: true, noUniversity: 50f));

            Assert.DoesNotContain(actions, a => a.Do.Key == CoachKeys.DoUniversity);
        }

        [Fact]
        public void TheNinetyGoalAsksForTheUniversityWithAHighSchool()
        {
            IReadOnlyList<CoachAction> actions = EducationActions("ms_education90", Schools(elementary: true, highSchool: true, noUniversity: 50f));

            Assert.Contains(actions, a => a.Do.Key == CoachKeys.DoUniversity);
        }

        [Fact]
        public void WithoutElementaryTheElementaryIsTheStep()
        {
            IReadOnlyList<CoachAction> actions = EducationActions("ms_education60", Schools(elementary: false, highSchool: false, noUniversity: 0f));

            Assert.Contains(actions, a => a.Do.Key == CoachKeys.DoElementary);
            Assert.DoesNotContain(actions, a => a.Do.Key == CoachKeys.DoHighSchool);
        }

        [Fact]
        public void TheSchoolCostComesFromItsOwnCard()
        {
            var highSchoolCard = new Advice { Category = Category.Education, Service = CoverageService.HighSchool, FirstMonthly = 800f };
            var elementaryCard = new Advice { Category = Category.Education, Service = CoverageService.Elementary, FirstMonthly = 300f };

            CoachAction action = EducationActions("ms_education60", Schools(elementary: false, highSchool: false, noUniversity: 0f), new[] { highSchoolCard, elementaryCard })
                .Single(a => a.Do.Key == CoachKeys.DoElementary);

            Assert.Equal(CoachCostKind.Monthly, action.Cost.Kind);
            Assert.Equal(300.0, action.Cost.Amount);
        }

        [Fact]
        public void TheUniversityIsNotNeededBeforeFifteenThousandResidents()
        {
            Assert.Equal(15000, CityStage.ExpectedFrom(CoverageService.University));
        }

        private static List<Advice> Advise(CityState state, BuildingSnapshot[] buildings, LotNeedSnapshot[] lots)
        {
            var numbers = new ServiceNumbers { CapacityPerWorker = 5f, WorkersPerBlock = 10f, CostPerWorker = 2f, CostPerLot = 100f };
            CityReport report = new CityAnalyzer(DiagnosisEngine.Default).Analyze(buildings, state, lots);
            var services = Enum.GetValues(typeof(CoverageService)).Cast<CoverageService>().ToDictionary(s => s, _ => numbers);
            return new ServicesAdvisor().Evaluate(new CitySnapshot(report, state, services)).ToList();
        }

        [Fact]
        public void AUniversityWithThePlaytestPopulationIsInfoWithTheNewCause()
        {
            LotNeedSnapshot[] lots = Enumerable.Range(0, 5)
                .Select(i => new LotNeedSnapshot(i, true, i * 10f, 0f, 0f, new[] { new ServiceNeed(CoverageService.University, 20f, -1, -1f) }))
                .ToArray();

            Advice card = Advise(new CityState { Population = 3665 }, new BuildingSnapshot[0], lots).Single(a => a.Service == CoverageService.University);

            Assert.Equal(Severity.Info, card.Severity);
            Assert.Equal(AdviceKeys.NotNeededCauseUniversity, card.CauseKey);
        }

        [Fact]
        public void AUniversityWithFifteenThousandResidentsIsTheOldCard()
        {
            LotNeedSnapshot[] lots = Enumerable.Range(0, 5)
                .Select(i => new LotNeedSnapshot(i, true, i * 10f, 0f, 0f, new[] { new ServiceNeed(CoverageService.University, 20f, -1, -1f) }))
                .ToArray();

            List<Advice> cards = Advise(new CityState { Population = 15000 }, new BuildingSnapshot[0], lots);

            Assert.DoesNotContain(cards, a => a.CauseKey == AdviceKeys.NotNeededCauseUniversity);
        }

        // ---------- F10: the health goal without a hospital ----------

        private static CityReport CityWith(params BuildingSnapshot[] buildings) =>
            new CityAnalyzer(DiagnosisEngine.Default).Analyze(buildings, TestData.Calm());

        [Fact]
        public void WithoutAHospitalTheHealthGoalAsksForTheFirstOne()
        {
            CityReport report = CityWith();   // no hospital and no homes at risk

            IReadOnlyList<CoachAction> actions = GoalCoach.Actions(F4Goal("ms_health50", 50f), new CoachInputs(null, null, null, report));
            IReadOnlyList<CoachStep> steps = GoalCoach.Plan(F4Goal("ms_health50", 50f), new CoachInputs(null, null, null, report));

            Assert.Contains(actions, a => a.Do.Key == CoachKeys.DoFirstHospital);
            Assert.DoesNotContain(actions, a => a.Do.Key == CoachKeys.DoHospital);
            Assert.Contains(steps, s => s.Key == CoachKeys.HealthNoHospital);
        }

        [Fact]
        public void WithAHospitalTheHealthGoalDoesNotAskForAFirstOne()
        {
            CityReport report = CityWith(new BuildingSnapshot { LotIndex = 3, Category = Category.Health, Service = CoverageService.Hospital, IsBuilt = true, IsOpen = true });

            IReadOnlyList<CoachAction> actions = GoalCoach.Actions(F4Goal("ms_health50", 50f), new CoachInputs(null, null, null, report));
            IReadOnlyList<CoachStep> steps = GoalCoach.Plan(F4Goal("ms_health50", 50f), new CoachInputs(null, null, null, report));

            Assert.DoesNotContain(actions, a => a.Do.Key == CoachKeys.DoFirstHospital);
            Assert.DoesNotContain(steps, s => s.Key == CoachKeys.HealthNoHospital);
        }

        [Fact]
        public void TheFirstHospitalCostsWhatTheHealthCardSays()
        {
            var healthCard = new Advice { Category = Category.Health, FirstMonthly = 450f };
            CityReport report = CityWith();

            CoachAction action = GoalCoach.Actions(F4Goal("ms_health50", 50f), new CoachInputs(null, null, null, report, new[] { healthCard }))
                .Single(a => a.Do.Key == CoachKeys.DoFirstHospital);

            Assert.Equal(CoachCostKind.Monthly, action.Cost.Kind);
            Assert.Equal(450.0, action.Cost.Amount);
        }

        // ---------- F8: levels before the problem ----------

        private static Advice ServiceCard(CityState state, CoverageService service)
        {
            LotNeedSnapshot[] lots = Enumerable.Range(0, 5)
                .Select(i => new LotNeedSnapshot(i, true, i * 10f, 0f, 0f, new[] { new ServiceNeed(service, 20f, -1, -1f) }))
                .ToArray();
            return Advise(state, new BuildingSnapshot[0], lots).Single(a => a.Service == service);
        }

        private static CityState Police(int? population, int security = 0, bool alertsRead = true)
        {
            int[] counts = new int[(int)GameAlert.Expenses + 1];
            counts[(int)GameAlert.Security] = security;
            return new CityState { Population = population, GameAlerts = alertsRead ? counts : Array.Empty<int>() };
        }

        [Fact]
        public void APoliceWithASecurityAlertIsCritical()
        {
            Assert.Equal(Severity.Critical, ServiceCard(Police(2000, security: 1), CoverageService.Police).Severity);
        }

        [Fact]
        public void APoliceWithoutAlertsInASmallCityIsAWatch()
        {
            Assert.Equal(Severity.Watch, ServiceCard(Police(2697), CoverageService.Police).Severity);
        }

        [Fact]
        public void APoliceFromThreeThousandFiveHundredIsAWarning()
        {
            Assert.Equal(Severity.Warning, ServiceCard(Police(3500), CoverageService.Police).Severity);
        }

        [Fact]
        public void APoliceWithAlertsNotReadOrUnknownPopulationIsCritical()
        {
            Assert.Equal(Severity.Critical, ServiceCard(Police(2000, alertsRead: false), CoverageService.Police).Severity);
            Assert.Equal(Severity.Critical, ServiceCard(Police(null), CoverageService.Police).Severity);
        }

        [Fact]
        public void AHospitalAt10000IsInfoAt12000IsGetReady()
        {
            Assert.Equal(Severity.Info, ServiceCard(new CityState { Population = 10000 }, CoverageService.Hospital).Severity);
            Advice near = ServiceCard(new CityState { Population = 12000 }, CoverageService.Hospital);
            Assert.Equal(AdviceKeys.PrepareTitle, near.TitleKey);
            Assert.Equal(Severity.Watch, near.Severity);
        }

        [Fact]
        public void AHospitalAt10000GrowingFastIsGetReady()
        {
            Advice card = ServiceCard(new CityState { Population = 10000, PopulationChange30 = 900 }, CoverageService.Hospital);

            Assert.Equal(Severity.Watch, card.Severity);
        }

        [Fact]
        public void AHospitalAt15000IsTheOldCard()
        {
            Assert.Equal(AdviceKeys.NoServiceTitle, ServiceCard(new CityState { Population = 15000 }, CoverageService.Hospital).TitleKey);
        }

        [Fact]
        public void AUniversityWithFifteenThousandResidentsIsAWarning()
        {
            Advice card = ServiceCard(new CityState { Population = 15000 }, CoverageService.University);

            Assert.Equal(AdviceKeys.NoServiceTitle, card.TitleKey);
            Assert.Equal(Severity.Warning, card.Severity);
        }

        // ---------- F9: a full school gets one decision ----------

        /// <summary>A full elementary school of 50 places (100 users), with room to expand to 150, and 5 homes that need the school.</summary>
        private static Advice FullSchoolCard(float expandPrice, float expandCapacity, float monthly, float? needExpansion = null)
        {
            return FullSchoolCards(expandPrice, expandCapacity, monthly).Single(a => a.Id == "services|Elementary|shortage");
        }

        private static List<Advice> FullSchoolCards(float expandPrice, float expandCapacity, float monthly)
        {
            var building = new BuildingSnapshot
            {
                LotIndex = 1, Category = Category.Education, Kind = ServiceKind.Elementary, Service = CoverageService.Elementary,
                TypeName = "Elementary School", IsBuilt = true, IsOpen = true, GameCanExpand = true, Floors = 1, MaxFloors = 3,
                Users = 100f, Capacity = 50f, ExpectedCapacity = 50f, Workers = 5f, Jobs = 5f, FundingPercent = 100f, BuildingBudget = 100f,
                ExpandPrice = expandPrice, ExpandCapacity = expandCapacity, MonthlyCost = monthly, X = 1f, Y = 0f, Z = 1f,
            };
            // The homes are far from the school (a free site must exist for the new building; the planner needs room).
            LotNeedSnapshot[] lots = Enumerable.Range(10, 5)
                .Select(i => new LotNeedSnapshot(i, true, 500f + i * 10f, 0f, 500f, new[] { new ServiceNeed(CoverageService.Elementary, 20f, -1, -1f) }))
                .ToArray();
            var numbers = new ServiceNumbers { CapacityPerWorker = 5f, WorkersPerBlock = 10f, CostPerWorker = 2f, CostPerLot = 100f };
            var state = new CityState { Population = 5000 };
            CityReport report = new CityAnalyzer(DiagnosisEngine.Default).Analyze(new[] { building }, state, lots);
            var services = Enum.GetValues(typeof(CoverageService)).Cast<CoverageService>().ToDictionary(s => s, _ => numbers);
            return new ServicesAdvisor().Evaluate(new CitySnapshot(report, state, services)).ToList();
        }

        [Fact]
        public void ExpandingIsOneDecisionWhenItIsCheaperPerPlace()
        {
            // One decision: the card of the full school says EXPAND with its places and price; no second card says it again.
            List<Advice> cards = FullSchoolCards(expandPrice: 10f, expandCapacity: 150f, monthly: 0f);

            Assert.DoesNotContain(cards, a => a.Id == "services|Elementary|shortage");
            Assert.Single(cards, a => a.Group != null && a.Group.Problem is ProblemId.Full or ProblemId.OverCapacity);
        }

        [Fact]
        public void BuildingIsKeptWhenExpandingCostsMore()
        {
            Advice card = FullSchoolCard(expandPrice: 100000f, expandCapacity: 150f, monthly: 300f);

            Assert.Equal(AdviceKeys.FixBuild, card.FixKey);
        }

        [Fact]
        public void BuildingIsKeptWhenExpandingDoesNotCoverTheNeed()
        {
            Advice card = FullSchoolCard(expandPrice: 10f, expandCapacity: 60f, monthly: 0f);   // 10 places more: the need is 50

            Assert.Equal(AdviceKeys.FixBuild, card.FixKey);
        }

        // ---------- F11: a city with no residents ----------

        private static Advice NegativeCard(int? population)
        {
            var finance = new FinanceSnapshot
            {
                Balance = 100000, DebtTotal = 1000, DebtLimit = 1000000, ModeledGdp = 1000000, MonthlyCashFlow = -2000,
                TaxRevenue = 0, ServiceCosts = 5000, DebtRepaymentRate = 5, Taxes = Array.Empty<TaxLine>(),
            };
            var state = new CityState { Population = population, Overview = new CityOverview { Finance = finance } };
            CityReport report = new CityAnalyzer(DiagnosisEngine.Default).Analyze(new BuildingSnapshot[0], state);
            var snapshot = new CitySnapshot(report, state, new Dictionary<CoverageService, ServiceNumbers>());
            return new FinanceAdvisor().Evaluate(snapshot).Single(a => a.Id == "finance|negative");
        }

        [Fact]
        public void WithNoResidentsNoTaxRiseIsProposed()
        {
            Assert.Equal(TextKeys.FinanceNegativeFixEmpty, NegativeCard(0).FixKey);
        }

        [Fact]
        public void WithAnUnknownPopulationTheFixIsAsBefore()
        {
            Assert.NotEqual(TextKeys.FinanceNegativeFixEmpty, NegativeCard(null).FixKey);
            Assert.NotEqual(TextKeys.FinanceNegativeFixEmpty, NegativeCard(3000).FixKey);
        }

        // ---------- Second round: found in the game ----------

        [Fact]
        public void AUtilityCostAfterExpandAddsTheWagesOfTheNewJobs()
        {
            Assert.Equal(1300f, NetworkChoice.MonthlyAfterExpand(900f, 4, 8, 100f, 1f));   // the gas plant of the playtest
            Assert.Equal(0f, NetworkChoice.MonthlyAfterExpand(0f, 4, 8, 100f, 1f));
        }

        [Fact]
        public void TheDebtGoalHasNoValueWhileTheGameHasNotReadTheDebt()
        {
            Assert.True(MilestoneRules.DebtNotReady("ms_debt", 0f, 51045.0));
            Assert.False(MilestoneRules.DebtNotReady("ms_debt", 0f, 0.0));
            Assert.False(MilestoneRules.DebtNotReady("ms_debt", 107f, 51045.0));
            Assert.False(MilestoneRules.DebtNotReady("ms_health50", 0f, 51045.0));
        }

        [Fact]
        public void AnEmptyPopulationHistoryIsNotAChange()
        {
            Assert.Null(CityStage.ChangeFrom(3785, 0));
            Assert.Equal(85, CityStage.ChangeFrom(3785, 3700));
            Assert.Equal(0, CityStage.ChangeFrom(0, 0));
        }

        [Theory]
        [InlineData(false, 1, false, Severity.Watch, AdviceKeys.PrepareStarFix)]
        [InlineData(true, 1, false, Severity.Info, AdviceKeys.NotNeededFix)]
        [InlineData(false, 1, true, Severity.Info, AdviceKeys.NotNeededFix)]
        [InlineData(false, 5, false, Severity.Info, AdviceKeys.NotNeededFix)]
        public void AHospitalIsGetReadyWhileTheNextStarNeedsHealth(bool met, int stars, bool cheated, Severity severity, string fix)
        {
            MilestoneSnapshot milestones = new()
            {
                Stars = stars,
                Cheated = cheated,
                Goals = new[] { new MilestoneGoalView { LabelKey = "ms_health50", Value = 1f, Target = 50f, Met = met } },
            };
            Advice card = ServiceCard(new CityState { Population = 3785, Overview = new CityOverview { Milestones = milestones } }, CoverageService.Hospital);
            Assert.Equal(severity, card.Severity);
            Assert.Equal(fix, card.FixKey);
        }

        [Theory]
        [InlineData(true, 0)]
        [InlineData(false, 1)]
        public void LandValueIsNotAnAlarmJustAfterALoad(bool settling, int expected)
        {
            DemandSnapshot demand = new(new[] { new DemandLine(TaxClass.LowIncome, 5f, 0f, 0f, 0f, 0, 0f) });
            CityState state = new()
            {
                Population = 3913,
                WealthHomes = new[] { new HomeWealthInput { LotIndex = 1, Class = HomeClass.Low, Occupants = 40, LowLandValuePasses = 3 } },
                GameAlerts = Enumerable.Range(0, (int)GameAlert.Expenses + 1).Select(i => i == (int)GameAlert.LandValue ? 9 : 0).ToArray(),
                Overview = new CityOverview { Demand = demand, Settling = settling },
            };
            CityReport report = new CityAnalyzer(DiagnosisEngine.Default).Analyze(new BuildingSnapshot[0], state, new LotNeedSnapshot[0]);
            Assert.Equal(expected, report.HomeRisks.Count);
            CitySnapshot city = new(report, state, new Dictionary<CoverageService, ServiceNumbers>());
            Assert.Equal(expected, new AlertAdvisor().Evaluate(city).Count(a => a.Id == "alert|land"));
        }

        [Fact]
        public void ExpandOfASchoolAddsOnlyTheWagesOfTheNewWorkers()
        {
            static float Added(float after) => NetworkChoice.AddedMonthly(
                new BuildingSnapshot { ExpectedCapacity = 320f, ExpandCapacity = 400f, MonthlyCost = 420f, ExpandMonthlyCost = after });
            Assert.Equal(80f, Added(500f));   // the elementary school of the playtest
            Assert.Equal(105f, Added(0f));
        }

        [Theory]
        [InlineData(4229, 12)]
        [InlineData(15000, 5)]
        public void ThePulseDoesNotAskForAUniversityTooEarly(int population, int variable)
        {
            float[] values = Enumerable.Repeat(80f, 69).ToArray();
            values[5] = 0f;    // no university
            values[12] = 40f;  // school coverage
            PulseCatalog.Indicator education = PulseCatalog.Indicators.Single(i => i.NameKey == "edulvl");
            Assert.Equal(variable, PulseCatalog.Weakest(education.Parts, values, population)?.Part.Variable);
        }

        [Fact]
        public void TheOpeningOfABuildingIsNotItsPace()
        {
            static UsageTrend Of(params float[] users) => UsageTrend.From(users.Select(u => new UsageSample(u, 5959f)).ToList());
            Assert.Null(Of(0f, 4590f).MonthsToFull);              // the new hospital of the playtest: was "full in 1 month"
            Assert.Null(Of(0f, 1200f, 4590f).MonthsToFull);
            Assert.Equal(6, Of(0f, 4590f, 4790f).MonthsToFull);   // from the second month on, the real pace
            Assert.Equal(0, Of(0f, 6000f).MonthsToFull);          // full is full
        }

        [Theory]
        [InlineData(40f, 0)]
        [InlineData(300f, 0)]   // 1.4.1 B1: under one reach (400 m) people walk
        [InlineData(700f, 1)]   // 1.4.1 B1: at 700 m about half of them drive
        [InlineData(900f, 1)]
        public void ANewBusLineNeedsJobsFartherThanAWalk(float jobMeters, int proposals)
        {
            StopPlan plan = LinePlanHint.Plan(new[] { new SuggestedStop(0f, 0f, 0f, 4590, 0, 0) }, null,
                new[] { new LotPoint(jobMeters, 0f, 0, 2307) }, 400f);
            Assert.Equal(proposals, plan.Proposals.Count);
            Assert.Equal(proposals == 0, plan.Walkable);
        }

        [Fact]
        public void EachSchoolTypeHasItsOwnCard()
        {
            static BuildingReport School(int lot, string type) => new(
                new BuildingSnapshot { LotIndex = lot, Category = Category.Education, TypeName = type, IsBuilt = true, IsOpen = true, Users = 108f, Capacity = 100f },
                lot, Diagnosis.Warning(ProblemId.Full, 108), 1.08f);
            IReadOnlyList<ProblemGroup> groups = ProblemGrouper.Build(new[] { School(1, "Primary"), School(2, "Secondary"), School(3, "Primary") }, new CityState());
            Assert.Equal(2, groups.Count);
            Assert.Equal(2, groups.Single(g => g.Kind == "Primary").Buildings.Count);
            Assert.NotEqual(groups[0].Key, groups[1].Key);
        }

        [Theory]
        [InlineData(5694, 128, 0.27f)]
        [InlineData(5694, -20, 0f)]
        [InlineData(0, 128, 0f)]
        [InlineData(1000, 500, 1f)]
        public void TheGrowthOfAYearIsReadFromTheLastMonth(int population, int change30, float expected)
        {
            Assert.Equal(expected, ServicePlanner.GrowthShare(population, change30), 2);
        }

        [Fact]
        public void ANewSchoolIsSizedForAYearOfGrowth()
        {
            // The playtest: a full elementary school at its maximum size, 22 users too many, and +128 residents a month.
            var school = new BuildingSnapshot
            {
                LotIndex = 900, Category = Category.Education, Service = CoverageService.Elementary, TypeName = "Primary",
                IsBuilt = true, IsOpen = true, X = 0f, Users = 512f, Capacity = 490f, ExpectedCapacity = 490f,
                Workers = 10f, Jobs = 10f, FundingPercent = 100f, Floors = 6, MaxFloors = 6,
            };
            LotNeedSnapshot[] lots = Enumerable.Range(0, 40)
                .Select(i => new LotNeedSnapshot(i, true, i * 10f, 0f, 0f, new[] { new ServiceNeed(CoverageService.Elementary, 12.8f, 900, i * 10f) }))
                .ToArray();
            ServiceNumbers numbers = new() { CapacityPerWorker = 5f, WorkersPerBlock = 4f, CostPerWorker = 2f, CostPerLot = 100f };
            CityReport report = new CityAnalyzer(DiagnosisEngine.Default).Analyze(new[] { school }, new CityState(), lots);
            CapacityBalance balance = CapacityBalance.Of(CoverageService.Elementary, report.Buildings, report.LotNeeds, numbers);

            ServiceDecision now = ServicePlanner.Decide(balance, report.LotNeeds, numbers, 0f);
            ServiceDecision ahead = ServicePlanner.Decide(balance, report.LotNeeds, numbers, 0f, 0.27f);
            Assert.True(now.Action == ServiceAction.Build, now.Action + " / " + ahead.Action);
            Assert.Equal(ServiceAction.Build, ahead.Action);
            Assert.True(ahead.Building.Blocks > now.Building.Blocks, ahead.Building.Blocks + " > " + now.Building.Blocks);
        }

        [Fact]
        public void AFullBuildingIsToldOnceWithTheBestFix()
        {
            BuildingReport police = new(new BuildingSnapshot { LotIndex = 7, Category = Category.Security, Service = CoverageService.Police, IsBuilt = true, IsOpen = true },
                7, Diagnosis.Warning(ProblemId.Full, 101), 1.01f);
            ProblemGroup group = new(Category.Security, ProblemId.Full, Severity.Warning, new[] { police }, 6383f, 6300f, 0f);
            Advice groupCard = new() { Id = "buildings|Security|Full", Group = group, Category = Category.Security };

            // The fix is to EXPAND the full building: one card, the group card with places, price, monthly cost and buttons.
            Advice expand = new() { Id = "services|Police|shortage", Service = CoverageService.Police, FixKey = AdviceKeys.FixExpandCheaper,
                Args = new object[] { CoverageService.Police, 6383, 6300, police } };
            List<Advice> cards = new() { expand, groupCard };
            ServicesAdvisor.OneCardForOneFact(cards);
            Assert.Equal(new[] { groupCard }, cards);

            // A new building with a plan: one card, the one with the plan.
            Advice build = expand with { FixKey = AdviceKeys.FixBuild, Plan = new AdvicePlan() };
            cards = new() { build, groupCard };
            ServicesAdvisor.OneCardForOneFact(cards);
            Assert.Equal(new[] { build }, cards);

            // Another fix (more funding): both cards stay.
            Advice improve = expand with { FixKey = AdviceKeys.FixImprove };
            cards = new() { improve, groupCard };
            ServicesAdvisor.OneCardForOneFact(cards);
            Assert.Equal(2, cards.Count);
        }

        [Fact]
        public void AnExpandedBuildingIsForecastWithItsNewPlaces()
        {
            // 1.3.2 playtest: a high school went from 600 to 872 places and the card still said "full in about 2 months".
            var samples = new[] { new UsageSample(500f, 600f), new UsageSample(540f, 600f), new UsageSample(579f, 600f) };

            Assert.Equal(1, UsageTrend.From(samples).MonthsToFull);
            Assert.Equal(8, UsageTrend.From(samples, 579f, 872f).MonthsToFull);   // 293 places at about 40 a month
        }
    }
}
