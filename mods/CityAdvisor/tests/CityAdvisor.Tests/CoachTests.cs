using System.Collections.Generic;
using System.Linq;
using CityAdvisor.src.Core.Advising;
using CityAdvisor.src.Core.Analysis;
using CityAdvisor.src.Core.City;
using CityAdvisor.src.Core.Domain;
using CityAdvisor.src.Core.Localization;
using CityAdvisor.src.Core.Rules;
using Xunit;

namespace CityAdvisor.Tests
{
    /// <summary>Release 1.2.0, part B3: the plan of a goal of the next star, from the numbers of the city.</summary>
    public class CoachTests
    {
        private static MilestoneGoalView Goal(string label, float target = 10f, bool atMost = true, bool met = false, float? value = 15f)
        {
            return new MilestoneGoalView { LabelKey = label, Target = target, AtMost = atMost, Met = met, Value = value, Unit = "%" };
        }

        private static FinanceSnapshot Finance(double cashFlow, params TaxLine[] taxes)
        {
            return new FinanceSnapshot { MonthlyCashFlow = cashFlow, Taxes = taxes, DebtTotal = 500000, DebtRepaymentRate = 5, ModeledGdp = 2000000 };
        }

        private static CoachInputs Inputs(FinanceSnapshot finance = null, CityEconomy economy = null, CityReport report = null, PulseSnapshot pulse = null)
        {
            return new CoachInputs(finance, economy, pulse, report);
        }

        private static readonly TaxLine[] Taxes =
        {
            new TaxLine(TaxClass.LowIncome, 15f, 30000f), new TaxLine(TaxClass.MiddleIncome, 12f, 20000f), new TaxLine(TaxClass.HighIncome, 9f, 5000f),
        };

        /// <summary>G-12 (1.3.0 audit): the jobs step shows whole numbers for the demand.</summary>
        [Fact]
        public void TheJobsStepHasWholeNumbers()
        {
            IReadOnlyList<CoachStep> steps = GoalCoach.Plan(Goal("ms_unemployment", 10f),
                Inputs(economy: new CityEconomy(null, null, null, System.Array.Empty<SchoolStats>(), 9.4f, 37.4f, 37.4f)));

            CoachStep step = Assert.Single(steps, s => s.Key == CoachKeys.Jobs);
            Assert.IsType<int>(step.Args[1]);
            Assert.Equal(37, step.Args[1]);
        }

        // ---------- 1. Taxes ----------

        [Fact]
        public void LoweringTheTaxesCostsWhatTheClassesAboveTenPay()
        {
            IReadOnlyList<CoachStep> steps = GoalCoach.Plan(Goal("ms_taxes10"), Inputs(Finance(8000, Taxes)));

            Assert.Equal(CoachKeys.TaxCost, steps[0].Key);
            Assert.Equal(13333.33f, ((MoneyArg)steps[0].Args[0]).Value, 1);
            Assert.Equal(8000f - 13333.33f, ((MoneyArg)steps[0].Args[1]).Value, 1);
            Assert.Equal(CoachKeys.TaxMonths + MonthKeys.ZeroSuffix, steps[1].Key);   // The cut turns the balance negative: how long the cash lasts
            Assert.Equal(CoachKeys.TaxPoints, steps[2].Key);
            Assert.Equal(2, steps[2].Args[0]);
            Assert.Contains(steps, s => s.Key == CoachKeys.TaxDebtPay);
        }

        [Fact]
        public void WithRoomInTheBalanceThereIsNoStepToFindMoney()
        {
            IReadOnlyList<CoachStep> steps = GoalCoach.Plan(Goal("ms_taxes10"), Inputs(Finance(20000, Taxes)));

            Assert.DoesNotContain(steps, s => s.Key == CoachKeys.TaxSources);
            Assert.Equal(5, steps.Single(s => s.Key == CoachKeys.TaxPoints).Args[0]);
        }

        [Fact]
        public void AMetGoalOrAMissingDataHasNoPlan()
        {
            Assert.Empty(GoalCoach.Plan(Goal("ms_taxes10", met: true), Inputs(Finance(8000, Taxes))));
            Assert.Empty(GoalCoach.Plan(Goal("ms_taxes10"), Inputs()));
            Assert.Empty(GoalCoach.Plan(Goal("ms_unknown"), Inputs(Finance(8000, Taxes))));
        }

        // ---------- 2. Classes ----------

        private static ClassStats Low(float productivity, float health, float penalty, float taxScore)
        {
            return new ClassStats(10000, 80, 35f, 12, productivity, health, 30f, taxScore, penalty);
        }

        private static CityEconomy Economy(ClassStats low) => new(low, null, null, new List<SchoolStats>(), 8f, 0f, 0f);

