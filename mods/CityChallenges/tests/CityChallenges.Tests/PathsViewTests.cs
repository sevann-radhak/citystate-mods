using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using CityChallenges.Core;
using CityChallenges.Logic;
using Xunit;

namespace CityChallenges.Tests
{
    /// <summary>The path line, the path window rows and the footer, with the English texts. And the length of the new texts.</summary>
    public class PathsViewTests
    {
        private static TextTable English()
        {
            return TextTable.Parse(File.ReadAllText(Path.Combine(System.AppContext.BaseDirectory, "English.json")));
        }

        private static RewardsState Chosen(string path, int highest = 5, int pathMonth = 100, double last = 0)
        {
            return new RewardsState { HighestLevel = highest, Path = path, PathMonth = pathMonth, AskedPath = true, LastPath = last };
        }

        [Fact]
        public void Below_level_3_the_line_says_when_paths_open_and_has_no_button()
        {
            PathLine line = PathsView.Line(new RewardsState { HighestLevel = 2 }, 2, English());
            Assert.Equal("Paths open at mayor level 3.", line.Text);
            Assert.False(line.ShowButton);
        }

        [Fact]
        public void From_level_3_without_a_path_the_line_asks_to_choose_with_the_button()
        {
            PathLine line = PathsView.Line(new RewardsState { HighestLevel = 3 }, 3, English());
            Assert.Equal("Choose a path for your city.", line.Text);
            Assert.True(line.ShowButton);
        }

        [Fact]
        public void With_a_path_the_line_shows_the_path_and_last_months_benefit()
        {
            PathLine line = PathsView.Line(Chosen(PathIds.Industry, last: 1550), 5, English());
            Assert.Equal("Path: Industry. Last month: +" + PathsView.Money(1550), line.Text);
            Assert.True(line.ShowButton);
        }

        [Fact]
        public void The_level_used_is_the_higher_of_the_file_and_the_medals()
        {
            PathLine line = PathsView.Line(new RewardsState { HighestLevel = 2 }, 4, English());
            Assert.Equal("Choose a path for your city.", line.Text);
        }

        [Fact]
        public void An_unreadable_file_shows_its_note_in_the_line_and_no_button()
        {
            PathLine line = PathsView.Line(new RewardsState { Unreadable = "x" }, 7, English());
            Assert.Equal("The path file could not be read. No benefits in this city.", line.Text);
            Assert.False(line.ShowButton);
        }

        [Fact]
        public void The_window_is_locked_below_level_3_and_has_no_rows()
        {
            PathWindowView view = PathsView.Window(new RewardsState { HighestLevel = 2 }, 2, 0, null, null, true, English());
            Assert.Equal("Paths open at mayor level 3.", view.Locked);
            Assert.Empty(view.Rows);
        }

        [Fact]
        public void The_window_has_five_rows_with_names_in_the_fixed_order()
        {
            PathWindowView view = PathsView.Window(new RewardsState { HighestLevel = 3 }, 3, 0, null, null, true, English());

            Assert.Null(view.Locked);
            Assert.Equal(new[] { "Industry", "Commerce", "Middle class", "Education", "Traffic" }, view.Rows.Select(r => r.Name));
            Assert.All(view.Rows, r => Assert.Equal("Choose", r.Button));
            Assert.All(view.Rows, r => Assert.True(r.ButtonEnabled));
        }

        [Theory]
        [InlineData(3, "2 % extra industry tax each month")]
        [InlineData(5, "4 % extra industry tax each month")]
        [InlineData(8, "6 % extra industry tax each month")]
        public void Each_row_says_what_it_gives_at_the_step_of_the_level(int level, string effect)
        {
            PathWindowView view = PathsView.Window(new RewardsState { HighestLevel = level }, level, 0, null, null, true, English());
            Assert.Equal(effect, view.Rows[0].Effect);
        }

        [Fact]
        public void Education_and_traffic_give_back_costs_at_3_6_9_percent()
        {
            PathWindowView view = PathsView.Window(new RewardsState { HighestLevel = 7 }, 7, 0, null, null, true, English());
            Assert.Equal("9 % of school costs back each month", view.Rows[3].Effect);
            Assert.Equal("9 % of transport costs back monthly, not road upkeep", view.Rows[4].Effect);
        }

