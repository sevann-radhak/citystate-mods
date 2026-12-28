using FireDepartment.Core;
using Xunit;

namespace FireDepartment.Tests
{
    public class GuardRulesTests
    {
        [Theory]
        // official (no style of this mod), a style without a mod mark
        [InlineData(true, true, true)] // the game's own stations
        [InlineData(true, false, false)] // another mod: every style has a mark
        [InlineData(false, true, false)] // our own styles
        [InlineData(false, false, false)]
        public void Game_stations_need_official_styles_and_one_without_a_mark(bool official, bool unmarked, bool expected)
        {
            Assert.Equal(expected, GuardRules.GameStations(official, unmarked));
        }

        [Theory]
        [InlineData(false, false, false, GameFires.None)]
        [InlineData(true, false, false, GameFires.Stations)]
        [InlineData(false, true, false, GameFires.Code)]
        [InlineData(false, false, true, GameFires.Trucks)]
        [InlineData(true, true, false, GameFires.Stations | GameFires.Code)]
        [InlineData(true, false, true, GameFires.Stations | GameFires.Trucks)]
        [InlineData(false, true, true, GameFires.Code | GameFires.Trucks)]
        [InlineData(true, true, true, GameFires.Stations | GameFires.Code | GameFires.Trucks)]
        public void Found_has_one_flag_for_each_thing_of_the_game(bool stations, bool code, bool trucks, GameFires expected)
        {
            Assert.Equal(expected, GuardRules.Found(stations, code, trucks));
        }

        [Fact]
        public void The_flag_numbers_are_stored_in_the_settings_and_never_change()
        {
            Assert.Equal(1, (int)GameFires.Stations);
            Assert.Equal(2, (int)GameFires.Code);
            Assert.Equal(4, (int)GameFires.Trucks);
        }

        [Fact]
        public void Seen_is_nothing_when_not_asked()
        {
            Assert.Equal(GameFires.None, GuardRules.Seen(GuardChoice.NotAsked, 0));
            Assert.Equal(GameFires.None, GuardRules.Seen(GuardChoice.NotAsked, 7));
        }

        [Fact]
        public void An_answer_stored_as_0_before_1_7_2_was_about_the_stations()
        {
            Assert.Equal(GameFires.Stations, GuardRules.Seen(GuardChoice.KeepPaused, 0));
        }

        [Fact]
        public void Seen_reads_the_stored_flags()
        {
            Assert.Equal(GameFires.Stations | GameFires.Code, GuardRules.Seen(GuardChoice.UseModFires, 3));
            Assert.Equal((GameFires)7, GuardRules.Seen(GuardChoice.UseModFires, 255));
        }

        [Fact]
        public void Nothing_found_keeps_the_choice()
        {
            Assert.Equal(GuardChoice.KeepPaused, GuardRules.Answer(GuardChoice.KeepPaused, GameFires.None, GameFires.None));
        }

        [Fact]
        public void The_same_things_as_before_keep_the_choice()
        {
            Assert.Equal(GuardChoice.KeepPaused, GuardRules.Answer(GuardChoice.KeepPaused, GameFires.Stations, GameFires.Stations));
        }

        [Theory]
        [InlineData(GuardChoice.KeepPaused)]
        [InlineData(GuardChoice.UseModFires)]
        public void New_code_asks_again_for_both_choices(GuardChoice choice)
        {
            Assert.Equal(GuardChoice.NotAsked, GuardRules.Answer(choice, GameFires.Stations | GameFires.Code, GameFires.Stations));
        }

        [Fact]
        public void New_trucks_ask_again()
        {
            Assert.Equal(GuardChoice.NotAsked, GuardRules.Answer(GuardChoice.UseModFires, GameFires.Stations | GameFires.Trucks, GameFires.Stations));
        }

        [Fact]
        public void Something_that_disappeared_keeps_the_choice()
        {
            Assert.Equal(GuardChoice.UseModFires, GuardRules.Answer(GuardChoice.UseModFires, GameFires.Stations, GameFires.Stations | GameFires.Code));
        }

        [Theory]
        // game things found, choice, expected paused
        [InlineData(GameFires.None, GuardChoice.NotAsked, false)]
        [InlineData(GameFires.None, GuardChoice.KeepPaused, false)]
        [InlineData(GameFires.None, GuardChoice.UseModFires, false)]
        [InlineData(GameFires.Stations, GuardChoice.NotAsked, true)]
        [InlineData(GameFires.Stations, GuardChoice.KeepPaused, true)]
        [InlineData(GameFires.Stations, GuardChoice.UseModFires, false)]
        [InlineData(GameFires.Code, GuardChoice.KeepPaused, true)]
        [InlineData(GameFires.Trucks, GuardChoice.NotAsked, true)]
        public void Fires_are_paused_only_when_the_game_has_fires_and_no_use_of_ours(GameFires found, GuardChoice choice, bool expected)
        {
            Assert.Equal(expected, GuardRules.FiresPaused(found, choice));
        }

