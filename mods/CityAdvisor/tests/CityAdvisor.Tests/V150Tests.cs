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
using CityAdvisor.src.Core.Transit;
using Xunit;

namespace CityAdvisor.Tests
{
    /// <summary>Release 1.5.0 (design notes of 1.5.0): P1 middle-class goal, P2 tax plan, P3 slow lines, P4 map labels, P5 relief button.</summary>
    public class V150Tests
    {
        private static readonly ServiceNumbers Numbers = new()
        {
            CapacityPerWorker = 10f, WorkersPerBlock = 10f, CostPerWorker = 100f, CostPerLot = 500f, FundingPercent = 100f, WageIndex = 1f,
        };

        private static BuildingSnapshot School(int lot, float users, float capacity, bool canExpand)
        {
            return new BuildingSnapshot
            {
                LotIndex = lot, Category = Category.Education, Service = CoverageService.Elementary, Kind = ServiceKind.Elementary,
                TypeName = "Elementary School", IsBuilt = true, IsOpen = true, Users = users, Capacity = capacity, ExpectedCapacity = capacity,
                Workers = 10f, Jobs = 10f, FundingPercent = 100f, Floors = 3, MaxFloors = 3, GameCanExpand = canExpand, BlockCapacity = 100f,
            };
        }

        private static List<LotNeedSnapshot> Homes()
        {
            var homes = new List<LotNeedSnapshot>();
            for (int i = 0; i < 11; i++)
            {
                float x = 1000f + (i * 20f);
                homes.Add(new LotNeedSnapshot(100 + i, true, x, 0f, 0f, new[] { new ServiceNeed(CoverageService.Elementary, 10f, 1, x) }));
            }
            return homes;
        }

        // ---------- P5 (R5): the "nearly full, at maximum size" card gets the relief plan of the full card ----------

        [Fact]
        public void P5_NearlyFullAtMaximumIsReliefCandidateAtNearlyFullThreshold()
        {
            List<LotNeedSnapshot> lots = Homes();
            CityReport report = new CityAnalyzer(DiagnosisEngine.Default).Analyze(new[] { School(1, 97f, 100f, false) }, TestData.Calm(), lots);
            CapacityBalance balance = CapacityBalance.Of(CoverageService.Elementary, report.Buildings, lots, Numbers);

            Assert.Empty(ReliefPlanner.FullAtMax(balance));
            Assert.Single(ReliefPlanner.FullAtMax(balance, Thresholds.NearlyFull));
        }

        [Fact]
        public void P5_NearlyFullAtMaximumBelowThresholdIsNotCandidate()
        {
            List<LotNeedSnapshot> lots = Homes();
            CityReport report = new CityAnalyzer(DiagnosisEngine.Default).Analyze(new[] { School(1, 90f, 100f, false) }, TestData.Calm(), lots);
            CapacityBalance balance = CapacityBalance.Of(CoverageService.Elementary, report.Buildings, lots, Numbers);

            Assert.Empty(ReliefPlanner.FullAtMax(balance, Thresholds.NearlyFull));
        }

        [Fact]
        public void P5_NearlyFullSchoolThatCanExpandIsNotCandidate()
        {
            List<LotNeedSnapshot> lots = Homes();
            CityReport report = new CityAnalyzer(DiagnosisEngine.Default).Analyze(new[] { School(1, 97f, 100f, true) }, TestData.Calm(), lots);
            CapacityBalance balance = CapacityBalance.Of(CoverageService.Elementary, report.Buildings, lots, Numbers);

            Assert.Empty(ReliefPlanner.FullAtMax(balance, Thresholds.NearlyFull));
        }

        // ---------- P2: the tax plan ----------

        private static MilestoneGoalView Goal(string label, float target) => new() { LabelKey = label, Target = target, AtMost = true, Met = false, Value = 99f, Unit = "%" };

