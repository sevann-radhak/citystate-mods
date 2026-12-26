using FireDepartment.Core;
using Xunit;

namespace FireDepartment.Tests
{
    public class PanelFollowTests
    {
        private static readonly object Home = new object(), Factory = new object();

        [Fact]
        public void TheBuildingOfAPanelThatWasOpenBeforeTheMapIsNew()
        {
            var follow = new PanelFollow();

            Assert.True(follow.Changed(Home));
            Assert.False(follow.Changed(Home));
        }

        [Fact]
        public void AClickOnAnotherBuildingWithThePanelOpenIsNew()
        {
            var follow = new PanelFollow();
            follow.Changed(Home);

            Assert.True(follow.Changed(Factory));
        }

        [Fact]
        public void AClosedPanelKeepsTheCardAndTheSameBuildingIsNewAgain()
        {
            var follow = new PanelFollow();
            follow.Changed(Home);

            Assert.False(follow.Changed(null));
            Assert.True(follow.Changed(Home));
        }
    }
}
