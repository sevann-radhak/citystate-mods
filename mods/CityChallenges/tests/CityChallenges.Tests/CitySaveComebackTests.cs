using System.Collections.Generic;
using CityChallenges.Core;
using Xunit;

namespace CityChallenges.Logic.Tests
{
    /// <summary>City Challenges 1.7, step B2: the comeback state in the save. No game types.</summary>
    public class CitySaveComebackTests
    {
        [Fact]
        public void The_crisis_state_is_written_and_read_back()
        {
            var state = new CityState();
            ComebackState c = state.ComebackFor("lifeback");
            c.Since = 1;
            c.Good = 2;
            c.GoodSince = 5;
            c.Done.Add(new ComebackDone(1, 4));
            c.Done.Add(new ComebackDone(20, 30));

            string text = CitySave.Write(state);
            CityState back;
            string error;
            Assert.True(CitySave.TryRead(text, out back, out error), error);

            ComebackState read = back.ComebackFor("lifeback");
            Assert.Equal(1, read.Since);
            Assert.Equal(2, read.Good);
            Assert.Equal(5, read.GoodSince);
            Assert.Equal(0, read.Bad);
            Assert.Equal(2, read.Done.Count);
            Assert.Equal(20, read.Done[1].From);
            Assert.Equal(30, read.Done[1].To);
        }

        [Fact]
        public void A_save_without_comebacks_reads_as_before()
        {
            var state = new CityState { LastMonth = 12 };
            string text = CitySave.Write(state);
            Assert.DoesNotContain("comebacks", text);

            CityState back;
            string error;
            Assert.True(CitySave.TryRead(text, out back, out error), error);
            Assert.Empty(back.Comebacks);
            Assert.Equal(12, back.LastMonth);
        }

        [Fact]
        public void A_save_with_comebacks_keeps_the_medals_too()
        {
            var state = new CityState();
            state.ComebackFor("lifeback").Since = 3;
            state.Medals["other"] = new MedalRecord { ChallengeId = "other", Level = MedalLevel.Silver, Month = 9 };
            string text = CitySave.Write(state);

            CityState back;
            string error;
            Assert.True(CitySave.TryRead(text, out back, out error), error);
            Assert.Equal(MedalLevel.Silver, back.LevelOf("other"));
            Assert.Equal(3, back.ComebackFor("lifeback").Since);
        }

        [Fact]
        public void A_wrong_crisis_leaves_out_only_its_own_id_and_the_medals_stay()
        {
            string text = "{\"format\":\"city-challenges\",\"version\":1,\"medals\":[{\"id\":\"other\",\"level\":\"gold\",\"month\":4,\"withHelp\":false,\"fromHistory\":false}],"
                + "\"comebacks\":{\"lifeback\":{\"bad\":0,\"since\":3,\"good\":0,\"goodSince\":-1,\"done\":[]},\"workback\":{\"bad\":\"three\",\"since\":-1,\"good\":0,\"goodSince\":-1}}}";
            CityState back;
            string error;
            Assert.True(CitySave.TryRead(text, out back, out error), error);
            Assert.Equal(3, back.ComebackFor("lifeback").Since);
            Assert.False(back.Comebacks.ContainsKey("workback"));
            Assert.Equal(new[] { "workback" }, back.Dropped.ToArray());
            Assert.Equal(MedalLevel.Gold, back.LevelOf("other"));
        }

        [Fact]
        public void A_comebacks_list_instead_of_an_object_is_dropped_and_the_save_loads()
        {
            CityState back;
            string error;
            Assert.True(CitySave.TryRead("{\"format\":\"city-challenges\",\"version\":1,\"comebacks\":[1,2]}", out back, out error), error);
            Assert.Empty(back.Comebacks);
            Assert.Equal(new[] { "comebacks" }, back.Dropped.ToArray());
        }

        [Fact]
        public void A_bad_line_in_done_leaves_out_the_whole_crisis()
        {
            string text = "{\"format\":\"city-challenges\",\"version\":1,\"comebacks\":{\"lifeback\":{\"bad\":0,\"since\":3,\"good\":0,\"goodSince\":-1,\"done\":[{\"from\":1,\"to\":\"x\"}]}}}";
            CityState back;
            string error;
            Assert.True(CitySave.TryRead(text, out back, out error), error);
            Assert.Empty(back.Comebacks);
            Assert.Equal(new[] { "lifeback" }, back.Dropped.ToArray());
        }

        [Fact]
        public void The_medal_month_of_a_run_is_written_and_read_back()
        {
            var state = new CityState();
            state.ComebackFor("lifeback").Done.Add(new ComebackDone(1, 4) { MedalMonth = 7 });
            CityState back;
            string error;
            Assert.True(CitySave.TryRead(CitySave.Write(state), out back, out error), error);
            Assert.Equal(7, back.ComebackFor("lifeback").Done[0].MedalMonth);
        }

        [Fact]
        public void A_run_saved_without_the_medal_month_reads_with_minus_one_and_no_error()
        {
            string text = "{\"format\":\"city-challenges\",\"version\":1,\"comebacks\":{\"lifeback\":{\"bad\":0,\"since\":-1,\"good\":0,\"goodSince\":-1,\"done\":[{\"from\":1,\"to\":4}]}}}";
            CityState back;
            string error;
            Assert.True(CitySave.TryRead(text, out back, out error), error);
            Assert.Equal(-1, back.ComebackFor("lifeback").Done[0].MedalMonth);
            Assert.Empty(back.Dropped);
        }
    }
}