        /// <summary>The San Donato case of the design (21/12/2026): high-income tax 20 % with no income, low 16 %, middle 15 %, balance −40.</summary>
        private static FinanceSnapshot SanDonato() => new()
        {
            MonthlyCashFlow = -40.0,
            Taxes = new[]
            {
                new TaxLine(TaxClass.LowIncome, 16f, 54338f), new TaxLine(TaxClass.MiddleIncome, 15f, 6627f), new TaxLine(TaxClass.HighIncome, 20f, 0f),
            },
        };

        private static CityReport ReportWith(CityOverview overview) => new(new List<BuildingReport>(), new List<CategorySummary>(), new List<ProblemGroup>())
        {
            Overview = overview,
        };

        private static CityReport ReportWithDemand(params DemandLine[] lines) => ReportWith(new CityOverview { Demand = new DemandSnapshot(lines) });

        [Fact]
        public void P2_AClassNobodyPaysGoesToTheGoalForNothingFirst()
        {
            var input = new CoachInputs(SanDonato(), null, null, null);

            CoachAction first = GoalCoach.Actions(Goal("ms_taxes10", 10f), input)[0];

            Assert.Equal(CoachKeys.DoTaxClassFree, first.Do.Key);
            Assert.Equal(CoachCostKind.Free, first.Cost.Kind);
            Assert.Equal(TextKeys.CityTaxHighIncome, ((TextRef)first.Do.Args[0]).Key);
            Assert.Equal(10, (int)first.Do.Args[1]);
        }

        [Fact]
        public void P2_TheFreeStepAppearsWhenTheBalanceIsPositiveToo()
        {
            FinanceSnapshot f = SanDonato() with { MonthlyCashFlow = 5000.0 };

            IReadOnlyList<CoachAction> actions = GoalCoach.Actions(Goal("ms_taxes10", 10f), new CoachInputs(f, null, null, null));

            Assert.Contains(actions, a => a.Do.Key == CoachKeys.DoTaxClassFree);
        }

        [Fact]
        public void P2_ClassStepsAreCheapestFirstWithTheLossOfEachClass()
        {
            var input = new CoachInputs(SanDonato(), null, null, null);

            List<CoachAction> steps = GoalCoach.Actions(Goal("ms_taxes10", 10f), input).Where(a => a.Do.Key == CoachKeys.DoTaxClassTo).ToList();

            Assert.Equal(2, steps.Count);
            Assert.Equal(TextKeys.CityTaxMiddleIncome, ((TextRef)steps[0].Do.Args[0]).Key);   // 6,627 × 5 / 15 = 2,209: the cheaper first
            Assert.Equal(2209.0, steps[0].Cost.Amount, 0);
            Assert.Equal(TextKeys.CityTaxLowIncome, ((TextRef)steps[1].Do.Args[0]).Key);    // 54,338 × 6 / 16 = 20,377
            Assert.Equal(20377.0, steps[1].Cost.Amount, 0);
            Assert.Equal(CoachCostKind.Taxes, steps[1].Cost.Kind);
        }

        [Fact]
        public void P2_TheLowIncomeClassStepSaysTheWealthOfOnePoint()
        {
            var low = new ClassStats(60000, 40, 30f, 0, 60f, 0f, 0f, 20f, 0f);
            var input = new CoachInputs(SanDonato(), new CityEconomy(low, null, null, new List<SchoolStats>(), 0f, 0f, 0f), null, null);

            CoachAction step = GoalCoach.Actions(Goal("ms_taxes10", 10f), input).Single(a => a.Do.Key == CoachKeys.DoTaxClassTo && a.Effect != null);

            Assert.Equal(CoachKeys.EffectWealthPerPoint, step.Effect.Key);
            Assert.Equal(0.6f, (float)step.Effect.Args[0], 1);
        }

