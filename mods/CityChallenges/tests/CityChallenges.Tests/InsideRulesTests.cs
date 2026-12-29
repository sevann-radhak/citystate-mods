using CityChallenges.Logic;
using Xunit;

namespace CityChallenges.Tests
{
    /// <summary>Part 5c: the rules that end the inside view, and the light factor of its lamps.</summary>
    public class InsideRulesTests
    {
        private static InsideFrame Good()
        {
            return new InsideFrame { ModelCurrent = true };
        }

        [Fact]
        public void All_good_is_None_and_each_reason_alone_gives_its_own_end()
        {
            Assert.Equal(InsideEnd.None, InsideRules.Judge(Good()));

            var gone = Good(); gone.ModelCurrent = false;
            Assert.Equal(InsideEnd.ModelGone, InsideRules.Judge(gone));

            var moved = Good(); moved.HolderMoved = true;
            Assert.Equal(InsideEnd.Moved, InsideRules.Judge(moved));

            var following = Good(); following.Following = true;
            Assert.Equal(InsideEnd.Following, InsideRules.Judge(following));

            var other = Good(); other.OtherScreen = true;
            Assert.Equal(InsideEnd.OtherScreen, InsideRules.Judge(other));
        }

        [Fact]
        public void Two_reasons_together_give_the_first_in_the_order()
        {
            var both = Good(); both.HolderMoved = true; both.OtherScreen = true; both.FollowerOff = 5f;
            Assert.Equal(InsideEnd.Moved, InsideRules.Judge(both));

            var camera = Good(); camera.FollowerOff = 5f; camera.LookOff = 5f; camera.MoveInput = true;
            Assert.Equal(InsideEnd.CameraTaken, InsideRules.Judge(camera));
        }

        [Fact]
        public void A_look_offset_without_input_is_the_edge_of_the_screen_and_is_None()
        {
            var edge = Good(); edge.LookOff = 5f;
            Assert.Equal(InsideEnd.None, InsideRules.Judge(edge));
        }

        [Fact]
        public void A_look_offset_with_input_is_PlayerMoved_and_without_offset_is_None()
        {
            var moved = Good(); moved.LookOff = 5f; moved.MoveInput = true;
            Assert.Equal(InsideEnd.PlayerMoved, InsideRules.Judge(moved));

            var click = Good(); click.LookOff = 0f; click.MoveInput = true;
            Assert.Equal(InsideEnd.None, InsideRules.Judge(click));
        }

        [Fact]
        public void A_follower_of_0_4_is_None_and_0_6_is_CameraTaken_also_with_input()
        {
            var near = Good(); near.FollowerOff = 0.4f;
            Assert.Equal(InsideEnd.None, InsideRules.Judge(near));

            var far = Good(); far.FollowerOff = 0.6f;
            Assert.Equal(InsideEnd.CameraTaken, InsideRules.Judge(far));

            far.MoveInput = true; far.LookOff = 5f;
            Assert.Equal(InsideEnd.CameraTaken, InsideRules.Judge(far));
        }

        [Fact]
        public void Lamp_factor_is_30_by_day_1_by_night_and_limited()
        {
            Assert.Equal(1f, InsideRules.LampFactor(1f, 30f), 4);
            Assert.Equal(30f, InsideRules.LampFactor(0f, 30f), 4);

            float halfway = InsideRules.LampFactor(0.5f, 30f);
            Assert.True(halfway > 5f && halfway < 6f);

            Assert.Equal(30f, InsideRules.LampFactor(-1f, 30f), 4);
            Assert.Equal(1f, InsideRules.LampFactor(2f, 30f), 4);
        }

        [Fact]
        public void A_day_factor_below_1_or_not_a_number_counts_as_1()
        {
            Assert.Equal(1f, InsideRules.LampFactor(0f, 0f), 4);
            Assert.Equal(1f, InsideRules.LampFactor(0f, float.NaN), 4);
        }
    }
}
