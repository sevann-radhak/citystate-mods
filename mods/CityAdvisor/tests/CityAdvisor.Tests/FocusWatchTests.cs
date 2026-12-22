using CityAdvisor.src.Core.Advising;
using Xunit;

namespace CityAdvisor.Tests
{
    /// <summary>1.6.0 §1.4 (parte 1B): the focus of a line card judges its card on each scan. Pure rules, no game.</summary>
    public class FocusWatchTests
    {
        [Fact]
        public void ACardThatIsStillThereKeepsTheFocusLive()
        {
            Assert.Equal(FocusState.Live, FocusWatch.Decide(true, true, 100, 300));
        }

        [Fact]
        public void AGoneCardOfASettlingLineWaitsAndKeepsItsMarks()
        {
            // The line is re-traced after an edit: the marks stay until it settles, even if the bus lane already grew.
            Assert.Equal(FocusState.Reading, FocusWatch.Decide(false, true, 100, 300));
        }

        [Fact]
        public void AResolvedCardWithMoreBusLaneSaysDone()
        {
            Assert.Equal(FocusState.Done, FocusWatch.Decide(false, false, 0, 200));
        }

        [Fact]
        public void AResolvedCardWithoutMoreBusLaneSaysItIsNoLongerNeeded()
        {
            Assert.Equal(FocusState.Gone, FocusWatch.Decide(false, false, 200, 200));
        }

        [Fact]
        public void LessThanOneMetreOfNewBusLaneIsNotDone()
        {
            Assert.Equal(FocusState.Gone, FocusWatch.Decide(false, false, 200, 200 + FocusWatch.DoneMeters));
        }

        [Fact]
        public void ALineThatIsGoneEndsTheFocusWithoutDone()
        {
            // The line is not in the scan any more: its bus lane reads zero.
            Assert.Equal(FocusState.Gone, FocusWatch.Decide(false, false, 50, 0));
        }
    }
}
