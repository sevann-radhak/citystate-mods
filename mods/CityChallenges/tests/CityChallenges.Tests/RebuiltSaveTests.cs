using CityChallenges.Core;
using Xunit;

namespace CityChallenges.Logic.Tests
{
    /// <summary>City Challenges 1.7, extra "rebuilt": the save of the count and the held places.</summary>
    public class RebuiltSaveTests
    {
        [Fact]
        public void The_count_and_the_places_are_written_and_read_back()
        {
            var state = new CityState();
            state.Rebuilt.Count = 2;
            state.Rebuilt.Places.Add(new HeldPlace(5, 12.5f, -3f));

            CityState back;
            string error;
            Assert.True(CitySave.TryRead(CitySave.Write(state), out back, out error));
            Assert.Null(error);
            Assert.Equal(2, back.Rebuilt.Count);
            Assert.Single(back.Rebuilt.Places);
            Assert.Equal(5, back.Rebuilt.Places[0].Index);
            Assert.Equal(12.5f, back.Rebuilt.Places[0].X);
        }

        [Fact]
        public void A_save_without_the_extra_reads_with_nothing_held_and_no_error()
        {
            CityState back;
            string error;
            Assert.True(CitySave.TryRead(CitySave.Write(new CityState()), out back, out error));
            Assert.Equal(0, back.Rebuilt.Count);
            Assert.Empty(back.Rebuilt.Places);
            Assert.DoesNotContain("rebuilt", back.Dropped);
        }

        [Fact]
        public void A_wrong_part_drops_only_the_extra()
        {
            var state = new CityState();
            state.Rebuilt.Count = 4;
            state.Rebuilt.Places.Add(new HeldPlace(1, 1f, 1f));
            string text = CitySave.Write(state).Replace("\"places\"", "\"placez\"");

            CityState back;
            string error;
            Assert.True(CitySave.TryRead(text, out back, out error));
            Assert.Null(error);
            Assert.Equal(0, back.Rebuilt.Count);
            Assert.Empty(back.Rebuilt.Places);
            Assert.Contains("rebuilt", back.Dropped);
        }
    }
}
