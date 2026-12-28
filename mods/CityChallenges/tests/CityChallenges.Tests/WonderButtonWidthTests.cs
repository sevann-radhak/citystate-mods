using System.Collections.Generic;
using CityChallenges.Core;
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
        public void The_widest_row_fits_the_card()
        {
            Assert.Equal(692f, WondersView.RowWidth(new List<string> { "back", "show" }, Gap));
            Assert.True(WondersView.RowWidth(new List<string> { "back", "show" }, Gap) <= RowRoom);
            Assert.True(WondersView.RowWidth(new List<string> { "move", "show" }, Gap) <= RowRoom);
            Assert.True(WondersView.RowWidth(new List<string> { "build" }, Gap) <= RowRoom);
        }
    }
}
