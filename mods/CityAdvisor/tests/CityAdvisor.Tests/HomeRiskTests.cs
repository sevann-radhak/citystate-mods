using System;
using System.Collections.Generic;
using System.Linq;
using CityAdvisor.src.Core.City;
using CityAdvisor.src.Core.Domain;
using CityAdvisor.src.Core.Outcomes;
using Xunit;

namespace CityAdvisor.Tests
{
    /// <summary>P3: which homes are at risk now, and why (view spec V1).</summary>
    public class HomeRiskTests
    {
        private static readonly HomeWealthInput Base = new()
        {
            LotIndex = 1, Class = HomeClass.Middle, Residents = 100, Occupants = 100, LowerClassAllowed = true, GameWealth = 50f,
        };

        private static DemandSnapshot Demand(float middle) =>
            new(new[] { new DemandLine(TaxClass.MiddleIncome, middle, 0f, 0f, 0f, 1000, 10f) });

        private static void Is(HomeRiskLine line, RiskCause cause, Severity level, int counter = 0)
        {
            Assert.NotNull(line);
            Assert.Equal((cause, level, counter), (line.Cause, line.Level, line.Counter));
        }

        [Fact]
        public void AFloodCounterFromOneToFourIsCritical()
        {
            Is(HomeRisk.Of(Base with { FloodChecks = 2 }, 0f), RiskCause.Flood, Severity.Critical, 2);
            Assert.Null(HomeRisk.Of(Base with { FloodChecks = 5 }, 0f));
            Is(HomeRisk.Of(Base with { FloodChecks = 5, NoRoutePasses = 1 }, 0f), RiskCause.NoRoute, Severity.Critical, 1);
        }

        [Fact]
        public void TheFirstCauseInTheOrderOfTheGameWins()
        {
            Is(HomeRisk.Of(Base with { RoadlessPasses = 3, FloodChecks = 1 }, 0f), RiskCause.Flood, Severity.Critical, 1);
            Is(HomeRisk.Of(Base with { RoadlessPasses = 3, NoRoutePasses = 4 }, 0f), RiskCause.NoRoad, Severity.Critical, 3);
            Is(HomeRisk.Of(Base with { LowLandValuePasses = 4 }, -161f), RiskCause.LowDemand, Severity.Critical);
            Is(HomeRisk.Of(Base with { LowLandValuePasses = 4 }, -101f), RiskCause.LowLandValue, Severity.Critical, 4);
        }

        [Fact]
        public void LowDemandCountsBelowOccupantsPlusSixty()
        {
            Is(HomeRisk.Of(Base, -161f), RiskCause.LowDemand, Severity.Critical);
            Is(HomeRisk.Of(Base, -160f), RiskCause.WillMoveDown, Severity.Watch);
        }

        [Fact]
        public void AHomeMovesDownOnlyWhenItsZoneAllowsTheClassBelow()
        {
            Is(HomeRisk.Of(Base, -101f), RiskCause.WillMoveDown, Severity.Watch);
            Is(HomeRisk.Of(Base with { LowerClassAllowed = false }, -101f), RiskCause.CannotMoveDown, Severity.Warning);
            Is(HomeRisk.Of(Base with { Class = HomeClass.Low }, -101f), RiskCause.CannotMoveDown, Severity.Warning);
        }

        [Fact]
        public void AHomeReadyToMoveUpDoesNotMoveDown()
        {
            Assert.Null(HomeRisk.Of(Base with { GameWealth = 72f }, -101f));
        }

        [Fact]
        public void TheDemandIsComparedInWholePeople()
        {
            Assert.Null(HomeRisk.Of(Base, -100.5f));
        }

        [Fact]
        public void TheAbandonListRaisesTheLevelNotTheCause()
        {
            Is(HomeRisk.Of(Base with { InAbandonList = true }, -101f), RiskCause.WillMoveDown, Severity.Critical);
            Is(HomeRisk.Of(Base with { InAbandonList = true, LowerClassAllowed = false }, -101f), RiskCause.CannotMoveDown, Severity.Critical);
            Assert.Null(HomeRisk.Of(Base with { InAbandonList = true }, 0f));
        }

        [Fact]
        public void NothingDuringTheWarmUpOrWithoutData()
        {
            HomeWealthInput[] homes = { Base with { FloodChecks = 2 } };
            Assert.Single(HomeRisk.Evaluate(homes, Demand(0f), false));
            Assert.Empty(HomeRisk.Evaluate(homes, Demand(0f), true));
            Assert.Empty(HomeRisk.Evaluate(null, Demand(0f), false));
            Assert.Empty(HomeRisk.Evaluate(homes, null, false));
        }

        [Fact]
        public void WithoutTheDemandOfItsClassOnlyTheCountersApply()
        {
            HomeWealthInput low = Base with { Class = HomeClass.Low };
            Assert.Empty(HomeRisk.Evaluate(new[] { low }, Demand(-500f), false));
            Is(HomeRisk.Evaluate(new[] { low with { LowLandValuePasses = 1 } }, Demand(-500f), false).Single(), RiskCause.LowLandValue, Severity.Critical, 1);
        }

        [Fact]
        public void TheWorstLevelComesFirstThenThePoorest()
        {
            HomeWealthInput[] homes =
            {
                Base with { LotIndex = 1, GameWealth = 30f, FloodChecks = 1 },
                Base with { LotIndex = 2, GameWealth = 20f },
                Base with { LotIndex = 3, GameWealth = 25f, FloodChecks = 1 },
            };
            Assert.Equal(new[] { 25f, 30f, 20f }, HomeRisk.Evaluate(homes, Demand(-101f), false).Select(l => l.Home.GameWealth));
        }
    }
}
