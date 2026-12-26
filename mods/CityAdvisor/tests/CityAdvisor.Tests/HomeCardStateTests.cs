using CityAdvisor.src.Core.Outcomes;
using CityAdvisor.src.Core.Settings;
using Xunit;

namespace CityAdvisor.Tests
{
    /// <summary>1.9.0 A: the decision of the home card (hidden, folded or open), with no game and no Unity.</summary>
    public class HomeCardStateTests
    {
        [Fact]
        public void TheFoldedSettingIsOffByDefaultAndIsSavedAndRead()
        {
            var saved = new CityAdvisorSettings();
            Assert.False(saved.homeCardFolded);

            saved.homeCardFolded = true;
            var read = new CityAdvisorSettings();
            Assert.True(SettingsJson.TryRead(SettingsJson.Write(saved), read));
            Assert.True(read.homeCardFolded);

            var fileWithoutIt = new CityAdvisorSettings();
            Assert.True(SettingsJson.TryRead("{\"homeCard\":true}", fileWithoutIt));
            Assert.False(fileWithoutIt.homeCardFolded);
        }

        [Fact]
        public void NoHomeInTheGamePanelHidesEverything()
        {
            Assert.Equal(HomeCardState.Hidden, HomeCardDecision.Decide(false, false, false, true, false));
            Assert.Equal(HomeCardState.Hidden, HomeCardDecision.Decide(false, false, true, true, true));
        }

        [Fact]
        public void AHomeWithTheOptionOffIsHidden()
        {
            Assert.Equal(HomeCardState.Hidden, HomeCardDecision.Decide(true, false, false, false, false));
            Assert.Equal(HomeCardState.Hidden, HomeCardDecision.Decide(true, false, false, false, true));
        }

        [Fact]
        public void AHomeWithTheOptionOnShowsTheCardOrItsButton()
        {
            Assert.Equal(HomeCardState.Open, HomeCardDecision.Decide(true, false, false, true, false));
            Assert.Equal(HomeCardState.Folded, HomeCardDecision.Decide(true, false, false, true, true));
        }

        [Fact]
        public void AHiddenHomeWinsOverEverything()
        {
            Assert.Equal(HomeCardState.Hidden, HomeCardDecision.Decide(true, true, false, true, false));
            Assert.Equal(HomeCardState.Hidden, HomeCardDecision.Decide(true, true, false, true, true));
            Assert.Equal(HomeCardState.Hidden, HomeCardDecision.Decide(true, true, true, true, true));
            Assert.Equal(HomeCardState.Hidden, HomeCardDecision.Decide(true, true, true, false, false));
        }

        [Fact]
        public void AForcedHomeIsOpenEvenFoldedOrWithTheOptionOff()
        {
            Assert.Equal(HomeCardState.Open, HomeCardDecision.Decide(true, false, true, true, true));
            Assert.Equal(HomeCardState.Open, HomeCardDecision.Decide(true, false, true, false, false));
            Assert.Equal(HomeCardState.Open, HomeCardDecision.Decide(true, false, true, false, true));
        }
    }
}
