using CityChallenges.Logic;
using Xunit;

namespace CityChallenges.Tests
{
    /// <summary>How dark the evening is for the flames of the monuments.</summary>
    public class WonderDuskTests
    {
        [Fact]
        public void Noon_is_day()
        {
            Assert.Equal(0f, WonderDusk.Of(12f, 20f));
        }

        [Fact]
        public void Four_in_the_afternoon_is_still_day()
        {
            Assert.Equal(0f, WonderDusk.Of(16f, 20f));
        }

        [Fact]
        public void Midnight_is_night_when_the_night_begins_at_20()
        {
            Assert.Equal(1f, WonderDusk.Of(0f, 20f));
        }

        [Fact]
        public void Seven_in_the_morning_is_as_dark_as_five_in_the_afternoon()
        {
            Assert.Equal(WonderDusk.Of(17f, 20f), WonderDusk.Of(7f, 20f));
        }

        [Fact]
        public void The_evening_grows_between_the_start_and_the_night()
        {
            float value = WonderDusk.Of(18f, 20f);
            Assert.InRange(value, 0.49f, 0.51f);
        }

        [Fact]
        public void A_night_that_begins_at_15_gives_no_error_and_a_value_between_0_and_1()
        {
            float value = WonderDusk.Of(3f, 15f);
            Assert.InRange(value, 0f, 1f);
        }

        [Fact]
        public void A_night_that_begins_at_1_is_night_from_the_evening_on()
        {
            Assert.Equal(1f, WonderDusk.Of(0f, 1f));
            Assert.Equal(0f, WonderDusk.Of(12f, 1f));
        }

        [Fact]
        public void A_not_a_number_is_day()
        {
            Assert.Equal(0f, WonderDusk.Of(float.NaN, 20f));
            Assert.Equal(0f, WonderDusk.Of(0f, float.NaN));
        }
    }
}
