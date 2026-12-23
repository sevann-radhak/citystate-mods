using System.Linq;
using CityAdvisor.src.Core.Zoning;
using Xunit;

namespace CityAdvisor.Tests
{
    /// <summary>1.6.0 parte 4A: por qué un solar no se construye o un edificio no sube (design 4.7 y 4.9).</summary>
    public class LotCheckTests
    {
        private static ClassFacts Class(string estate, bool demand = true, bool tooLarge = false, bool land = true, int fit = 100, int side = 0,
            bool wealth = true, double wealthNeeded = 41, bool half = true, HalfLimit limit = HalfLimit.None) => new ClassFacts
        {
            Estate = estate,
            Demand = demand ? 50 : -10,
            Required = 10,
            DemandOk = demand,
            TooLarge = tooLarge,
            LandNow = land ? 60 : 20,
            LandNeeded = 40,
            LandOk = land,
            FitPer100 = fit,
            FitSide = side,
            WealthOk = wealth,
            WealthNeeded = wealthNeeded,
            HalfKept = half,
            HalfLimit = limit,
        };

        private static LotCheckResult Empty(LotMissing missing, params ClassFacts[] classes) =>
            LotCheck.ForEmptyLot(new EmptyLotFacts { Missing = missing, Classes = classes });

        private static LotCheckResult Empty(params ClassFacts[] classes) => Empty(LotMissing.None, classes);

        private static LotCheckResult Upgrade(LotMissing missing = LotMissing.None, int months = 3, double wealth = 45, bool wealthOk = true,
            bool zoneTooLow = false, bool hasHigher = true, params ClassFacts[] higher) => LotCheck.ForUpgrade(new UpgradeFacts
        {
            HasHigherClass = hasHigher,
            NextEstate = "MC",
            Missing = missing,
            MonthsSinceWork = months,
            WealthNow = wealth,
            WealthOk = wealthOk,
            WealthNeeded = 41,
            ZoneTooLow = zoneTooLow,
            Higher = higher,
        });

        private static void OnlyFailure(LotCheckStep step, LotCheckResult r)
        {
            Assert.Equal(step, r.FirstFailingRow.Step);
            Assert.Single(r.Rows, row => !row.Met);
            Assert.False(r.ReadyToBuild);
        }

        // ---------- empty lot ----------

        [Fact]
        public void EmptyLotWithEverythingMetIsReadyToBuild()
        {
            LotCheckResult r = Empty(Class("LC"));

            Assert.True(r.Empty);
            Assert.True(r.ReadyToBuild);
            Assert.Null(r.FirstFailingRow);
            Assert.Equal(new[] { LotCheckStep.Access, LotCheckStep.Utilities, LotCheckStep.Demand, LotCheckStep.LandMin, LotCheckStep.LandFit },
                r.Rows.Select(x => x.Step));
        }

        [Theory]
        [InlineData(LotMissing.Road, LotCheckStep.Access)]
        [InlineData(LotMissing.DryLand, LotCheckStep.Access)]
        [InlineData(LotMissing.Power, LotCheckStep.Utilities)]
        [InlineData(LotMissing.Water, LotCheckStep.Utilities)]
        public void TheLineSaysWhatIsMissing(LotMissing missing, LotCheckStep step)
        {
            LotCheckResult r = Empty(missing, Class("LC"));

            OnlyFailure(step, r);
            Assert.Equal(missing, r.FirstFailingRow.Missing);
        }

        [Fact]
        public void DemandThatFailsHasItsNumbersAndSaysWhenTheLotIsTooLarge()
        {
            LotCheckResult r = Empty(Class("LC", demand: false, tooLarge: true));

            OnlyFailure(LotCheckStep.Demand, r);
            Assert.Equal("LC", r.FirstFailingRow.Estate);
            Assert.Equal(-10, r.FirstFailingRow.Now);
            Assert.Equal(10, r.FirstFailingRow.Needed);
            Assert.True(r.FirstFailingRow.TooLarge);
        }

        [Fact]
        public void ALotTooLargeForTheMaximumIsNotAFailureWhileTheDemandIsEnough()
        {
            // DevelopLot does not look at the maximum demand: only the tool that draws the lot does.
            Assert.True(Empty(Class("LC", tooLarge: true)).ReadyToBuild);
        }

        [Fact]
        public void LandBelowTheMinimumFailsTheLandLine()
        {
            LotCheckResult r = Empty(Class("LC", land: false));

            OnlyFailure(LotCheckStep.LandMin, r);
            Assert.Equal(20, r.FirstFailingRow.Now);
            Assert.Equal(40, r.FirstFailingRow.Needed);
        }

        [Theory]
        [InlineData(13)]
        [InlineData(88)]
        [InlineData(100)]
        public void AFitInSomeTriesIsMetAndKeepsItsCount(int fit)
        {
            // The game tries again in each pass: 13 of 100 is a wait of some passes, not a cause.
            LotCheckResult r = Empty(Class("LC", fit: fit));

            Assert.True(r.ReadyToBuild);
            Assert.Equal(fit, r.Rows.Last().Fit);
        }

