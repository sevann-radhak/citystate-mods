using CityAdvisor.src.Core.Advising;
using Xunit;

namespace CityAdvisor.Tests
{
    /// <summary>2.1.0: in "All on the map" an alert keeps its colour when the order of the list changes.</summary>
    public class V210AlertColourTests
    {
        [Fact]
        public void ANewOrderKeepsTheColours()
        {
            var slots = new AlertSlots(6);
            Assert.True(slots.Update(new[] { "a", "b", "c" }));
            Assert.Equal(new[] { 0, 1, 2 }, new[] { slots.Of("a"), slots.Of("b"), slots.Of("c") });

            Assert.False(slots.Update(new[] { "c", "a", "b" }));   // The same alerts: the legend is still right
            Assert.Equal(new[] { 0, 1, 2 }, new[] { slots.Of("a"), slots.Of("b"), slots.Of("c") });
        }

        [Fact]
        public void ANewAlertDoesNotTakeTheColourOfAnother()
        {
            var slots = new AlertSlots(6);
            _ = slots.Update(new[] { "a", "b" });
            Assert.True(slots.Update(new[] { "new", "a", "b" }));
            Assert.Equal(new[] { 2, 0, 1 }, new[] { slots.Of("new"), slots.Of("a"), slots.Of("b") });
        }

        [Fact]
        public void AnAlertThatComesBackHasItsColour()
        {
            var slots = new AlertSlots(6);
            _ = slots.Update(new[] { "a", "b" });
            Assert.True(slots.Update(new[] { "b" }));
            Assert.True(slots.Update(new[] { "c", "b" }));
            Assert.True(slots.Update(new[] { "a", "b", "c" }));
            Assert.Equal(new[] { 0, 1, 2 }, new[] { slots.Of("a"), slots.Of("b"), slots.Of("c") });
        }

        [Fact]
        public void WithNoFreeColourANewAlertTakesTheOneOfAnAlertThatWentAway()
        {
            var slots = new AlertSlots(2);
            _ = slots.Update(new[] { "a", "b" });
            _ = slots.Update(new[] { "b", "c" });
            Assert.Equal(0, slots.Of("c"));
            Assert.Equal(1, slots.Of("b"));
        }

        [Fact]
        public void MoreAlertsThanColoursStayInTheRange()
        {
            var slots = new AlertSlots(2);
            _ = slots.Update(new[] { "a", "b", "c", "d", "e" });
            Assert.Equal(new[] { 0, 1, 0, 1, 0 }, new[] { slots.Of("a"), slots.Of("b"), slots.Of("c"), slots.Of("d"), slots.Of("e") });
        }

        [Fact]
        public void ClearStartsAgainWithTheOrderOfTheList()
        {
            var slots = new AlertSlots(6);
            _ = slots.Update(new[] { "a", "b" });
            slots.Clear();
            Assert.True(slots.Update(new[] { "b", "a" }));
            Assert.Equal(0, slots.Of("b"));
        }
    }
}