        [Fact]
        public void P2_TheFundingStepRaisesTheSectorThatPaysMostAndIsNotInSurplus()
        {
            FinanceSnapshot f = SanDonato() with { Taxes = SanDonato().Taxes.Concat(new[] { new TaxLine(TaxClass.BasicRetail, 20f, 40000f), new TaxLine(TaxClass.BasicOffice, 10f, 30000f), new TaxLine(TaxClass.BasicIndustry, 10f, 5000f) }).ToArray() };
            CityReport report = ReportWithDemand(
                new DemandLine(TaxClass.BasicRetail, 5f, 100f, -100f, 5f, 100, 20f),       // needs people: 2,000 a point, chosen
                new DemandLine(TaxClass.BasicOffice, -20f, 100f, -100f, -20f, 100, 10f),  // surplus: never chosen (3,000 a point)
                new DemandLine(TaxClass.BasicIndustry, 0f, 100f, -100f, 0f, 100, 10f));    // balance: 500 a point, pays less
            var input = new CoachInputs(f, null, null, report);

            CoachAction funding = GoalCoach.Actions(Goal("ms_taxes10", 10f), input).Single(a => a.Do.Key == CoachKeys.DoFundingTax);

            Assert.Equal(CoachKeys.DoFundingTax, funding.Do.Key);
            Assert.Equal(TextKeys.CityTaxBasicRetail, ((TextRef)funding.Do.Args[0]).Key);
            Assert.Equal(2000.0, ((MoneyArg)funding.Effect.Args[0]).Value, 1);     // 40,000 / 20 per point
            Assert.Equal(0.6f, (float)funding.Effect.Args[1], 1);                  // 1/160 of the investment, in percent
            Assert.Equal(CoachCostKind.None, funding.Cost.Kind);
        }

        [Theory]
        [InlineData(null, true)]
        [InlineData(0.8875f, true)]    // 1 - (20 - 2) / 160: the base game
        [InlineData(0.5f, false)]      // Another rule: the step stays, without the investment, and says why
        public void TheFundingStepShowsTheInvestmentOnlyWhenTheRuleIsTheGames(float? game, bool shown)
        {
            FinanceSnapshot f = SanDonato() with { Taxes = SanDonato().Taxes.Concat(new[] { new TaxLine(TaxClass.BasicRetail, 20f, 40000f, game) }).ToArray() };
            var input = new CoachInputs(f, null, null, ReportWithDemand(new DemandLine(TaxClass.BasicRetail, 5f, 100f, -100f, 5f, 100, 20f)));

            CoachAction funding = GoalCoach.Actions(Goal("ms_taxes10", 10f), input).Single(a => a.Do.Key == CoachKeys.DoFundingTax);

            Assert.Equal(shown ? CoachKeys.EffectFundingGain : CoachKeys.EffectFundingUnknown, funding.Effect.Key);
            Assert.Equal(2000.0, ((MoneyArg)funding.Effect.Args[0]).Value, 1);
        }

        [Fact]
        public void P2_NoSectorWithDemandToSpareMeansNoFundingStep()
        {
            FinanceSnapshot f = SanDonato() with { Taxes = SanDonato().Taxes.Concat(new[] { new TaxLine(TaxClass.BasicRetail, 20f, 40000f) }).ToArray() };
            var input = new CoachInputs(f, null, null, ReportWithDemand(new DemandLine(TaxClass.BasicRetail, -80f, 100f, -100f, -80f, 100, 20f)));

            // The retail sector at -80 is at risk of abandonment: raising its tax would make it worse.
            Assert.Null(GoalCoach.FundingSector(input, f));
            Assert.DoesNotContain(GoalCoach.Actions(Goal("ms_taxes10", 10f), input), a => a.Do.Key == CoachKeys.DoFundingTax);
        }

        [Fact]
        public void P2_TheFundingStepNeedsTheDemandToBeKnown()
        {
            FinanceSnapshot f = SanDonato() with { Taxes = SanDonato().Taxes.Concat(new[] { new TaxLine(TaxClass.BasicRetail, 20f, 40000f) }).ToArray() };
            var input = new CoachInputs(f, null, null, null);

            Assert.Null(GoalCoach.FundingSector(input, f));
        }

        [Fact]
        public void P2_EachPointOfASectorTakesOneOneHundredAndSixtieth()
        {
            Assert.Equal(1.0, FinanceMath.SectorInvestment(2.0), 9);
            Assert.Equal(1.0 / 160.0, FinanceMath.SectorInvestmentDrop(20.0), 9);
            Assert.Equal(0.0, FinanceMath.SectorInvestment(200.0), 9);
        }