        [Theory]
        [InlineData(-1)]
        [InlineData(1)]
        public void NoFitFailsAndSaysTheSide(int side)
        {
            LotCheckResult r = Empty(Class("LC", fit: 0, side: side));

            OnlyFailure(LotCheckStep.LandFit, r);
            Assert.Equal(side, r.FirstFailingRow.FitSide);
        }

        [Fact]
        public void NoClassAllowedIsItsOwnLine()
        {
            LotCheckResult r = Empty();

            OnlyFailure(LotCheckStep.ClassAllowed, r);
            Assert.Null(r.FirstFailingRow.Estate);
        }

        [Fact]
        public void WhenSeveralClassesAreAllowedTheOneThatGoesFurtherIsShown()
        {
            LotCheckResult r = Empty(Class("LC", demand: false), Class("MC", fit: 0));

            Assert.Equal("MC", r.FirstFailingRow.Estate);
            Assert.Equal(LotCheckStep.LandFit, r.FirstFailingRow.Step);
            Assert.Equal("LC", Empty(Class("LC", fit: 0), Class("MC", fit: 0)).FirstFailingRow.Estate);   // Equal: the first one
        }

        // ---------- a home that does not move up ----------

        [Fact]
        public void BuildingWithNoHigherClassHasNoList()
        {
            LotCheckResult r = Upgrade(hasHigher: false);

            Assert.False(r.HasList);
            Assert.False(r.ReadyToBuild);
        }

        [Fact]
        public void UpgradeWithEverythingMetIsReady()
        {
            LotCheckResult r = Upgrade(higher: Class("MC"));

            Assert.True(r.ReadyToBuild);
            Assert.Equal(new[] { LotCheckStep.Access, LotCheckStep.Utilities, LotCheckStep.Wait, LotCheckStep.Wealth, LotCheckStep.ClassAllowed,
                LotCheckStep.Demand, LotCheckStep.LandMin, LotCheckStep.LandFit, LotCheckStep.HalfKept }, r.Rows.Select(x => x.Step));
        }

        [Fact]
        public void EachCauseOfAHomeThatDoesNotMoveUpFailsAlone()
        {
            OnlyFailure(LotCheckStep.Access, Upgrade(LotMissing.Road, higher: Class("MC")));
            OnlyFailure(LotCheckStep.Utilities, Upgrade(LotMissing.Power, higher: Class("MC")));
            OnlyFailure(LotCheckStep.Wait, Upgrade(months: 2, higher: Class("MC")));
            OnlyFailure(LotCheckStep.Wealth, Upgrade(wealth: 40.9, higher: Class("MC", wealth: false)));
            OnlyFailure(LotCheckStep.ClassAllowed, Upgrade());
            OnlyFailure(LotCheckStep.Demand, Upgrade(higher: Class("MC", demand: false)));
            OnlyFailure(LotCheckStep.LandMin, Upgrade(higher: Class("MC", land: false)));
            OnlyFailure(LotCheckStep.LandFit, Upgrade(higher: Class("MC", fit: 0)));
            OnlyFailure(LotCheckStep.HalfKept, Upgrade(higher: Class("MC", half: false, limit: HalfLimit.Zone)));
        }

        [Fact]
        public void TheLinesCarryWhatTheActionNeeds()
        {
            LotCheckRow wait = Upgrade(months: 1, higher: Class("MC")).FirstFailingRow;
            Assert.Equal(1, wait.Now);
            Assert.Equal(LotCheck.UpgradeWaitMonths, wait.Needed);

            Assert.Equal("MC", Upgrade().FirstFailingRow.Estate);   // The class to allow
            Assert.True(Upgrade(zoneTooLow: true, higher: Class("MC", land: false)).FirstFailingRow.ZoneTooLow);
            Assert.Equal(HalfLimit.Demand, Upgrade(higher: Class("MC", half: false, limit: HalfLimit.Demand)).FirstFailingRow.HalfLimit);
        }

        [Fact]
        public void WithTwoHigherClassesTheOneThatGoesFurtherIsShownWithItsOwnWealth()
        {
            LotCheckResult r = Upgrade(wealth: 72, higher: new[] { Class("MC", demand: false), Class("UC", wealthNeeded: 70, fit: 0) });

            Assert.Equal("UC", r.FirstFailingRow.Estate);
            Assert.Equal(LotCheckStep.LandFit, r.FirstFailingRow.Step);
            Assert.Equal(70, r.Rows.Single(x => x.Step == LotCheckStep.Wealth).Needed);
        }

        // ---------- the five rolls ----------

