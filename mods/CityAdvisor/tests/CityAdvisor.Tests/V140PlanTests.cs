using System;
using System.Collections.Generic;
using System.Linq;
using CityAdvisor.src.Core.Advising;
using CityAdvisor.src.Core.Analysis;
using CityAdvisor.src.Core.Coverage;
using CityAdvisor.src.Core.City;
using CityAdvisor.src.Core.Domain;
using CityAdvisor.src.Core.Localization;
using CityAdvisor.src.Core.Outcomes;
using CityAdvisor.src.Core.Planning;
using CityAdvisor.src.Core.Rules;
using Xunit;

namespace CityAdvisor.Tests
{
    /// <summary>1.4.0: the goal plans, from the round 3 playtest.</summary>
    public class V140PlanTests
    {
        private static readonly MilestoneGoalView Pop50k = new() { LabelKey = "ms_pop50k", Value = 11_774f, Target = 50_000f };

        private static CoachInputs Inputs(float unemployment, float jobDemand, float residentialDemand)
        {
            var pulse = new PulseSnapshot
            {
                Indicators = new[] { new PulseIndicator { Variable = 14, Parts = new[] { new PulsePart("rby", 61f), new PulsePart("environ", 49f) } } },
            };
            CityReport report = new CityAnalyzer(DiagnosisEngine.Default).Analyze(new BuildingSnapshot[0], new CityState());
            var economy = new CityEconomy(null, null, null, Array.Empty<SchoolStats>(), unemployment, residentialDemand, jobDemand);
            return new CoachInputs(null, economy, pulse, report);
        }

        [Fact]
        public void WithUnemploymentAndBusinessDemandTheResidentsPlanAsksForJobsFirst()
        {
            // Round 3: unemployment 8 %, businesses want about 450 jobs, 72 residents want to come.
            CoachInputs input = Inputs(8f, 450f, 72f);

            IReadOnlyList<CoachAction> actions = GoalCoach.Actions(Pop50k, input);
            Assert.Equal(CoachKeys.DoJobs, actions[0].Do.Key);
            Assert.DoesNotContain(actions, a => a.Do.Key == CoachKeys.DoHomes);

            IReadOnlyList<CoachStep> steps = GoalCoach.Plan(Pop50k, input);
            Assert.Equal(CoachKeys.Jobs, steps[0].Key);
        }

        [Theory]
        [InlineData(5f, 450f)]   // Low unemployment: homes still help
        [InlineData(9f, 4f)]     // Businesses ask for almost nothing
        public void WithoutAJobsLimitThePlanStaysAsBefore(float unemployment, float jobDemand)
        {
            CoachInputs input = Inputs(unemployment, jobDemand, 72f);

            IReadOnlyList<CoachAction> actions = GoalCoach.Actions(Pop50k, input);
            Assert.DoesNotContain(actions, a => a.Do.Key == CoachKeys.DoJobs);
            Assert.Contains(actions, a => a.Do.Key == CoachKeys.DoHomes);
            Assert.NotEqual(CoachKeys.Jobs, GoalCoach.Plan(Pop50k, input)[0].Key);
        }
        // ---------- R9: a new business is still hiring ----------

        private static Advice WorkerCard(int? ageMonths, int jobs = 329, int workers = 0, int jobless = 502)
        {
            int[] counts = new int[(int)GameAlert.Expenses + 1];
            counts[(int)GameAlert.NoWorkforce] = 1;
            var market = new JobsSnapshot
            {
                Workforce = 6000, Jobless = jobless, Rate = 100f * jobless / 6000f, ShownRate = 8f, FreeBusinessJobs = 0,
                Sectors = new List<SectorJobs>(), ResidentialDemand = 16, LC = 10000, MC = 2000, UC = 0,
            };
            var city = new CityState
            {
                Population = 12107, GameAlerts = counts, Jobs = market,
                AlertSpots = new List<AlertSpot> { new AlertSpot(GameAlert.NoWorkforce, 1, 0f, 0f, 0f) },
                AlertLots = new List<AlertLot> { new AlertLot { LotIndex = 1, Jobs = jobs, Workers = workers, AgeMonths = ageMonths } },
            };
            CityReport report = new CityAnalyzer(DiagnosisEngine.Default).Analyze(new BuildingSnapshot[0], city);
            var snapshot = new CitySnapshot(report, city, new Dictionary<CoverageService, ServiceNumbers>());
            return new AlertAdvisor().Evaluate(snapshot).Single(a => a.Id == "alert|workers");
        }

        [Fact]
        public void ABusinessBuiltLastMonthIsStillHiringSoTheCardSaysToWait()
        {
            // Round 3: a factory one month old, 329 jobs, no workers yet; the game marks it.
            Advice card = WorkerCard(ageMonths: 1);

            Assert.Equal(Severity.Watch, card.Severity);
            Assert.Equal(AlertKeys.WorkersFixNew, card.FixKey);
            Assert.Equal(AlertKeys.WorkersCause, card.CauseKey);
        }

        [Theory]
        [InlineData(3)]     // Old enough: the jobless cover it, so the fix is the route
        [InlineData(null)]  // Age not read: as before
        public void AnOlderOrUnknownBusinessKeepsTheRouteFix(int? age)
        {
            Assert.Equal(AlertKeys.WorkersFixRoute, WorkerCard(ageMonths: age).FixKey);
        }

        [Fact]
        public void JustAfterALoadThePlanWaitsForTheMaps()
        {
            CoachInputs settled = Inputs(9f, 450f, 72f);
            var state = new CityState { Overview = new CityOverview { Settling = true } };
            CoachInputs loading = settled with { Report = new CityAnalyzer(DiagnosisEngine.Default).Analyze(new BuildingSnapshot[0], state) };

            Assert.Equal(CoachKeys.Settling, Assert.Single(GoalCoach.Plan(Pop50k, loading)).Key);
            Assert.Empty(GoalCoach.Actions(Pop50k, loading));
            Assert.NotEmpty(GoalCoach.Actions(Pop50k, settled));
        }
    }
}