        [Fact]
        public void P2_TheFundGainsItsRateOfTwoPercentAtMostAndItsReservesCutInflationByAtMostAPoint()
        {
            Assert.Equal(2.0, FinanceMath.FundMonthlyGain(1200.0, 3.2), 6);     // 1,200 × min(3.2, 2) / 100 / 12
            Assert.Equal(0.5, FinanceMath.FundMonthlyGain(300.0, 2.0), 6);
            Assert.Equal(1.0, FinanceMath.ReserveInflationEffect(1000.0, 200.0, 100.0), 6);   // (1,000 − 200) / (6 × 100) is above 1
            Assert.Equal(100.0 / 600.0, FinanceMath.ReserveInflationEffect(300.0, 200.0, 100.0), 6);
            Assert.Equal(0.0, FinanceMath.ReserveInflationEffect(100.0, 200.0, 100.0), 6);   // below the debt: nothing
        }

        [Fact]
        public void P2_TheFundCardSaysItsMonthlyGainAndTheInflation()
        {
            var f = new FinanceSnapshot
            {
                Balance = 500000.0, MonthlyCashFlow = 5000.0, ServiceCosts = 100000.0, ManualStep = 1000.0, InvestStep = 1000.0,   // 3 months of costs kept
                Reserves = 0.0, ReserveMax = 100000.0, InflationRate = 3.2f, TaxRevenue = 120000.0,
            };
            var city = new CityState { Overview = new CityOverview { Finance = f } };
            Advice card = new FinanceAdvisor().Evaluate(new CitySnapshot(null, city, new Dictionary<CoverageService, ServiceNumbers>()))
                .Single(a => a.Id == "finance|idleFund");

            TextRef gain = Assert.Single(card.FixAfter);
            Assert.Equal(TextKeys.FinanceIdleFundGain, gain.Key);
            double amount = ((MoneyArg)card.Args[0]).Value;   // the money moved into the fund; the reserves are 0 before
            Assert.Equal(amount, ((MoneyArg)gain.Args[0]).Value, 3);
            Assert.Equal(FinanceMath.FundMonthlyGain(amount, 2.0), ((MoneyArg)gain.Args[1]).Value, 3);   // 3.2 % inflation: the fund earns 2 % a year
            Assert.Equal(2, (int)gain.Args[2]);
        }

        // ---------- P1: the middle-class goal ----------

        private static HomeWealthInput Home(int residents, float wealth, HomeClass c = HomeClass.Low, int lot = 1) => new()
        {
            LotIndex = lot, Class = c, Residents = residents, Occupants = residents, GameWealth = wealth,
        };

        [Fact]
        public void P1_WhereTheCityIsHeadingIsMiddlePlusHighOverThePopulation()
        {
            var p = new ClassPotentials(1000, 0f, 500f, 300f, 200f);

            Assert.Equal(50f, MiddleGoal.Heading(p).Value, 3);
            Assert.Null(MiddleGoal.Heading(null));
        }

        [Fact]
        public void P1_AHomeIsInTheMiddleOrHighClassByTheGameShares()
        {
            // Middle + high = clamp01((w − 40) / 30): 55 gives 0.5, 100 gives 1, 30 gives 0.
            Assert.Equal(0.5, MiddleGoal.Share(new[] { Home(100, 55f) }, 0f).Value, 6);
            Assert.Equal(1.0, MiddleGoal.Share(new[] { Home(100, 100f, HomeClass.High) }, 0f).Value, 6);
            Assert.Equal(0.0, MiddleGoal.Share(new[] { Home(100, 30f) }, 0f).Value, 6);
        }

        [Fact]
        public void P1_AStepsWealthGivesItsPointsOfTheGoal()
        {
            // 15 more wealth takes a home from 55 (share 0.5) to 70 (share 1): +50 points of the city's share.
            Assert.Equal(50f, MiddleGoal.PointsOf(new[] { Home(100, 55f) }, 15f).Value, 3);
            Assert.Null(MiddleGoal.PointsOf(null, 15f));
        }