        [Fact]
        public void FitFromTheFiveRollsIsTheWeightOfTheRollsThatFit()
        {
            Assert.Equal(100, LotCheck.FitPer100(new[] { true, true, true, true, true }));
            Assert.Equal(0, LotCheck.FitPer100(new[] { false, false, false, false, false }));
            Assert.Equal(13, LotCheck.FitPer100(new[] { true, false, false, false, false }));   // -2 alone: 12.5, shown as 13
            Assert.Equal(25, LotCheck.FitPer100(new[] { false, false, true, false, false }));  // 0 alone
            Assert.Equal(88, LotCheck.FitPer100(new[] { false, true, true, true, true }));      // all but -2: 87.5, shown as 88
            Assert.Throws<System.ArgumentException>(() => LotCheck.FitPer100(new[] { true, true, true, true }));
        }

        // ---------- the self-check ----------

        [Fact]
        public void ThreeContradictionsInARowHideTheListAndOneAgreementStartsAgain()
        {
            int count = LotCheckGuard.Next(LotCheckGuard.Next(0, false), false);
            Assert.False(LotCheckGuard.Hidden(count));
            Assert.Equal(count, LotCheckGuard.Next(count, null));
            Assert.Equal(0, LotCheckGuard.Next(count, true));
            Assert.True(LotCheckGuard.Hidden(LotCheckGuard.Next(count, false)));
        }

        [Fact]
        public void AWorkOnALotTheListCalledBlockedIsAContradiction()
        {
            Assert.False(LotCheckGuard.WorkAgrees(Empty(LotMissing.Power, Class("LC")), "LC", false));
            Assert.False(LotCheckGuard.WorkAgrees(Empty(Class("LC", land: false)), "LC", false));
            Assert.False(LotCheckGuard.WorkAgrees(Empty(Class("LC", fit: 0)), "LC", false));
            Assert.False(LotCheckGuard.WorkAgrees(Upgrade(months: 2, higher: Class("MC")), "MC", true));
            Assert.False(LotCheckGuard.WorkAgrees(Upgrade(), "MC", true));
            Assert.True(LotCheckGuard.WorkAgrees(Empty(Class("LC")), "LC", false));
        }

        [Fact]
        public void AWorkGivesNoInformationAboutOtherClassesNorAboutWhatChangesEveryDay()
        {
            Assert.Null(LotCheckGuard.WorkAgrees(null, "LC", false));
            Assert.Null(LotCheckGuard.WorkAgrees(Empty(Class("LC", fit: 0)), "MC", false));          // Another class was built
            Assert.Null(LotCheckGuard.WorkAgrees(Upgrade(), "LC", false));                            // It grew in height, with no higher class allowed
            Assert.True(LotCheckGuard.WorkAgrees(Empty(Class("LC", demand: false)), "LC", false));    // The demand moved since the reading
            Assert.True(LotCheckGuard.WorkAgrees(Upgrade(higher: Class("MC", half: false)), "MC", true));
        }

        [Fact]
        public void TheQueueOfTheGameIsComparedInBothDirections()
        {
            Assert.True(LotCheckGuard.QueueAgrees(Empty(Class("LC", demand: false)), true));   // The queue does not look at the demand
            Assert.False(LotCheckGuard.QueueAgrees(Empty(Class("LC")), false));
            Assert.False(LotCheckGuard.QueueAgrees(Empty(LotMissing.Road, Class("LC")), true));
            Assert.Null(LotCheckGuard.QueueAgrees(Empty(LotMissing.Road, Class("LC")), false));

            Assert.False(LotCheckGuard.QueueAgrees(Upgrade(months: 2, higher: Class("MC")), true));
            Assert.False(LotCheckGuard.QueueAgrees(Upgrade(higher: Class("MC")), false));
            Assert.Null(LotCheckGuard.QueueAgrees(Upgrade(higher: Class("MC", land: false)), false));
            Assert.Null(LotCheckGuard.QueueAgrees(Upgrade(hasHigher: false), true));
        }

        [Fact]
        public void AnotherModThatKeepsTheLotOutOfTheQueueGivesNoAnswerNotAContradiction()
        {
            // 1.7.2: with otherModBuilds, a lot that should be in the queue but is not gives no answer. The other cases do not change.
            Assert.Null(LotCheckGuard.QueueAgrees(Empty(Class("LC")), false, otherModBuilds: true));
            Assert.False(LotCheckGuard.QueueAgrees(Empty(Class("LC")), false, otherModBuilds: false));
            Assert.Null(LotCheckGuard.QueueAgrees(Upgrade(higher: Class("MC")), false, otherModBuilds: true));
            Assert.Null(LotCheckGuard.QueueAgrees(Empty(Class("LC", demand: false)), false, otherModBuilds: true));
            Assert.False(LotCheckGuard.QueueAgrees(Empty(Class("LC", demand: false)), false, otherModBuilds: false));

            // In the queue but should not be: unchanged, with or without the other mod.
            Assert.False(LotCheckGuard.QueueAgrees(Empty(LotMissing.Road, Class("LC")), true, otherModBuilds: true));
            Assert.False(LotCheckGuard.QueueAgrees(Empty(LotMissing.Road, Class("LC")), true, otherModBuilds: false));
            Assert.True(LotCheckGuard.QueueAgrees(Empty(Class("LC", demand: false)), true, otherModBuilds: true));
        }
    }
}
