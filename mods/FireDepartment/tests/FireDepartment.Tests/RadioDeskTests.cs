using System.Collections.Generic;
using FireDepartment.Core;
using Xunit;

namespace FireDepartment.Tests
{
    public class RadioDeskTests
    {
        private sealed class Same : IDice
        {
            public double Next() => 0.0;
        }

        private readonly RadioDesk desk = new RadioDesk(new Same());
        private readonly List<ActiveFire> active = new List<ActiveFire>();

        [Fact]
        public void A_fire_is_told_from_the_alarm_to_the_closing_line()
        {
            ActiveFire fire = Start(FireLevel.Moderate);
            Expect(RadioMoment.Alarm, RadioVoice.Dispatch, 0);
            Run(fire, 6); // the truck leaves at 5 s
            Expect(RadioMoment.Answer, RadioVoice.Crew, 0);
            Run(fire, 25); // it arrives at 30 s
            Expect(RadioMoment.OnScene, RadioVoice.Crew, 3);
            Run(fire, 30);
            End(fire, FireOutcome.Saved);
            Expect(RadioMoment.CrewOut, RadioVoice.Crew, 6);
            Expect(RadioMoment.Closing, RadioVoice.Dispatch, 7);
            Nothing();
        }

        [Fact]
        public void One_line_at_a_time_with_a_short_breath()
        {
            Start(FireLevel.Moderate);
            Assert.False(desk.TryNext(true, RadioCalls.All, RadioTier.Near, out _, out _));
            desk.Advance(RadioDesk.Breath / 2);
            Assert.False(desk.TryNext(false, RadioCalls.All, RadioTier.Near, out _, out _));
            desk.Advance(RadioDesk.Breath);
            Assert.True(desk.TryNext(false, RadioCalls.All, RadioTier.Near, out _, out _));
        }

        [Fact]
        public void A_line_that_waits_too_long_is_dropped()
        {
            Start(FireLevel.Moderate);
            desk.Advance(RadioDesk.MostWait + 1);
            Nothing();
            Assert.Equal(0, desk.Waiting);
        }

        [Fact]
        public void Two_alarm_calls_are_20_seconds_apart()
        {
            ActiveFire first = Start(FireLevel.Moderate);
            Expect(RadioMoment.Alarm, RadioVoice.Dispatch, 0);
            desk.Advance(10);
            Start(FireLevel.Large); // too soon
            Nothing();
            desk.Advance(10);
            Start(FireLevel.Extreme);
            Expect(RadioMoment.Alarm, RadioVoice.Dispatch, 6);
        }

        [Fact]
        public void The_same_take_is_not_said_twice_in_a_row()
        {
            var lines = new List<int>();
            for (int i = 0; i < 4; i++)
            {
                ActiveFire fire = Start(FireLevel.Large);
                lines.Add(Next().Line);
                active.Remove(fire);
                desk.Watch(active);
                desk.Advance(RadioDesk.AlarmGap);
            }
            Assert.Equal(new[] { 6, 0, 6, 0 }, lines);
        }

        [Fact]
        public void The_ladder_line_needs_a_ladder()
        {
            var lines = new List<int>();
            var dice = new RadioDesk(new High());
            foreach (int ladders in new[] { 0, 1 })
            {
                ActiveFire fire = Fire(FireLevel.Moderate, ladders);
                var one = new List<ActiveFire> { fire };
                dice.Alarm(fire, BuildingKind.Home, one);
                fire.Advance(6);
                dice.Advance(RadioDesk.AlarmGap);
                dice.Watch(one);
                Assert.True(dice.TryNext(false, RadioCalls.All, RadioTier.Near, out RadioTake take, out RadioMoment moment));
                if (moment == RadioMoment.Alarm) Assert.True(dice.TryNext(false, RadioCalls.All, RadioTier.Near, out take, out moment));
                lines.Add(take.Line);
                dice.Clear();
            }
            Assert.Equal(new[] { 1, 2 }, lines);
        }

        [Fact]
        public void Of_many_fires_only_the_largest_speaks()
        {
            ActiveFire large = Start(FireLevel.Large);
            Expect(RadioMoment.Alarm, RadioVoice.Dispatch, 6);
            desk.Advance(RadioDesk.AlarmGap);
            ActiveFire moderate = Start(FireLevel.Moderate);
            Nothing();
            moderate.Advance(6);
            desk.Watch(active);
            Nothing();
            moderate.Advance(100);
            active.Remove(moderate);
            desk.Ended(moderate, FireOutcome.Saved, active);
            Nothing();
            Run(large, 6);
            Assert.Equal(RadioMoment.Answer, Moment());
        }

        [Fact]
        public void Far_from_the_camera_only_the_alarm_is_heard()
        {
            ActiveFire fire = Start(FireLevel.Moderate);
            Assert.True(desk.TryNext(false, RadioCalls.All, RadioTier.Far, out _, out _));
            Run(fire, 6);
            Assert.False(desk.TryNext(false, RadioCalls.All, RadioTier.Far, out _, out _));
        }

