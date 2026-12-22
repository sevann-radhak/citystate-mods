using CityAdvisor.src.Core.Advising;
using CityAdvisor.src.Core.City;
using Xunit;

namespace CityAdvisor.Tests
{
    /// <summary>Design 2.3: the game's sector investment against the mod's copy (the "one point less" estimate) and its self-test.</summary>
    public class InvestmentCheckTests
    {
        [Fact]
        public void NoGameValueMeansNoDecisionSoTheCopyIsTheReserve()
        {
            Assert.Null(FinanceMath.InvestmentMatches(null, 20.0));
        }

        [Fact]
        public void GameValueEqualToTheCopyMatches()
        {
            float game = (float)FinanceMath.SectorInvestment(20.0);

            Assert.True(FinanceMath.InvestmentMatches(game, 20.0));
        }

        [Fact]
        public void GameValueFarFromTheCopyDoesNotMatch()
        {
            // A game that reports the investment in percent would be 100 times the copy: the self-test must say no.
            float game = (float)FinanceMath.SectorInvestment(20.0) * 100f;

            Assert.False(FinanceMath.InvestmentMatches(game, 20.0));
        }

        [Fact]
        public void NaNIsNoDecision()
        {
            Assert.Null(FinanceMath.InvestmentMatches(float.NaN, 20.0));
        }

        [Fact]
        public void JobsPerPointAreUnknownWhenTheRuleIsNotTheGames()
        {
            float expected = AlertMath.JobsPerTaxPoint(0, 20f, 10000f, 0f, 0f);

            Assert.True(expected > 0f);
            Assert.Equal(expected, AlertMath.JobsPerTaxPoint(0, 20f, 10000f, 0f, 0f, 0.8875f));
            Assert.Equal(0f, AlertMath.JobsPerTaxPoint(0, 20f, 10000f, 0f, 0f, 0.5f));
        }

        [Fact]
        public void TheDestinationUsesTheInvestmentOfTheGame()
        {
            DemandSnapshot With(float? game) => new DemandSnapshot(new[]
            {
                new DemandLine(TaxClass.LowIncome, 0f, 0f, 0f, 0f, 10000, 10f), new DemandLine(TaxClass.MiddleIncome, 0f, 0f, 0f, 0f, 0, 10f),
                new DemandLine(TaxClass.HighIncome, 0f, 0f, 0f, 0f, 0, 10f), new DemandLine(TaxClass.BasicRetail, 0f, 5000f, -5000f, 0f, 0, 20f, game),
            });
            float Destination(float? game) => DemandMath.Destination(With(game), With(game).Of(TaxClass.BasicRetail)).Value;

            Assert.Equal(Destination(null), Destination(0.8875f), 2);   // The base game: the same number as before
            Assert.Equal(825f, Destination(0.5f), 2);                   // 10,000 x 0.33 x 0.5 x 0.5
        }

        [Fact]
        public void CopyAtTwoPercentIsWholeAndAtFortyPercentIsSmaller()
        {
            Assert.Equal(1.0, FinanceMath.SectorInvestment(2.0), 9);
            Assert.True(FinanceMath.SectorInvestment(40.0) < FinanceMath.SectorInvestment(20.0));
        }
    }
}
