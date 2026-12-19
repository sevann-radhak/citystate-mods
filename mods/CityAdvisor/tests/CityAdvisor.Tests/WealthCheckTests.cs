using System.Collections.Generic;
using System.Linq;
using CityAdvisor.src.Core.City;
using CityAdvisor.src.Core.Outcomes;
using CityAdvisor.src.Core.Robustness;
using Xunit;

namespace CityAdvisor.Tests
{
    /// <summary>P9: the comparisons of the wealth formula with the game, the parts they switch off and the game fingerprint (S5, S6, S9).</summary>
    public class WealthCheckTests
    {
        /// <summary>Homes whose game wealth is the mod's, plus a gap for the first ones.</summary>
        private static List<HomeWealthInput> Homes(int count, int shifted = 0, float gap = 2f)
        {
            var homes = new List<HomeWealthInput>();
            for (int i = 0; i < count; i++)
            {
                var h = new HomeWealthInput
                {
                    LotIndex = i, Residents = 20, Productivity = 40f + i, TaxScore = 60f, PropertyRent = 60f, HomeValue = 40f, HealthcareCost = 3f, CommuteSeconds = 500f,
                };
                homes.Add(h with { GameWealth = HomeWealth.Wealth(h) + (i < shifted ? gap : 0f) });
            }
            return homes;
        }

        [Fact]
        public void EqualNumbersPass()
        {
            WealthCheckResult r = WealthCheck.Compare(Homes(30), 0);
            Assert.Equal(20, r.Sampled);
            Assert.Equal(0, r.Off);
            Assert.True(r.Pass);
        }

        [Theory]
        [InlineData(5, false)]
        [InlineData(4, true)]
        public void MoreThanOneInFiveOffFails(int shifted, bool pass)
        {
            WealthCheckResult r = WealthCheck.Compare(Homes(30, shifted), 0);
            Assert.Equal(20, r.Sampled);
            Assert.Equal(shifted, r.Off);
            Assert.Equal(2f, r.MaxGap, 3);
            Assert.Equal(pass, r.Pass);
        }

        [Fact]
        public void WithoutHomesThereIsNoDecision()
        {
            Assert.Null(WealthCheck.Compare(new List<HomeWealthInput>(), 0).Pass);
            Assert.Null(WealthCheck.Compare(Homes(3).Select(h => h with { Residents = 0 }).ToList(), 0).Pass);
        }

        [Fact]
        public void EachRoundLooksAtOtherHomes()
        {
            List<HomeWealthInput> homes = Homes(40, shifted: 1);   // Only the first home is off
            Assert.Equal(1, WealthCheck.Compare(homes, 0).Off);
            Assert.Equal(0, WealthCheck.Compare(homes, 1).Off);
        }

        [Fact]
        public void ThePotentialsMustMatchTheSumOfTheHomes()
        {
            List<HomeWealthInput> homes = ClassOutlookTests.ExampleHomes();
            ClassPotentials game = ClassOutlookTests.PotentialsOf(homes, 15000);
            Assert.True(WealthCheck.PotentialsMatch(game, homes));
            Assert.False(WealthCheck.PotentialsMatch(game with { Middle = game.Middle + 200f }, homes));
            Assert.Null(WealthCheck.PotentialsMatch(null, homes));
            Assert.Null(WealthCheck.PotentialsMatch(game, null));
            Assert.Null(WealthCheck.PotentialsMatch(new ClassPotentials(0, 0f, 0f, 0f, 0f), homes));
        }

        [Fact]
        public void AChangeOfThePopulationAloneDoesNotFail()
        {
            List<HomeWealthInput> homes = ClassOutlookTests.ExampleHomes();
            ClassPotentials game = ClassOutlookTests.PotentialsOf(homes, 15000);
            List<HomeWealthInput> grown = homes.Select(h => h with { Residents = 113 }).ToList();   // 13 % more people, the same shares
            Assert.True(WealthCheck.PotentialsMatch(game, grown));
            Assert.Null(WealthCheck.PotentialsMatch(game, homes.Select(h => h with { Residents = 0 }).ToList()));
            Assert.Null(WealthCheck.PotentialsMatch(game, new List<HomeWealthInput>()));
        }

        [Theory]
        [InlineData(0.004f, true)]
        [InlineData(0.006f, false)]
        public void AShareCanDifferByHalfAPoint(float gap, bool pass)
        {
            List<HomeWealthInput> homes = ClassOutlookTests.ExampleHomes();
            ClassPotentials game = ClassOutlookTests.PotentialsOf(homes, 15000);
            float moved = gap * game.Total;   // From low to middle: the total stays the same
            Assert.Equal(pass, WealthCheck.PotentialsMatch(game with { Low = game.Low - moved, Middle = game.Middle + moved }, homes));
        }

        [Fact]
        public void TheModPotentialsAreTheSumOfTheHomesByClass()
        {
            List<HomeWealthInput> homes = ClassOutlookTests.ExampleHomes();
            ClassPotentials mod = WealthCheck.ModPotentials(new ClassPotentials(15000, 0f, 1f, 0f, 0f), homes);
            Assert.Equal(0f, mod.Informal, 1);
            Assert.Equal(13333.3f, mod.Low, 1);
            Assert.Equal(1666.7f, mod.Middle, 1);
            Assert.Equal(0f, mod.High, 1);
            Assert.Null(WealthCheck.ModPotentials(null, homes));
        }

        [Fact]
        public void TheOffPartsHaveTheirTextKeys()
        {
            Assert.Equal(new[] { "cityadvisor.contract.wealth" }, new ContractState { Wealth = false }.OffKeys());
            Assert.Equal(new[] { "cityadvisor.contract.classes" }, new ContractState { Classes = false }.OffKeys());
        }

        [Fact]
        public void OnlyTheCheckedGameDllIsVerified()
        {
            Assert.True(GameFingerprint.IsVerified(GameFingerprint.Verified));
            Assert.True(GameFingerprint.IsVerified(GameFingerprint.Verified.ToUpperInvariant()));
            Assert.False(GameFingerprint.IsVerified("abc"));
            Assert.Null(GameFingerprint.IsVerified(null));
        }
    }
}