        [Fact]
        public void TheBrakesOfTheMiddleClassComeLargestFirst()
        {
            // productivity 50 -> 21 points, health 20 -> 14, commute 5 points, tax score 70 (no brake)
            ClassStats low = Low(50f, 20f, 5f, 70f);

            IReadOnlyList<CoachStep> steps = GoalCoach.Plan(Goal("ms_middle", 50f, false), Inputs(economy: Economy(low)));

            Assert.Equal(CoachKeys.ClassReady, steps[0].Key);
            Assert.Equal(12, steps[0].Args[0]);
            Assert.Equal(41, steps[0].Args[2]);
            Assert.Equal(new[] { CoachKeys.ClassProductivity, CoachKeys.ClassHealth, CoachKeys.ClassCommute }, steps.Skip(1).Select(s => s.Key));
        }

        [Fact]
        public void TheTaxBrakeAppearsOnlyBelowTaxScoreSixty()
        {
            ClassStats badTax = Low(80f, 0f, 0f, 30f);   // tax: 80 / 100 * 0.7 * 30 = 16.8 points, productivity 8.4

            IReadOnlyList<CoachStep> steps = GoalCoach.Plan(Goal("ms_middle", 50f, false), Inputs(economy: Economy(badTax)));

            Assert.Equal(CoachKeys.ClassTax, steps[1].Key);
            Assert.Single(steps[1].Args);
            Assert.True(steps[1].Args[0] is int taxPoints && taxPoints >= 1);
            Assert.DoesNotContain(GoalCoach.Plan(Goal("ms_middle", 50f, false), Inputs(economy: Economy(Low(80f, 0f, 0f, 60f)))),
                s => s.Key == CoachKeys.ClassTax);
        }

        // ---------- 3. Education, debt, pulse ----------

        [Fact]
        public void AFullSchoolIsNamedAndTheMissingUniversityIsSaid()
        {
            var report = new CityAnalyzer(DiagnosisEngine.Default).Analyze(new[]
            {
                new BuildingSnapshot { LotIndex = 7, Category = Category.Education, Kind = ServiceKind.Elementary, TypeName = "Elementary School", IsBuilt = true, IsOpen = true },
            }, TestData.Calm());
            var economy = new CityEconomy(null, null, null, new[] { new SchoolStats(7, ServiceKind.Elementary, 60f, 1.03f, 70f) }, 0f, 0f, 0f)
            {
                NoUniversityShare = 35f,
            };

            IReadOnlyList<CoachStep> steps = GoalCoach.Plan(Goal("ms_education60", 60f, false), Inputs(economy: economy, report: report));

            Assert.Equal(CoachKeys.EduFull, steps[0].Key);
            Assert.Single((IReadOnlyList<BuildingReport>)steps[0].Args[0]);
            // 1.3.2 F1: the 60 goal never asks for the university (the education stops at 80 without it).
            Assert.DoesNotContain(steps, s => s.Key == CoachKeys.EduUniversity);
            Assert.Equal(CoachKeys.EduSlow, steps[^1].Key);
        }

        [Fact]
        public void TheDebtGoalSaysHowManyMonthsTheCurrentRateNeeds()
        {
            // Debt 500,000 of a GDP of 2,000,000 is 25 %: met. 1,500,000 is 75 %: 50 % of the GDP is 1,000,000.
            FinanceSnapshot finance = Finance(20000) with { DebtTotal = 1500000 };

            IReadOnlyList<CoachStep> steps = GoalCoach.Plan(Goal("ms_debt", 50f), Inputs(finance));

            // ln(1,000,000 / 1,500,000) / ln(0.95) = 7.9 -> 8 months
            Assert.Equal(CoachKeys.DebtMonths, steps[0].Key);
            Assert.Equal(8, steps[0].Args[0]);
            Assert.Contains(steps, s => s.Key == CoachKeys.DebtRate);
            Assert.Empty(GoalCoach.Plan(Goal("ms_debt", 50f), Inputs(Finance(20000))));
        }

        [Fact]
        public void PulseGoalsListTheWeakestPartsWithTheirValue()
        {
            var pulse = new PulseSnapshot
            {
                Indicators = new[]
                {
                    new PulseIndicator { Variable = 14, Parts = new[] { new PulsePart("capp", 22f), new PulsePart("por", 40f), new PulsePart("pav", 55f), new PulsePart("rby", 90f) } },
                },
            };

            IReadOnlyList<CoachStep> steps = GoalCoach.Plan(Goal("ms_qol70", 70f, false), Inputs(pulse: pulse));

            Assert.Equal(3, steps.Count);
            Assert.Equal(new GameTextRef("capp"), steps[0].Args[0]);
            Assert.Equal(22, steps[0].Args[1]);
        }

        [Fact]
        public void TheStepTextsHaveNoKeysLeft()
        {
            var formatter = new TextFormatter(new TestData.DictionarySource(LocFiles.Load("English.json")));
            var texts = new AdviceTexts(formatter, new ProblemTexts(formatter), s => s.ToString(), v => "$" + (int)v, k => "[" + k + "]");

            foreach (CoachStep step in GoalCoach.Plan(Goal("ms_taxes10"), Inputs(Finance(8000, Taxes), Economy(Low(50f, 20f, 5f, 70f)))))
            {
                string text = texts.Text(step);
                Assert.DoesNotContain("cityadvisor.", text);
                Assert.DoesNotContain("{", text);
            }
        }
    }
}
