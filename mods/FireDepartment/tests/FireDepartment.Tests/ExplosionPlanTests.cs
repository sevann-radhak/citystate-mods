using System;
using System.Collections.Generic;
using FireDepartment.Core;
using Xunit;

namespace FireDepartment.Tests
{
    public class ExplosionPlanTests
    {
        private static SceneFacts Facts(BuildingKind kind, bool heavy, FireLevel level, int floors, int lot, double limit)
        {
            return new SceneFacts(kind, heavy, level, 0, floors * FlamePlan.FloorMetres, lot, 6, limit);
        }

        private static readonly double[] FreeTimes = { 15, 25, 33, 60, 120, 200 };

        [Fact]
        public void FreeSecondsIsTheSmallerOfLimitAndArrival()
        {
            Assert.Equal(60.0, ExplosionPlan.FreeSeconds(60.0, double.NaN));
            Assert.Equal(30.0, ExplosionPlan.FreeSeconds(60.0, 30.0));
            Assert.Equal(60.0, ExplosionPlan.FreeSeconds(60.0, 90.0));
            Assert.Equal(0.0, ExplosionPlan.FreeSeconds(double.NaN, 30.0));
            Assert.Equal(0.0, ExplosionPlan.FreeSeconds(-1.0, 30.0));
            Assert.Equal(0.0, ExplosionPlan.FreeSeconds(60.0, -1.0));
        }

        [Fact]
        public void SmallFireHasNoExplosions()
        {
            var facts = Facts(BuildingKind.Factory, true, FireLevel.Small, 3, 1, 200.0);
            Assert.Empty(ExplosionPlan.Of(facts, FireCharacter.Classic, double.NaN, false));
        }

        [Fact]
        public void NoFreeTimeMeansNoExplosions()
        {
            var facts = Facts(BuildingKind.Factory, true, FireLevel.Extreme, 3, 1, 200.0);
            Assert.Empty(ExplosionPlan.Of(facts, FireCharacter.Wall, 0.0, false));
        }

        [Fact]
        public void TimesAreInsideTheFreeTime()
        {
            foreach (double free in FreeTimes)
            for (int lot = 0; lot < 200; lot++)
            {
                var facts = Facts(BuildingKind.Factory, true, FireLevel.Extreme, 3, lot, free);
                foreach (var e in ExplosionPlan.Of(facts, FireCharacter.Wall, double.NaN, false))
                {
                    Assert.True(e.Time >= 0.25 * free && e.Time <= free, "time is inside the free time");
                    Assert.InRange(e.HeightShare, double.Epsilon, 1.0);
                    Assert.InRange(e.Side, 0, 1);
                }
            }
        }

        [Fact]
        public void LargeOnlyAtHeavyIndustryAndNeverWithShortFreeTime()
        {
            for (int lot = 0; lot < 300; lot++)
            {
                var notHeavy = Facts(BuildingKind.Home, false, FireLevel.Extreme, 3, lot, 200.0);
                foreach (var e in ExplosionPlan.Of(notHeavy, FireCharacter.Wall, double.NaN, false))
                {
                    Assert.NotEqual(ExplosionSize.Large, e.Size);
                }

                var heavy = Facts(BuildingKind.Factory, true, FireLevel.Extreme, 3, lot, 15.0);
                foreach (var e in ExplosionPlan.Of(heavy, FireCharacter.Industrial, double.NaN, true))
                {
                    Assert.NotEqual(ExplosionSize.Large, e.Size);
                }
            }
        }

        [Fact]
        public void LargeAlwaysInDrillAndExtremeFromTwentySeconds()
        {
            for (int lot = 0; lot < 300; lot++)
            {
                var extreme = Facts(BuildingKind.Factory, true, FireLevel.Extreme, 3, lot, 60.0);
                bool hasLarge = false;
                foreach (var e in ExplosionPlan.Of(extreme, FireCharacter.Industrial, double.NaN, false))
                {
                    if (e.Size == ExplosionSize.Large) hasLarge = true;
                }
                Assert.True(hasLarge, "extreme heavy-industry fire always has the large explosion");

                var drill = Facts(BuildingKind.Factory, true, FireLevel.Large, 3, lot, 60.0);
                bool drillLarge = false;
                foreach (var e in ExplosionPlan.Of(drill, FireCharacter.Industrial, double.NaN, true))
                {
                    if (e.Size == ExplosionSize.Large) drillLarge = true;
                }
                Assert.True(drillLarge, "a drill always has the large explosion");
            }
        }