        [Fact]
        public void The_active_path_is_marked_active_and_has_no_button()
        {
            PathWindowView view = PathsView.Window(Chosen(PathIds.Commerce, highest: 5), 5, 500, null, null, true, English());
            PathRowView row = view.Rows.Single(r => r.Id == PathIds.Commerce);

            Assert.Equal("Active", row.Mark);
            Assert.Null(row.Button);
        }

        [Fact]
        public void The_path_that_fits_the_city_gets_the_mark()
        {
            PathWindowView view = PathsView.Window(new RewardsState { HighestLevel = 3 }, 3, 0, PathIds.Traffic, null, true, English());
            Assert.Equal("Fits your city", view.Rows.Single(r => r.Id == PathIds.Traffic).Mark);
            Assert.Null(view.Rows.Single(r => r.Id == PathIds.Industry).Mark);
        }

        [Fact]
        public void While_the_change_waits_the_other_rows_show_the_months_and_no_choice()
        {
            PathWindowView view = PathsView.Window(Chosen(PathIds.Industry, highest: 5, pathMonth: 100), 5, 130, null, null, true, English());

            PathRowView other = view.Rows.Single(r => r.Id == PathIds.Commerce);
            Assert.False(other.ButtonEnabled);
            Assert.Equal("You can change in 30 months.", other.WaitText);
        }

        [Fact]
        public void After_60_months_the_other_rows_can_be_chosen()
        {
            PathWindowView view = PathsView.Window(Chosen(PathIds.Industry, highest: 5, pathMonth: 100), 5, 160, null, null, true, English());

            PathRowView other = view.Rows.Single(r => r.Id == PathIds.Commerce);
            Assert.True(other.ButtonEnabled);
            Assert.Null(other.WaitText);
        }

        [Fact]
        public void The_first_click_turns_the_button_into_confirm()
        {
            PathWindowView view = PathsView.Window(new RewardsState { HighestLevel = 3 }, 3, 0, null, PathIds.Middle, true, English());
            Assert.Equal("Confirm", view.Rows.Single(r => r.Id == PathIds.Middle).Button);
            Assert.Equal("Choose", view.Rows.Single(r => r.Id == PathIds.Industry).Button);
        }

        [Fact]
        public void The_footer_has_the_interest_the_festival_the_change_rule_and_the_limit()
        {
            PathWindowView view = PathsView.Window(Chosen(PathIds.Industry, highest: 5), 5, 500, null, null, true, English());

            Assert.Contains("Also: 20 % of your debt interest comes back.", view.Footer);
            Assert.Contains("Also: once a year, a festival brings new residents.", view.Footer);
            Assert.Contains("You can change your path once every 5 years.", view.Footer);
            Assert.Contains("Path benefits: at most 3 % of your tax income. Monuments: at most 2 %.", view.Footer);
        }

        [Fact]
        public void The_footer_has_the_last_months_amounts_when_there_is_a_path()
        {
            PathWindowView view = PathsView.Window(Chosen(PathIds.Industry, last: 1550), 5, 500, null, null, true, English());
            Assert.Contains(view.Footer, line => line.StartsWith("Path: Industry. Last month: +"));
            Assert.Contains(view.Footer, line => line.StartsWith("Interest back last month: +"));
        }

        [Fact]
        public void With_the_benefits_off_the_footer_says_so()
        {
            PathWindowView on = PathsView.Window(Chosen(PathIds.Industry), 5, 500, null, null, true, English());
            PathWindowView off = PathsView.Window(Chosen(PathIds.Industry), 5, 500, null, null, false, English());

            Assert.DoesNotContain("City benefits are off in the options.", on.Footer);
            Assert.Contains("City benefits are off in the options.", off.Footer);
        }

        [Fact]
        public void Money_has_no_decimals_and_no_negative_sign()
        {
            Assert.Equal(PathsView.Money(1234.4), PathsView.Money(1234));
            Assert.Equal(PathsView.Money(0), PathsView.Money(-5));
            Assert.Equal(PathsView.Money(0), PathsView.Money(double.NaN));
        }

