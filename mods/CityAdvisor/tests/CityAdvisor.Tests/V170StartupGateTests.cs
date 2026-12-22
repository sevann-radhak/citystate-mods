using CityAdvisor.src.Core.Robustness;
using Xunit;

namespace CityAdvisor.Tests
{
    /// <summary>1.7.0 A5: the startup window waits for another open window, 30 s at most.</summary>
    public class V170StartupGateTests
    {
        [Fact]
        public void OpensAtOnceWhenNoOtherWindowIsOpen()
        {
            Assert.True(StartupGate.MayOpen(false, 0f));
        }

        [Fact]
        public void WaitsWhileAnotherWindowIsOpen()
        {
            Assert.False(StartupGate.MayOpen(true, 0f));
            Assert.False(StartupGate.MayOpen(true, 29.9f));
        }

        [Fact]
        public void OpensAnywayAtTheLimit()
        {
            Assert.True(StartupGate.MayOpen(true, StartupGate.Limit));
            Assert.True(StartupGate.MayOpen(true, 45f));
        }

        [Fact]
        public void TheLimitIsThirtySeconds()
        {
            Assert.Equal(30f, StartupGate.Limit);
        }
    }
}