        [Fact]
        public void LargeHalfOfLargeFiresAtHeavyIndustry()
        {
            int with = 0;
            const int lots = 5000;
            for (int lot = 0; lot < lots; lot++)
            {
                var facts = Facts(BuildingKind.Factory, true, FireLevel.Large, 3, lot, 60.0);
                foreach (var e in ExplosionPlan.Of(facts, FireCharacter.Industrial, double.NaN, false))
                {
                    if (e.Size == ExplosionSize.Large) { with++; break; }
                }
            }
            double share = with / (double)lots;
            Assert.InRange(share, 0.45, 0.55);
        }

        [Fact]
        public void CountsAreWithinTheLimits()
        {
            for (int lot = 0; lot < 300; lot++)
            foreach (double free in FreeTimes)
            {
                var facts = Facts(BuildingKind.Factory, true, FireLevel.Extreme, 3, lot, free);
                int large = 0, medium = 0, small = 0;
                foreach (var e in ExplosionPlan.Of(facts, FireCharacter.Industrial, double.NaN, true))
                {
                    if (e.Size == ExplosionSize.Large) large++;
                    else if (e.Size == ExplosionSize.Medium) medium++;
                    else small++;
                }
                Assert.True(large <= 1 && medium <= 2 && small <= 3);
            }
        }

        [Fact]
        public void MediumAndSmallOnlyWhereTheTableAllows()
        {
            for (int lot = 0; lot < 300; lot++)
            {
                // Not a factory: only a small explosion, never in a smoulder fire.
                var home = Facts(BuildingKind.Home, false, FireLevel.Extreme, 3, lot, 200.0);
                foreach (var e in ExplosionPlan.Of(home, FireCharacter.Wall, double.NaN, false))
                {
                    Assert.Equal(ExplosionSize.Small, e.Size);
                }
                Assert.Empty(ExplosionPlan.Of(home, FireCharacter.Smoulder, double.NaN, false));

                // Factory, moderate, not heavy: no medium explosion.
                var moderate = Facts(BuildingKind.Factory, false, FireLevel.Moderate, 3, lot, 200.0);
                foreach (var e in ExplosionPlan.Of(moderate, FireCharacter.Industrial, double.NaN, false))
                {
                    Assert.NotEqual(ExplosionSize.Medium, e.Size);
                }
            }
        }

        [Fact]
        public void EveryFactoryFireHasAnExplosionOfAnySize()
        {
            foreach (double free in FreeTimes)
            for (int lot = 0; lot < 300; lot++)
            {
                var facts = Facts(BuildingKind.Factory, true, FireLevel.Moderate, 3, lot, free);
                Assert.NotEmpty(ExplosionPlan.Of(facts, FireCharacter.Industrial, double.NaN, false));
            }
        }

        [Fact]
        public void GapsAreKept()
        {
            for (int lot = 0; lot < 300; lot++)
            foreach (double free in FreeTimes)
            {
                var facts = Facts(BuildingKind.Factory, true, FireLevel.Extreme, 3, lot, free);
                var plan = ExplosionPlan.Of(facts, FireCharacter.Industrial, double.NaN, true);
                for (int i = 1; i < plan.Count; i++)
                {
                    Assert.True(plan[i].Time >= plan[i - 1].Time, "sorted by time");
                    double gap = plan[i - 1].Size == ExplosionSize.Small ? ExplosionPlan.SmallGapSeconds : ExplosionPlan.MediumGapSeconds;
                    if (plan[i].Size == ExplosionSize.Large) gap *= ExplosionPlan.LargeLaterFactor;
                    Assert.True(plan[i].Time - plan[i - 1].Time >= gap, "gap after the earlier explosion is kept");
                }
            }
        }

        [Fact]
        public void FirstAfterFindsTheNextExplosion()
        {
            var plan = new List<Explosion>
            {
                new Explosion(ExplosionSize.Small, 10.0, false, 0.5, 0),
                new Explosion(ExplosionSize.Large, 30.0, true, 1.0, 0),
            };
            Assert.Equal(0, ExplosionPlan.FirstAfter(plan, 5.0));
            Assert.Equal(1, ExplosionPlan.FirstAfter(plan, 10.0));
            Assert.Equal(2, ExplosionPlan.FirstAfter(plan, 30.0));
            Assert.Equal(0, ExplosionPlan.FirstAfter(new List<Explosion>(), 0.0));
        }

        [Fact]
        public void SameFactsGiveSamePlan()
        {
            var facts = Facts(BuildingKind.Factory, true, FireLevel.Large, 3, 42, 60.0);
            var a = ExplosionPlan.Of(facts, FireCharacter.Industrial, 30.0, false);
            var b = ExplosionPlan.Of(facts, FireCharacter.Industrial, 30.0, false);
            Assert.Equal(a.Count, b.Count);
            for (int i = 0; i < a.Count; i++)
            {
                Assert.Equal(a[i].Time, b[i].Time);
                Assert.Equal(a[i].Size, b[i].Size);
            }
        }

