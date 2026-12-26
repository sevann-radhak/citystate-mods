using System.Collections.Generic;
using CityChallenges.Core;
using Xunit;

namespace CityChallenges.Tests
{
    public class SaveAndJsonTests
    {
        [Fact]
        public void Save_round_trip_keeps_medals_counters_and_followed()
        {
            var state = new CityState { HistoryChecked = true };
            state.Medals["star1"] = new MedalRecord { ChallengeId = "star1", Level = MedalLevel.Gold, Month = 17, WithHelp = false, FromHistory = true };
            state.CountersFor("health")[0] = 7;
            state.Follow("health");

            string text = CitySave.Write(state);
            Assert.True(CitySave.TryRead(text, out CityState back, out string error), error);

            Assert.True(back.HistoryChecked);
            Assert.Equal(MedalLevel.Gold, back.LevelOf("star1"));
            Assert.Equal(17, back.Medals["star1"].Month);
            Assert.True(back.Medals["star1"].FromHistory);
            Assert.Equal(7, back.CountersFor("health")[0]);
            Assert.Equal(new[] { "health" }, back.Followed.ToArray());
        }

        [Fact]
        public void Unknown_ids_are_kept_through_read_and_write()
        {
            var state = new CityState();
            state.Medals["removed_challenge"] = new MedalRecord { ChallengeId = "removed_challenge", Level = MedalLevel.Silver, Month = 40 };
            state.CountersFor("removed_challenge")[1] = 3;

            Assert.True(CitySave.TryRead(CitySave.Write(state), out CityState back, out string error), error);
            Assert.Equal(MedalLevel.Silver, back.LevelOf("removed_challenge"));

            string again = CitySave.Write(back);
            Assert.Contains("removed_challenge", again);
        }

        [Fact]
        public void Broken_save_is_refused_with_a_message()
        {
            Assert.False(CitySave.TryRead("{", out CityState state, out string error));
            Assert.NotNull(error);
            Assert.Equal("{", state.Unreadable);
            Assert.Equal("{", CitySave.Write(state));
        }

        [Fact]
        public void Save_of_another_format_is_refused()
        {
            Assert.False(CitySave.TryRead("{\"format\":\"other\",\"version\":1}", out _, out string error));
            Assert.NotNull(error);
        }

        [Fact]
        public void Save_from_a_newer_version_is_refused()
        {
            Assert.False(CitySave.TryRead("{\"format\":\"city-challenges\",\"version\":2}", out _, out string error));
            Assert.Contains("newer", error);
        }

        [Fact]
        public void Medal_with_unknown_level_refuses_the_whole_save()
        {
            string text = "{\"format\":\"city-challenges\",\"version\":1,\"medals\":[{\"id\":\"x\",\"level\":\"platinum\",\"month\":1}]}";

            Assert.False(CitySave.TryRead(text, out _, out string error));
            Assert.NotNull(error);
        }

        [Fact]
        public void Follow_allows_three_challenges_only()
        {
            var state = new CityState();

            Assert.True(state.Follow("a"));
            Assert.True(state.Follow("b"));
            Assert.True(state.Follow("c"));
            Assert.False(state.Follow("d"));
            Assert.True(state.Follow("a"));
            Assert.Equal(3, state.Followed.Count);
        }

        [Fact]
        public void Json_parses_nested_values_and_escapes()
        {
            var root = (Dictionary<string, object>)Json.Parse("{\"a\": [1, -2.5e1, true, null, \"x\\n\\u0041\"], \"b\": {}}");

            var list = (List<object>)root["a"];
            Assert.Equal(1.0, list[0]);
            Assert.Equal(-25.0, list[1]);
            Assert.Equal(true, list[2]);
            Assert.Null(list[3]);
            Assert.Equal("x\nA", list[4]);
        }

        [Fact]
        public void Json_rejects_trailing_text()
        {
            Assert.Throws<System.FormatException>(() => Json.Parse("{} x"));
        }

        [Fact]
        public void Json_write_then_parse_gives_the_same_text()
        {
            var obj = new Dictionary<string, object> { { "s", "quote \" and \\ slash" }, { "n", 12 }, { "l", new List<object> { "a", false } } };

            object back = Json.Parse(Json.Write(obj));

            Assert.Equal("quote \" and \\ slash", ((Dictionary<string, object>)back)["s"]);
            Assert.Equal(12.0, ((Dictionary<string, object>)back)["n"]);
        }
    }
}
