using System.Collections.Generic;
using System.Globalization;
using FireDepartment.Core;
using Xunit;

namespace FireDepartment.Tests
{
    public class FireStateTests
    {
        private const int CityMonth = 7;
        private const int CityDay = 12;

        private static ActiveFire BurningFire(int lot)
        {
            FireForecast forecast = FireRules.Forecast(1000.0, 117.5, 2, 25.0, NoCover.None);
            var fire = new ActiveFire(lot, 1.5f, -2f, 4, 2, forecast);
            fire.Advance(70.5);
            return fire;
        }

        private static FireState FullState()
        {
            var state = new FireState();
            state.Buildings = 1234;
            state.Schedule.Begin(3);
            state.Schedule.StationOpened(4); // grace ends at month 5
            state.History.Count(5, FireOutcome.Saved);
            state.History.Count(5, FireOutcome.Lost);
            state.History.AddEvent(new FireEvent(5, FireOutcome.Lost, NoCover.NoRoad, 1.5f, -2.25f, BuildingKind.Factory));
            state.History.RememberFire(7, 5);
            state.History.HoldLot(8, 6);
            state.Active.Add(BurningFire(9));
            return state;
        }

        private static IEnumerable<string> BrokenTexts()
        {
            return new[]
            {
                "", "{", "}", "[", "null", "42", "\"text\"", "{\"format\":1,", "{\"format\":}",
                "{\"format\" 1}", "{\"buildings\":12,}", "{\"a\":1} x", "{'format':1}", "NaN",
                "{\"active\":[1,2,]}", "tru", "{\"month\":01}", "\"\\u12\"",
                "{\"buildings\":-}", "[[[[", "{\"format\":1}}",
            };
        }

        [Theory]
        [InlineData(FireOutcome.Saved)]
        [InlineData(FireOutcome.Lost)]
        [InlineData(FireOutcome.Damaged)]
        public void Each_result_of_a_fire_round_trips(FireOutcome outcome)
        {
            var state = new FireState();
            state.History.AddEvent(new FireEvent(5, outcome, NoCover.NoStation, 1f, 2f, BuildingKind.Home));
            FireState back = FireState.FromJson(state.ToJson(CityMonth, CityDay), CityMonth, CityDay, out _);
            Assert.Equal(outcome, back.History.Events[0].Outcome);
        }

        [Fact]
        public void Full_state_round_trips()
        {
            FireState state = FullState();
            string json = state.ToJson(CityMonth, CityDay);

            FireState back = FireState.FromJson(json, CityMonth, CityDay, out string problem);
            Assert.Equal(string.Empty, problem);

            Assert.Equal(1234, back.Buildings);
            Assert.Equal(3, back.Schedule.StartMonth);
            Assert.Equal(5, back.Schedule.GraceEndMonth);
            Assert.False(back.Schedule.FirstFireDone);
            Assert.True(back.Schedule.StationSeen);

            Assert.Equal(new YearNumbers(2, 1, 1), back.History.Last12Months(5));
            Assert.Single(back.History.Events);
            FireEvent e = back.History.Events[0];
            Assert.Equal(FireOutcome.Lost, e.Outcome);
            Assert.Equal(NoCover.NoRoad, e.Reason);
            Assert.Equal(1.5f, e.X);
            Assert.Equal(-2.25f, e.Z);
            Assert.Equal(BuildingKind.Factory, e.Kind);
            Assert.True(back.History.IsImmune(7, 6));
            Assert.True(back.History.IsHeld(8, 7));

            Assert.Single(back.Active);
            ActiveFire fire = back.Active[0];
            ActiveFire original = state.Active[0];
            Assert.Equal(9, fire.LotIndex);
            Assert.Equal(1.5f, fire.X);
            Assert.Equal(-2f, fire.Z);
            Assert.Equal(4, fire.BuiltMonth);
            Assert.Equal(2, fire.StationLot);
            Assert.Equal(70.5, fire.Elapsed, 9);
            Assert.Equal(original.Arrival, fire.Arrival, 9);
            Assert.Equal(original.Control, fire.Control, 9);
            Assert.Equal(original.Limit, fire.Limit, 9);
            Assert.False(fire.WillBeSaved);
            Assert.Equal(NoCover.None, fire.NoCover);
            Assert.Equal(FirePhase.CrewArrived, fire.Phase);
            Near.Assert(original.Intensity, fire.Intensity, 1e-12);

            Assert.Equal(json, back.ToJson(CityMonth, CityDay));
        }