        [Fact]
        public void GateStartsWaitsAndDrops()
        {
            var gate = new ExplosionGate();
            Assert.Equal(GateAnswer.Start, gate.Ask(ExplosionSize.Small, 0.0, 0.0, false));
            Assert.Equal(GateAnswer.Wait, gate.Ask(ExplosionSize.Small, 1.0, 6.0, false));
            Assert.Equal(GateAnswer.Drop, gate.Ask(ExplosionSize.Small, 1.0, 3.0, false));
        }

        [Fact]
        public void GateDropsMediumAndLargeWhenCrewIsThere()
        {
            var gate = new ExplosionGate();
            Assert.Equal(GateAnswer.Drop, gate.Ask(ExplosionSize.Medium, 0.0, 0.0, true));
            Assert.Equal(GateAnswer.Drop, gate.Ask(ExplosionSize.Large, 0.0, 0.0, true));
            Assert.Equal(GateAnswer.Start, gate.Ask(ExplosionSize.Small, 0.0, 0.0, true));
        }

        [Fact]
        public void GateQuietTimesAreEightAndThirteenSeconds()
        {
            var small = new ExplosionGate();
            Assert.Equal(GateAnswer.Start, small.Ask(ExplosionSize.Small, 0.0, 0.0, false));
            Assert.Equal(GateAnswer.Wait, small.Ask(ExplosionSize.Small, 7.0, 7.5, false));
            Assert.Equal(GateAnswer.Start, small.Ask(ExplosionSize.Small, 8.0, 8.0, false));

            var medium = new ExplosionGate();
            Assert.Equal(GateAnswer.Start, medium.Ask(ExplosionSize.Medium, 0.0, 0.0, false));
            Assert.Equal(GateAnswer.Wait, medium.Ask(ExplosionSize.Small, 12.0, 12.5, false));
            Assert.Equal(GateAnswer.Start, medium.Ask(ExplosionSize.Small, 13.0, 13.0, false));
        }

        [Fact]
        public void GateResetForgetsQuietTime()
        {
            var gate = new ExplosionGate();
            gate.Ask(ExplosionSize.Large, 0.0, 0.0, false);
            gate.Reset();
            Assert.Equal(GateAnswer.Start, gate.Ask(ExplosionSize.Small, 0.5, 0.5, false));
        }

        [Fact]
        public void GateDoesNotAllocate()
        {
            var gate = new ExplosionGate();
            gate.Ask(ExplosionSize.Small, 0.0, 0.0, false);
            long before = GC.GetAllocatedBytesForCurrentThread();
            int starts = 0;
            for (int i = 0; i < 100000; i++)
            {
                if (gate.Ask(ExplosionSize.Small, i * 0.01, i * 0.01, false) == GateAnswer.Start) starts++;
            }
            long after = GC.GetAllocatedBytesForCurrentThread();
            Assert.True(starts >= 0);
            Assert.Equal(0, after - before);
        }

        [Fact]
        public void TimesStayInsideTheShareOfTheArrival()
        {
            foreach (double arrival in new[] { 25.0, 33.0, 60.0, 120.0 })
            for (int lot = 0; lot < 300; lot++)
            {
                var facts = Facts(BuildingKind.Factory, true, FireLevel.Extreme, 3, lot, 200.0);
                foreach (var e in ExplosionPlan.Of(facts, FireCharacter.Industrial, arrival, false))
                {
                    Assert.True(e.Time < arrival, "before the crew arrives");
                    double low, high;
                    switch (e.Size)
                    {
                        case ExplosionSize.Small: low = 0.25; high = 0.90; break;
                        case ExplosionSize.Medium: low = 0.40; high = 0.90; break;
                        default: low = 0.60; high = 0.85; break;
                    }
                    Assert.True(e.Time >= low * arrival - 1e-9 && e.Time <= high * arrival + 1e-9, "inside the share of its size");
                }
            }
        }

        [Fact]
        public void ModerateHeavyIndustryCanHaveMediumButNeverLargeWithoutDrill()
        {
            int withMedium = 0;
            for (int lot = 0; lot < 300; lot++)
            {
                var facts = Facts(BuildingKind.Factory, true, FireLevel.Moderate, 3, lot, 200.0);
                bool medium = false;
                foreach (var e in ExplosionPlan.Of(facts, FireCharacter.Industrial, 120.0, false))
                {
                    if (e.Size == ExplosionSize.Medium) medium = true;
                    Assert.NotEqual(ExplosionSize.Large, e.Size);
                }
                if (medium) withMedium++;
            }
            Assert.True(withMedium > 0, "some moderate heavy-industry fires have a medium explosion");
        }

    }
}
