using FireDepartment.Core;
using Xunit;

namespace FireDepartment.Tests
{
    public class SmallFireTests
    {
        private const double Seconds = 30.0;

        private static ActiveFire Small() => ActiveFire.Small(3, 1f, 2f, 10, Seconds);

        [Fact]
        public void A_small_fire_never_has_a_crew_arrived_phase()
        {
            ActiveFire fire = Small();
            bool sawSaved = false;
            for (int i = 0; i < 40; i++)
            {
                FirePhase phase = fire.Advance(1.0);
                Assert.NotEqual(FirePhase.CrewArrived, phase);
                if (phase == FirePhase.Saved) sawSaved = true;
            }
            Assert.True(sawSaved);
        }

        [Fact]
        public void A_small_fire_is_saved_after_its_seconds()
        {
            ActiveFire fire = Small();
            Assert.Equal(FireLevel.Small, fire.Level);
            Assert.Equal(FirePhase.Burning, fire.Advance(Seconds - 0.5));
            Assert.Equal(FirePhase.Saved, fire.Advance(0.5));
        }

        [Fact]
        public void A_small_fire_smokes_at_0_25_while_it_burns_and_0_when_saved()
        {
            ActiveFire fire = Small();
            fire.Advance(10.0);
            Assert.Equal(FirePhase.Burning, fire.Phase);
            Assert.Equal(0.25, fire.Intensity, 9);

            fire.Advance(20.0);
            Assert.Equal(FirePhase.Saved, fire.Phase);
            Assert.Equal(0.0, fire.Intensity, 9);
        }
    }
}