        [Theory]
        [MemberData(nameof(BrokenTextsData))]
        public void Broken_text_gives_a_new_state_and_a_problem(string text)
        {
            FireState state = FireState.FromJson(text, CityMonth, CityDay, out string problem);
            Assert.False(string.IsNullOrEmpty(problem));
            Assert.Equal(0, state.Buildings);
            Assert.Empty(state.Active);
            Assert.Equal(-1, state.Schedule.StartMonth);
        }

        public static IEnumerable<object[]> BrokenTextsData()
        {
            foreach (string text in BrokenTexts()) yield return new object[] { text };
        }

        [Fact]
        public void Newer_format_gives_a_new_state_and_a_problem()
        {
            FireState state = FireState.FromJson("{\"format\":2,\"buildings\":500,\"month\":7,\"day\":12}", CityMonth, CityDay, out string problem);
            Assert.False(string.IsNullOrEmpty(problem));
            Assert.Equal(0, state.Buildings);
        }

        [Fact]
        public void Unknown_fields_are_ignored()
        {
            string text = "{\"format\":1,\"month\":7,\"day\":12,\"buildings\":55,\"future\":{\"x\":[1,2,3]},\"other\":\"v\"}";
            FireState state = FireState.FromJson(text, CityMonth, CityDay, out string problem);
            Assert.Equal(string.Empty, problem);
            Assert.Equal(55, state.Buildings);
        }

        [Fact]
        public void Missing_fields_take_their_defaults()
        {
            FireState state = FireState.FromJson("{\"format\":1,\"month\":7,\"day\":12}", CityMonth, CityDay, out string problem);
            Assert.Equal(string.Empty, problem);
            Assert.Equal(0, state.Buildings);
            Assert.Equal(-1, state.Schedule.StartMonth);
            Assert.False(state.Schedule.FirstFireDone);
            Assert.Empty(state.Active);
        }

        [Fact]
        public void Wrong_type_for_buildings_takes_the_default()
        {
            FireState state = FireState.FromJson("{\"month\":7,\"day\":12,\"buildings\":\"many\"}", CityMonth, CityDay, out _);
            Assert.Equal(0, state.Buildings);
        }

        [Theory]
        [InlineData(8, CityDay)]
        [InlineData(CityMonth, 13)]
        public void Other_date_keeps_the_rest_and_drops_the_active_fires(int month, int day)
        {
            string json = FullState().ToJson(CityMonth, CityDay);
            FireState state = FireState.FromJson(json, month, day, out string problem);
            Assert.False(string.IsNullOrEmpty(problem));
            Assert.Equal(1234, state.Buildings);
            Assert.Equal(3, state.Schedule.StartMonth);
            Assert.Empty(state.Active);
            Assert.Equal(2, state.History.Last12Months(5).Fires);
        }

        [Fact]
        public void More_than_8_active_fires_keeps_the_first_8()
        {
            var state = new FireState();
            for (int lot = 0; lot < 9; lot++) state.Active.Add(BurningFire(lot));

            FireState back = FireState.FromJson(state.ToJson(CityMonth, CityDay), CityMonth, CityDay, out string problem);
            Assert.Equal(FireState.MaxSavedFires, back.Active.Count);
            Assert.Equal(0, back.Active[0].LotIndex);
            Assert.Equal(7, back.Active[7].LotIndex);
            Assert.False(string.IsNullOrEmpty(problem));
        }

        [Theory]
        [InlineData("es-CO")]
        [InlineData("de-DE")]
        public void Round_trip_is_the_same_in_other_cultures(string culture)
        {
            CultureInfo before = CultureInfo.CurrentCulture;
            try
            {
                CultureInfo.CurrentCulture = new CultureInfo(culture);
                string json = FullState().ToJson(CityMonth, CityDay);
                Assert.Contains("70.5", json);

                FireState back = FireState.FromJson(json, CityMonth, CityDay, out string problem);
                Assert.Equal(string.Empty, problem);
                Assert.Equal(70.5, back.Active[0].Elapsed, 9);
                Assert.Equal(json, back.ToJson(CityMonth, CityDay));
            }
            finally
            {
                CultureInfo.CurrentCulture = before;
            }
        }
    }
}
