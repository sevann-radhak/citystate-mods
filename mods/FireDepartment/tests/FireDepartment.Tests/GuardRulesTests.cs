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
        // game stations, choice
        [InlineData(true, GuardChoice.NotAsked, true)]
        [InlineData(true, GuardChoice.KeepPaused, true)]
        [InlineData(true, GuardChoice.UseModFires, false)]
        [InlineData(false, GuardChoice.NotAsked, false)]
        [InlineData(false, GuardChoice.KeepPaused, false)]
        [InlineData(false, GuardChoice.UseModFires, false)]
        public void Fires_are_paused_only_with_game_stations_and_no_use_of_our_fires(bool gameStations, GuardChoice choice, bool expected)
        {
            Assert.Equal(expected, GuardRules.FiresPaused(gameStations, choice));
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
    }
}
