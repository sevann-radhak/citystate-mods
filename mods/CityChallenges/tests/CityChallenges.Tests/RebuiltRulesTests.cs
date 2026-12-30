using System.Collections.Generic;
using CityChallenges.Core;
using Xunit;

namespace CityChallenges.Logic.Tests
{
    /// <summary>City Challenges 1.7, extra "rebuilt": the monthly rules of the held plots. No game types.</summary>
    public class RebuiltRulesTests
    {
        private static HeldPlace Place(int index, float x = 0f, float z = 0f)
        {
            return new HeldPlace(index, x, z);
        }

        [Fact]
        public void A_built_place_counts_once_and_goes_out()
        {
            var state = new RebuiltState();
            state.Places.Add(Place(3, 10f, 10f));
            RebuiltRules.Advance(state, p => PlotState.Built, null);
            Assert.Equal(1, state.Count);
            Assert.Empty(state.Places);
        }

        [Fact]
        public void A_missing_place_goes_out_without_a_count()
        {
            var state = new RebuiltState();
            state.Places.Add(Place(3, 10f, 10f));
            RebuiltRules.Advance(state, p => PlotState.Missing, null);
            Assert.Equal(0, state.Count);
            Assert.Empty(state.Places);
        }

        [Fact]
        public void An_open_place_stays_in_the_list()
        {
            var state = new RebuiltState();
            state.Places.Add(Place(3, 10f, 10f));
            RebuiltRules.Advance(state, p => PlotState.Open, null);
            Assert.Equal(0, state.Count);
            Assert.Single(state.Places);
        }

        [Fact]
        public void A_newly_held_place_is_added_once_even_when_it_is_held_again()
        {
            var state = new RebuiltState();
            RebuiltRules.Advance(state, p => PlotState.Open, new List<HeldPlace> { Place(3, 10f, 10f) });
            RebuiltRules.Advance(state, p => PlotState.Open, new List<HeldPlace> { Place(3, 10.2f, 10f) });
            Assert.Single(state.Places);
        }

        [Fact]
        public void More_than_200_places_drop_the_oldest_first()
        {
            var state = new RebuiltState();
            for (int i = 0; i < 201; i++) state.Places.Add(Place(i, i * 10f, 0f));
            RebuiltRules.Advance(state, p => PlotState.Open, null);
            Assert.Equal(200, state.Places.Count);
            Assert.Equal(1, state.Places[0].Index);
        }

        [Fact]
        public void Only_the_held_text_marks_a_plot()
        {
            Assert.True(RebuiltRules.IsHeld(new Dictionary<string, object> { { "state", "held" } }));
            Assert.False(RebuiltRules.IsHeld(new Dictionary<string, object> { { "state", "burning" } }));
            Assert.False(RebuiltRules.IsHeld(new Dictionary<string, object> { { "state", 1 } }));
            Assert.False(RebuiltRules.IsHeld(new Dictionary<string, object> { { "months", 2 } }));
            Assert.False(RebuiltRules.IsHeld(null));
        }
    }
}
