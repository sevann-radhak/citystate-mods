using System.Collections.Generic;
using System.Linq;
using CityChallenges.Core;
using CityChallenges.Logic;
using Xunit;

namespace CityChallenges.Tests
{
    /// <summary>The widths of the monument buttons: "build" and "back" are wide, the others are short. The row fits the card.</summary>
    public class WonderButtonWidthTests
    {
        private const float Gap = 12f;
        private const float RowRoom = 1020f; // the card width less both margins

        [Fact]
        public void Build_and_back_are_420_wide_and_show_and_move_are_260()
        {
            Assert.Equal(420f, WondersView.ButtonWidth("build"));
            Assert.Equal(420f, WondersView.ButtonWidth("back"));
            Assert.Equal(260f, WondersView.ButtonWidth("move"));
            Assert.Equal(260f, WondersView.ButtonWidth("show"));
        }

        [Fact]
        public void An_empty_row_has_no_width()
        {
            Assert.Equal(0f, WondersView.RowWidth(new List<string>(), Gap));
            Assert.Equal(0f, WondersView.RowWidth(null, Gap));
        }

        [Fact]
        public void One_button_is_its_own_width()
        {
            Assert.Equal(420f, WondersView.RowWidth(new List<string> { "build" }, Gap));
            Assert.Equal(260f, WondersView.RowWidth(new List<string> { "show" }, Gap));
        }

        [Fact]
        public void Two_buttons_are_both_widths_and_one_gap()
        {
            Assert.Equal(420f + Gap + 260f, WondersView.RowWidth(new List<string> { "back", "show" }, Gap));
            Assert.Equal(260f + Gap + 260f, WondersView.RowWidth(new List<string> { "move", "show" }, Gap));
        }

        [Fact]
        public void The_pyramid_buttons_fit_the_card_when_built_and_when_complete()
        {
            var state = new RewardsState { HighestLevel = 8, Path = PathIds.Industry };
            WonderFacts ready = new WonderFacts { Month = 500, TaxIncome = 3200, Balance = 300000, Presence = WonderPresence.Absent };
            WonderCard build = WondersView.Cards(state, WonderCatalog.Parse(System.IO.File.ReadAllText(System.IO.Path.Combine(System.AppContext.BaseDirectory, "wonders.json"))), 0,
                id => ready, TextTable.Parse(System.IO.File.ReadAllText(System.IO.Path.Combine(System.AppContext.BaseDirectory, "English.json"))),
                x => x.ToString()).Single(c => c.Id == "pyramid");
            Assert.True(RowWidth(build) <= RowRoom);
            Assert.Equal(new List<string> { "build" }, WondersView.ButtonOrder(build));

            state.Wonders.Add(new WonderRecord { Id = "pyramid", StartMonth = 100 });
            var done = new WonderFacts { Month = 112, TaxIncome = 3200, Balance = 300000, Presence = WonderPresence.Unknown };
            WonderCard show = WondersView.Cards(state, WonderCatalog.Parse(System.IO.File.ReadAllText(System.IO.Path.Combine(System.AppContext.BaseDirectory, "wonders.json"))), 0,
                id => done, TextTable.Parse(System.IO.File.ReadAllText(System.IO.Path.Combine(System.AppContext.BaseDirectory, "English.json"))),
                x => x.ToString()).Single(c => c.Id == "pyramid");
            Assert.True(RowWidth(show) <= RowRoom);
            Assert.Equal(new List<string> { "move", "show" }, WondersView.ButtonOrder(show));
        }

        private static float RowWidth(WonderCard card)
        {
            return WondersView.RowWidth(WondersView.ButtonOrder(card), Gap);
        }

        [Fact]
        public void The_widest_row_fits_the_card()
        {
            Assert.Equal(692f, WondersView.RowWidth(new List<string> { "back", "show" }, Gap));
            Assert.True(WondersView.RowWidth(new List<string> { "back", "show" }, Gap) <= RowRoom);
            Assert.True(WondersView.RowWidth(new List<string> { "move", "show" }, Gap) <= RowRoom);
            Assert.True(WondersView.RowWidth(new List<string> { "build" }, Gap) <= RowRoom);
        }
    }
}
