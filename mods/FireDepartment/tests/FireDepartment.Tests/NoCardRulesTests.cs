using FireDepartment.Core;
using Xunit;

namespace FireDepartment.Tests
{
    public class NoCardRulesTests
    {
        [Fact]
        public void AReadyPrivateBuildingGetsACard()
        {
            Assert.Null(NoCardRules.Why((LotStage)2, false, false, false));
        }

        [Theory]
        [InlineData(0, false, false, true, "fd_nocard_empty")]
        [InlineData(1, false, false, true, "fd_nocard_unfinished")]
        [InlineData(1, true, true, true, "fd_nocard_unfinished")]
        [InlineData(3, false, false, true, "fd_nocard_abandoned")]
        [InlineData(2, true, false, true, "fd_nocard_service")]
        [InlineData(2, true, true, false, "fd_nocard_public_off")]
        [InlineData(2, true, true, true, null)]
        public void TheReasonIsTheOneThatApplies(int stage, bool service, bool publicService, bool publicBurns, string key)
        {
            Assert.Equal(key, NoCardRules.Why((LotStage)stage, service, publicService, publicBurns));
        }
    }
}