        [Fact]
        public void A_loaded_fire_does_not_repeat_its_past()
        {
            ActiveFire fire = Fire(FireLevel.Moderate, 0);
            fire.Advance(40);
            active.Add(fire);
            desk.Watch(active);
            Nothing();
            End(fire, FireOutcome.Saved);
            Assert.Equal(RadioMoment.CrewOut, Moment());
        }

        [Fact]
        public void A_lost_building_and_a_fire_without_crew_say_no_fire_out()
        {
            ActiveFire fire = Start(FireLevel.Moderate);
            Next();
            Run(fire, 70);
            End(fire, FireOutcome.Lost);
            Nothing();

            var alone = new ActiveFire(2, 0f, 0f, 0, -1, 0, 0, 60, false, NoCover.NoStation, 0, FirePhase.Burning);
            active.Add(alone);
            desk.Advance(RadioDesk.AlarmGap);
            desk.Alarm(alone, BuildingKind.Home, active);
            Nothing();
        }

        [Theory]
        [InlineData(RadioCalls.All, RadioTier.Near, RadioMoment.Answer, FireLevel.Moderate, true)]
        [InlineData(RadioCalls.All, RadioTier.Far, RadioMoment.Closing, FireLevel.Extreme, false)]
        [InlineData(RadioCalls.AlarmOnly, RadioTier.Close, RadioMoment.OnScene, FireLevel.Large, false)]
        [InlineData(RadioCalls.AlarmOnly, RadioTier.Far, RadioMoment.Alarm, FireLevel.Moderate, true)]
        [InlineData(RadioCalls.LargeOnly, RadioTier.Near, RadioMoment.Alarm, FireLevel.Moderate, false)]
        [InlineData(RadioCalls.LargeOnly, RadioTier.Near, RadioMoment.CrewOut, FireLevel.Large, true)]
        public void The_filters_of_the_player(RadioCalls calls, RadioTier tier, RadioMoment moment, FireLevel level, bool heard)
        {
            Assert.Equal(heard, RadioRules.Allows(calls, tier, moment, level));
        }

        [Theory]
        [InlineData(1000, 1000, RadioTier.Far)]
        [InlineData(299, 1000, RadioTier.Near)]
        [InlineData(1000, 299, RadioTier.Near)]
        [InlineData(1000, 10, RadioTier.Near)]
        [InlineData(59, 1000, RadioTier.Close)]
        public void The_tier_follows_the_camera(double truck, double fire, RadioTier tier) => Assert.Equal(tier, RadioRules.TierOf(truck, fire));

        [Fact]
        public void The_volume_is_the_option_times_the_tier()
        {
            Assert.Equal(0.75f, RadioRules.Volume(2, RadioTier.Close), 3);
            Assert.Equal(0.3f, RadioRules.Volume(3, RadioTier.Far), 3);
            Assert.Equal(0.175f, RadioRules.Volume(0, RadioTier.Near), 3);
        }

        private sealed class High : IDice
        {
            public double Next() => 0.99;
        }

        private static ActiveFire Fire(FireLevel level, int ladders) =>
            new ActiveFire(1, 0f, 0f, 0, 9, 30, 30, 60, true, NoCover.None, 0, FirePhase.Burning)
                .With(level, 1, new[] { new Crew(9, 1, ladders, 5, 30) }, false);

        private ActiveFire Start(FireLevel level)
        {
            ActiveFire fire = Fire(level, 0);
            active.Add(fire);
            desk.Alarm(fire, BuildingKind.Home, active);
            return fire;
        }

        private void Run(ActiveFire fire, double seconds)
        {
            fire.Advance(seconds);
            desk.Advance(seconds);
            desk.Watch(active);
        }

        private void End(ActiveFire fire, FireOutcome outcome)
        {
            active.Remove(fire);
            desk.Ended(fire, outcome, active);
            desk.Watch(active);
        }

        private RadioTake Next()
        {
            Assert.True(desk.TryNext(false, RadioCalls.All, RadioTier.Near, out RadioTake take, out _));
            return take;
        }

        private RadioMoment Moment()
        {
            Assert.True(desk.TryNext(false, RadioCalls.All, RadioTier.Near, out _, out RadioMoment moment));
            return moment;
        }

        private void Expect(RadioMoment moment, RadioVoice voice, int line)
        {
            Assert.True(desk.TryNext(false, RadioCalls.All, RadioTier.Near, out RadioTake take, out RadioMoment said));
            Assert.Equal((moment, voice, line), (said, take.Voice, take.Line));
        }

        private void Nothing() => Assert.False(desk.TryNext(false, RadioCalls.All, RadioTier.Near, out _, out _));
    }
}