        [Fact]
        public void A_question_is_due_only_for_a_new_thing_that_was_not_shown()
        {
            Assert.False(GuardRules.QuestionDue(GameFires.None, GuardChoice.NotAsked, GameFires.None));
            Assert.True(GuardRules.QuestionDue(GameFires.Stations, GuardChoice.NotAsked, GameFires.None));
            Assert.False(GuardRules.QuestionDue(GameFires.Stations, GuardChoice.NotAsked, GameFires.Stations));
        }

        [Fact]
        public void A_question_for_stations_then_code_is_due_again()
        {
            Assert.True(GuardRules.QuestionDue(GameFires.Stations | GameFires.Code, GuardChoice.NotAsked, GameFires.Stations));
        }

        [Fact]
        public void An_answered_question_is_not_due()
        {
            Assert.False(GuardRules.QuestionDue(GameFires.Stations | GameFires.Code, GuardChoice.KeepPaused, GameFires.Stations));
        }

        [Fact]
        public void ToStore_counts_the_trucks_as_answered_without_a_known_station()
        {
            Assert.Equal(GameFires.Stations | GameFires.Trucks, GuardRules.ToStore(GameFires.Stations, false));
            Assert.Equal(GameFires.Stations, GuardRules.ToStore(GameFires.Stations, true));
        }

        [Fact]
        public void A_news_text_about_stations_is_chosen_only_when_stations_are_new()
        {
            Assert.True(GuardRules.AboutStations(GameFires.Stations | GameFires.Code));
            Assert.False(GuardRules.AboutStations(GameFires.Code));
        }

        [Theory]
        [InlineData("", GuardChoice.NotAsked)]
        [InlineData(null, GuardChoice.NotAsked)]
        [InlineData("NotAsked", GuardChoice.NotAsked)]
        [InlineData("KeepPaused", GuardChoice.KeepPaused)]
        [InlineData("UseModFires", GuardChoice.UseModFires)]
        [InlineData("keeppaused", GuardChoice.NotAsked)] // unknown spelling
        [InlineData("2", GuardChoice.NotAsked)] // unknown value
        [InlineData("Something else", GuardChoice.NotAsked)]
        public void An_unknown_stored_value_counts_as_not_asked(string stored, GuardChoice expected)
        {
            Assert.Equal(expected, GuardRules.ChoiceOf(stored));
        }

        [Theory]
        [InlineData(GuardChoice.NotAsked)]
        [InlineData(GuardChoice.KeepPaused)]
        [InlineData(GuardChoice.UseModFires)]
        public void A_choice_is_stored_and_read_back(GuardChoice choice)
        {
            Assert.Equal(choice, GuardRules.ChoiceOf(GuardRules.NameOf(choice)));
        }

        [Fact]
        public void The_whole_story_of_a_player_who_answered_in_1_7_1()
        {
            // 1.7.1: answered "use the mod's fires" with the stations only (stored 0). The fires run.
            GuardChoice choice = GuardChoice.UseModFires;
            int stored = 0;
            GameFires found = GuardRules.Found(true, false, false);
            Assert.False(GuardRules.FiresPaused(found, GuardRules.Answer(choice, found, GuardRules.Seen(choice, stored))));

            // The game brings fires in its code: paused, asked again, the text is about fires.
            found = GuardRules.Found(true, true, false);
            GuardChoice answer = GuardRules.Answer(choice, found, GuardRules.Seen(choice, stored));
            Assert.True(GuardRules.FiresPaused(found, answer));
            GameFires shown = GameFires.None;
            Assert.True(GuardRules.QuestionDue(found, answer, shown));
            Assert.False(GuardRules.AboutStations(GuardRules.News(found, GuardRules.Seen(choice, stored))));

            // The player answers again: stored with what the game has now. The fires run and nothing is due again.
            stored = (int)GuardRules.ToStore(found, true);
            choice = GuardChoice.UseModFires;
            answer = GuardRules.Answer(choice, found, GuardRules.Seen(choice, stored));
            Assert.False(GuardRules.FiresPaused(found, answer));
            Assert.False(GuardRules.QuestionDue(found, answer, shown));
        }
    }
}
