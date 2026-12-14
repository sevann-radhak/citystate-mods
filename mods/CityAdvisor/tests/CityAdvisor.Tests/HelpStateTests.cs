using CityAdvisor.src.Core.Analysis;
using Xunit;

namespace CityAdvisor.Tests
{
    /// <summary>When the help card of a (?) opens and closes.</summary>
    public class HelpStateTests
    {
        private static HelpState Hovered()
        {
            var help = new HelpState();
            help.Update("staff", false, false, 1f);
            help.Update("staff", false, false, 1.3f);
            return help;
        }

        [Fact]
        public void OpensAfterAShortWait()
        {
            var help = new HelpState();
            help.Update("staff", false, false, 1f);
            Assert.Null(help.Open);

            help.Update("staff", false, false, 1.3f);
            Assert.Equal("staff", help.Open);
            Assert.False(help.Pinned);
        }

        [Fact]
        public void TheMouseCanMoveToTheCardAndStayThere()
        {
            HelpState help = Hovered();

            help.Update(null, false, false, 1.6f);    // Between the sign and the card
            help.Update("cost", true, false, 1.8f);   // On the card, above another sign
            help.Update("cost", true, false, 60f);
            Assert.Equal("staff", help.Open);

            help.Update(null, false, false, 60.3f);
            Assert.Equal("staff", help.Open);
            help.Update(null, false, false, 61f);
            Assert.Null(help.Open);
        }

        [Fact]
        public void AClickKeepsItOpenUntilTheNextClick()
        {
            HelpState help = Hovered();

            help.Update("staff", false, true, 1.4f);
            help.Update(null, false, false, 100f);
            Assert.Equal("staff", help.Open);
            Assert.True(help.Pinned);

            help.Update(null, false, true, 101f);
            Assert.Null(help.Open);
        }

        [Fact]
        public void ASecondClickOnTheSignClosesItAndTheMouseDoesNotOpenItAtOnce()
        {
            var help = new HelpState();
            help.Update("staff", false, true, 1f);    // A click does not wait
            Assert.Equal("staff", help.Open);

            help.Update("staff", false, true, 2f);
            help.Update("staff", false, false, 5f);
            Assert.Null(help.Open);

            help.Update(null, false, false, 6f);
            help.Update("staff", false, false, 7f);
            help.Update("staff", false, false, 7.5f);
            Assert.Equal("staff", help.Open);
        }

        [Fact]
        public void AClickOnAnotherSignChangesTheCard()
        {
            var help = new HelpState();
            help.Update("staff", false, true, 1f);
            help.Update("cost", false, true, 2f);

            Assert.Equal("cost", help.Open);
            Assert.True(help.Pinned);
        }
    }
}