        private static CityReport ReportWithPotentials(ClassPotentials p) => ReportWith(new CityOverview { Classes = p });

        [Fact]
        public void P1_TheMiddleGoalPlanStartsWithTheHomesAtRiskAndSaysWhereTheCityIsHeading()
        {
            var low = new ClassStats(100, 10, 30f, 0, 60f, 0f, 0f, 60f, 0f);
            var abandon = new Advice
            {
                Id = ClassOutlookAdvisor.IdPrefix + HomeClass.Middle, TitleKey = WealthKeys.ClassCardTitleAbandon, Severity = Severity.Warning,
                Domain = AdviceDomain.Services,
            };
            var input = new CoachInputs(null, new CityEconomy(low, null, null, new List<SchoolStats>(), 0f, 0f, 0f), null,
                ReportWithPotentials(new ClassPotentials(1000, 0f, 500f, 300f, 200f)), new[] { abandon }, new[] { Home(100, 30f) });

            IReadOnlyList<CoachStep> steps = GoalCoach.Plan(Goal("ms_middle", 50f), input);

            Assert.Equal(CoachKeys.ClassProtectMiddle, steps[0].Key);
            CoachStep heading = steps.Single(s => s.Key == CoachKeys.ClassHeading);
            Assert.Equal(50f, (float)heading.Args[0], 3);
        }

        [Fact]
        public void P1_TheMiddleGoalSaysTheShareWithAllStepsAndWhatIsMissing()
        {
            // Productivity 60: the productivity brake is 40 × 0.42 = 16.8 points of wealth. A home of 30 gives 16.8 more: 46.8, share 0.227.
            var low = new ClassStats(100, 10, 30f, 0, 60f, 0f, 0f, 60f, 0f);
            var input = new CoachInputs(null, new CityEconomy(low, null, null, new List<SchoolStats>(), 0f, 0f, 0f), null, null, null, new[] { Home(100, 30f) });

            CoachStep summary = GoalCoach.Plan(Goal("ms_middle", 50f), input).Single(s => s.Key == CoachKeys.ClassAllStepsShort);

            Assert.Equal(23, (int)summary.Args[0]);
            Assert.Equal(50, (int)summary.Args[1]);
            Assert.Equal(27, (int)summary.Args[2]);
        }

        [Fact]
        public void P1_AStepSaysItsPointsOfTheGoal()
        {
            var low = new ClassStats(100, 10, 30f, 0, 60f, 0f, 0f, 60f, 0f);
            var input = new CoachInputs(null, new CityEconomy(low, null, null, new List<SchoolStats>(), 0f, 0f, 0f), null, null, null, new[] { Home(100, 30f) });

            CoachAction productivity = GoalCoach.Actions(Goal("ms_middle", 50f), input).Single(a => a.Effect != null && a.Effect.Key.StartsWith(CoachKeys.EffectWealthGoal, StringComparison.Ordinal));

            Assert.Equal(CoachKeys.EffectWealthGoal, productivity.Effect.Key);   // 23 points: the plural text
            Assert.Equal(23, (int)productivity.Effect.Args[1]);
        }

        [Fact]
        public void P1_AStepUnderOnePointSaysSo()
        {
            // Productivity 98.57: the brake is 1.43 × 0.42 = 0.6 points; a home at 30 stays under the middle line, so the goal gains nothing.
            var low = new ClassStats(100, 10, 30f, 0, 98.57f, 0f, 0f, 60f, 0f);
            var input = new CoachInputs(null, new CityEconomy(low, null, null, new List<SchoolStats>(), 0f, 0f, 0f), null, null, null, new[] { Home(100, 30f) });

            CoachAction action = GoalCoach.Actions(Goal("ms_middle", 50f), input).Single();

            Assert.Equal(CoachKeys.EffectWealthGoalLess, action.Effect.Key);
        }

        // ---------- P3: the streets that slow a line ----------