        [Theory]
        [InlineData("1.5")]
        [InlineData("1.4")]
        [InlineData("1.3")]
        [InlineData("1.2")]
        [InlineData("1.1")]
        [InlineData("")]
        [InlineData(null)]
        [InlineData("0.9")]
        public void What_s_new_for_each_version_takes_at_most_15_seconds_in_English(string seen)
        {
            // Time = words / 4 + 1 s for each card.
            int total = 0;
            int cards = 0;
            foreach (string key in CityChallenges.Logic.WhatsNewRule.KeysFor(seen))
            {
                total += English().Get(key).Split(new[] { ' ' }, System.StringSplitOptions.RemoveEmptyEntries).Length;
                cards++;
            }
            double seconds = total / 4.0 + cards;
            Assert.True(seconds <= 15.0, "What's new for " + seen + " takes " + seconds + " s; the limit is 15 s.");
        }

        [Fact]
        public void Every_key_of_the_whats_new_card_exists_in_english()
        {
            foreach (string seen in new[] { "1.5", "1.4", "1.3", "1.2", "1.1", "", null, "0.9" })
            {
                foreach (string key in CityChallenges.Logic.WhatsNewRule.KeysFor(seen))
                {
                    Assert.True(English().Has(key), key);
                }
            }
        }

        [Fact]
        public void The_whats_new_card_version_is_1_8()
        {
            Assert.Equal("1.8", CityChallenges.Logic.WhatsNewRule.CardVersion);
            Assert.True(CityChallenges.Logic.WhatsNewRule.Due(true, "1.5"));
            Assert.False(CityChallenges.Logic.WhatsNewRule.Due(true, "1.8"));
            Assert.Empty(CityChallenges.Logic.WhatsNewRule.KeysFor("1.8"));
            Assert.Equal(new[] { "whatsnew.1", "whatsnew.from17" }, CityChallenges.Logic.WhatsNewRule.KeysFor("1.7"));
            Assert.Equal(new[] { "whatsnew.1", "whatsnew.from16" }, CityChallenges.Logic.WhatsNewRule.KeysFor("1.6"));
        }

        [Fact]
        public void A_player_from_1_4_gets_the_new_text_and_the_text_of_1_4()
        {
            Assert.Equal(new[] { TextKeys.WhatsNew1, TextKeys.WhatsNewFrom14 }, CityChallenges.Logic.WhatsNewRule.KeysFor("1.4"));
        }

        [Fact]
        public void A_player_from_1_3_gets_the_text_of_1_3()
        {
            Assert.Equal(new[] { TextKeys.WhatsNew1, TextKeys.WhatsNewFrom13 }, CityChallenges.Logic.WhatsNewRule.KeysFor("1.3"));
        }

        [Fact]
        public void A_player_from_1_2_gets_the_text_of_1_2()
        {
            Assert.Equal(new[] { TextKeys.WhatsNew1, TextKeys.WhatsNewFrom12 }, CityChallenges.Logic.WhatsNewRule.KeysFor("1.2"));
        }

        [Fact]
        public void A_player_from_1_1_or_1_0_gets_the_older_text()
        {
            var older = new[] { TextKeys.WhatsNew1, TextKeys.WhatsNewOlder };
            Assert.Equal(older, CityChallenges.Logic.WhatsNewRule.KeysFor("1.1"));
            Assert.Equal(older, CityChallenges.Logic.WhatsNewRule.KeysFor(""));
            Assert.Equal(older, CityChallenges.Logic.WhatsNewRule.KeysFor(null));
        }

        [Fact]
        public void The_path_texts_of_English_are_the_fixed_texts()
        {
            TextTable english = English();
            Assert.Equal("Paths", english.Get(TextKeys.PathOpen));
            Assert.Equal("City paths", english.Get(TextKeys.PathTitle));
            Assert.Equal("City benefits (path and monuments)", english.Get(TextKeys.OptionBenefits));
            Assert.Equal("Year 3: the city festival brings new residents", english.Get(TextKeys.NoticeFestival, 3));
            Assert.Equal("Your city follows the Traffic path.", english.Get(TextKeys.NoticePathChosen, "Traffic"));
        }

        [Fact]
        public void Every_path_key_of_each_path_exists_in_English()
        {
            TextTable english = English();
            foreach (string path in PathIds.All)
            {
                Assert.True(english.Has(TextKeys.PathName(path)), path);
                Assert.True(english.Has(TextKeys.PathEffect(path)), path);
            }
        }
    }
}