        [Fact]
        public void P3_TheStreetThatLosesMostOfTheTimeIsFirst()
        {
            var edges = new[]
            {
                new RouteEdge(1, 100.0, 50.0, 0.5, 0),   // real 100 / 25 = 4, free 100 / 50 = 2: loses 2
                new RouteEdge(2, 100.0, 50.0, 1.0, 0),   // no loss
                new RouteEdge(3, 200.0, 25.0, 0.2, 0),   // real 200 / 5 = 40, free 200 / 25 = 8: loses 32
            };

            LineTimeLoss loss = LineTimeLosses.Of(edges);

            Assert.Equal(46.0, loss.RealTime, 6);
            Assert.Equal(12.0, loss.FreeTime, 6);
            Assert.Equal(new[] { 3, 1 }, loss.Top.Select(t => t.Road).ToArray());
            Assert.Equal(32.0, loss.Top[0].Lost, 6);
            Assert.Equal(32.0 / 34.0, loss.Top[0].ShareOfLost, 6);
            Assert.Equal(32.0 / 46.0, loss.Top[0].ShareOfTime, 6);
        }

        [Fact]
        public void P3_OnlyTheTopThreeStreetsAreKept()
        {
            var edges = new[] { 1, 2, 3, 4 }.Select(r => new RouteEdge(r, 100.0 * r, 50.0, 0.5, 0)).ToList();   // road r: real 4r, free 2r, loses 2r

            LineTimeLoss loss = LineTimeLosses.Of(edges);

            Assert.Equal(LineTimeLosses.TopRoads, loss.Top.Count);
            Assert.Equal(new[] { 4, 3, 2 }, loss.Top.Select(t => t.Road).ToArray());   // the four roads lose 2, 4, 6, 8: the top three, worst first
        }

        [Fact]
        public void P3_TheCommuteClassesTwoAndFourLoseFourOfTheSpeed()
        {
            Assert.Equal(100.0 / 6.0, LineTimeLosses.EdgeTime(new RouteEdge(1, 100.0, 10.0, 1.0, 2), 1.0), 6);
            Assert.Equal(100.0 / 10.0, LineTimeLosses.EdgeTime(new RouteEdge(1, 100.0, 10.0, 1.0, 0), 1.0), 6);
        }

        [Fact]
        public void P3_AnEdgeAtLeastOneSpeedUnitTakesItsDistance()
        {
            Assert.Equal(100.0, LineTimeLosses.EdgeTime(new RouteEdge(1, 100.0, 1.0, 0.1, 0), 0.1), 6);   // speed 0.1 is raised to 1
        }

        [Fact]
        public void P3_NoRouteLosesNothing()
        {
            Assert.Empty(LineTimeLosses.Of(Array.Empty<RouteEdge>()).Top);
            Assert.Empty(LineTimeLosses.Of(new[] { new RouteEdge(1, 100.0, 50.0, 1.0, 0) }).Top);
        }

        private static RoadSnapshot Street(int index, float length, int lanes) => new()
        {
            Index = index, Start = new MapPoint(0f, 0f, 0f), Mid = new MapPoint(length / 2f, 0f, 0f), End = new MapPoint(length, 0f, 0f),
            LengthMeters = length, CarLanes = lanes, Flow = 0.2f, Volume = 1f,
        };

        [Fact]
        public void P3_ASlowLineCardNamesItsStreetAndMarksIt()
        {
            var stats = new TransitLineStats { LineId = 1, Users = 100, Assigned = 4, Optimal = 4, Stops = 2, LengthMeters = 2000f, Speed = 0.2f };
            var line = new TransitLine
            {
                Id = 1, Number = 2, Points = new[] { new MapPoint(0f, 0f, 0f), new MapPoint(2000f, 0f, 0f) }, Stats = stats,
                Loss = LineTimeLosses.Of(new[] { new RouteEdge(3, 200.0, 25.0, 0.2, 0), new RouteEdge(1, 100.0, 50.0, 0.5, 0) }),
            };
            var input = new TransitAdviceInput
            {
                Roads = new[] { Street(3, 200f, 2), Street(1, 100f, 1) }, Lines = new[] { line }, CongestionPasses = 20,
            };
            TransitAdviceResult first = TransitAdvisor.Evaluate(input);
            TransitAdviceResult r = TransitAdvisor.Evaluate(input with { State = first.State });

            Advice card = r.Cards.Single(c => c.Id.EndsWith("|slow", StringComparison.Ordinal));

            Assert.Equal(BusAdviceKeys.SlowLossNoteNoLane, card.NoteKey);   // 1.6.0 §1.9.2 rule 3: the marked street has no bus lane
            Assert.Equal(CardMapAction.LossStreets, card.MapAction);
            Assert.Equal(2, card.Places.Count);
            Assert.Equal(Severity.Warning, card.PlaceLevels[0]);
            Assert.Equal(Severity.Info, card.PlaceLevels[1]);
            Assert.True(r.LossRoads.ContainsKey(card.Id));
            Assert.Equal(new[] { 3, 1 }, r.LossRoads[card.Id].Select(m => m.RoadIndex).ToArray());
            // The street of 200 m with 2 car lanes loses 32 of the line's 44 seconds (40 + 4): 73 % of its time.
            Assert.Equal(73, (int)card.Args[5]);
            Assert.Equal(200, (int)card.Args[3]);
            Assert.Equal(2, (int)card.Args[4]);
        }

        [Fact]
        public void P3_TheSlowLineSolutionPutsBusLanesOnTheCorridor()
        {
            string english = LocFiles.Load("English.json")[BusAdviceKeys.SlowFix];

            Assert.Contains("bus lanes", english, StringComparison.OrdinalIgnoreCase);   // 1.5.0 P4: the corridor card's streets
        }

        // ---------- P4: the map labels ----------

        private static LabelBox Box(float x, float y, float w = 100f, float h = 20f) => new(x, y, w, h);

        [Fact]
        public void P4_LabelsGoByPriorityThenByDistance()
        {
            Assert.Equal(0, LabelLayout.Rank(Severity.Critical));
            Assert.Equal(1, LabelLayout.Rank(Severity.Warning));
            Assert.Equal(2, LabelLayout.Rank(Severity.Watch));
            Assert.Equal(3, LabelLayout.Rank(Severity.Info));
            Assert.Equal(3, LabelLayout.Rank(Severity.Ok));
        }

        [Fact]
        public void P4_AnOverlappingLabelIsHiddenAndTheHigherPriorityOneShows()
        {
            var items = new List<(int Rank, float Depth, LabelBox Box)>
            {
                (3, 100f, Box(0f, 0f)),     // OK, near: loses to the critical one below
                (0, 900f, Box(50f, 0f)),    // critical, far: shown first
            };

            bool[] shown = LabelLayout.Place(items);

            Assert.False(shown[0]);
            Assert.True(shown[1]);
        }

        [Fact]
        public void P4_InsideOneRankTheNearestLabelWins()
        {
            var items = new List<(int Rank, float Depth, LabelBox Box)> { (1, 800f, Box(0f, 0f)), (1, 300f, Box(10f, 0f)) };

            bool[] shown = LabelLayout.Place(items);

            Assert.False(shown[0]);
            Assert.True(shown[1]);
        }

        [Fact]
        public void P4_LabelsThatDoNotOverlapAreAllShownAndTouchingIsNotOverlap()
        {
            var items = new List<(int Rank, float Depth, LabelBox Box)> { (3, 1f, Box(0f, 0f)), (3, 2f, Box(100f, 0f)), (3, 3f, Box(0f, 20f)) };

            Assert.All(LabelLayout.Place(items), b => Assert.True(b));
        }

        [Fact]
        public void P4_AHiddenLabelTakesNoRoom()
        {
            // B overlaps A and is hidden; C overlaps only B, so C shows.
            var items = new List<(int Rank, float Depth, LabelBox Box)>
            {
                (0, 1f, Box(0f, 0f)), (1, 2f, Box(90f, 0f)), (2, 3f, Box(180f, 0f)),
            };

            bool[] shown = LabelLayout.Place(items);

            Assert.True(shown[0]);
            Assert.False(shown[1]);
            Assert.True(shown[2]);
        }
    }
}
