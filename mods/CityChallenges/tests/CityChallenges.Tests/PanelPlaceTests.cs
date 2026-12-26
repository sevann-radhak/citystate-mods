using CityChallenges.Logic;
using Xunit;

namespace CityChallenges.Tests
{
    /// <summary>The follow panel's place: it stays inside the screen, and the default is on the left side.</summary>
    public class PanelPlaceTests
    {
        private const float ScreenW = 1920f;
        private const float ScreenH = 1080f;
        private const float W = 420f;
        private const float H = 362f;

        [Fact]
        public void A_place_inside_the_screen_is_kept()
        {
            PanelSpot spot = PanelPlace.Clamp(300f, 200f, W, H, ScreenW, ScreenH);

            Assert.Equal(300f, spot.X);
            Assert.Equal(200f, spot.Y);
        }

        [Fact]
        public void A_place_left_or_above_the_screen_moves_to_the_edge()
        {
            PanelSpot spot = PanelPlace.Clamp(-50f, -10f, W, H, ScreenW, ScreenH);

            Assert.Equal(0f, spot.X);
            Assert.Equal(0f, spot.Y);
        }

        [Fact]
        public void A_place_right_or_below_the_screen_moves_so_the_whole_panel_fits()
        {
            PanelSpot spot = PanelPlace.Clamp(5000f, 5000f, W, H, ScreenW, ScreenH);

            Assert.Equal(ScreenW - W, spot.X);
            Assert.Equal(ScreenH - H, spot.Y);
        }

        [Fact]
        public void A_panel_bigger_than_the_screen_starts_at_zero()
        {
            PanelSpot spot = PanelPlace.Clamp(100f, 100f, 2000f, 1200f, ScreenW, ScreenH);

            Assert.Equal(0f, spot.X);
            Assert.Equal(0f, spot.Y);
        }

        [Fact]
        public void A_not_a_number_place_starts_at_zero()
        {
            PanelSpot spot = PanelPlace.Clamp(float.NaN, float.NaN, W, H, ScreenW, ScreenH);

            Assert.Equal(0f, spot.X);
            Assert.Equal(0f, spot.Y);
        }

        [Fact]
        public void The_default_place_is_on_the_left_at_seventy_percent_of_the_height()
        {
            const float OneLine = 130f;
            PanelSpot spot = PanelPlace.Resolve(-1f, -1f, W, OneLine, 3840f, 2160f);

            Assert.Equal(PanelPlace.LeftMargin, spot.X);
            Assert.Equal(2160f * 0.7f, spot.Y, 3);
        }

        [Theory]
        [InlineData(3840f, 2160f)] // 4K, 16:9
        [InlineData(2560f, 1440f)] // 150 % UI scale
        [InlineData(1920f, 1080f)] // 200 % UI scale
        public void The_default_panel_does_not_cover_a_right_side_window(float screenW, float screenH)
        {
            const float PanelW = 420f;
            const float PanelH = 460f;
            // The window of another mod on the right side: from 1460 to 60 units from the right edge.
            float windowLeft = screenW - 1460f;
            float windowRight = screenW - 60f;

            PanelSpot spot = PanelPlace.Resolve(-1f, -1f, PanelW, PanelH, screenW, screenH);

            Assert.True(spot.X + PanelW <= windowLeft || spot.X >= windowRight);
        }

        [Fact]
        public void A_three_line_panel_at_the_default_height_is_moved_up_above_the_bottom_bar()
        {
            PanelSpot spot = PanelPlace.Resolve(-1f, -1f, W, H, ScreenW, ScreenH);

            Assert.Equal(ScreenH - PanelPlace.BottomReserve - H, spot.Y);
        }

        [Fact]
        public void A_saved_place_is_used_when_it_is_inside_the_screen()
        {
            PanelSpot spot = PanelPlace.Resolve(120f, 340f, W, H, ScreenW, ScreenH);

            Assert.Equal(120f, spot.X);
            Assert.Equal(340f, spot.Y);
        }

        [Fact]
        public void A_saved_place_from_a_bigger_screen_is_moved_inside_the_smaller_one()
        {
            PanelSpot spot = PanelPlace.Resolve(1500f, 900f, W, H, 1280f, 720f);

            Assert.Equal(1280f - W, spot.X);
            Assert.Equal(720f - H, spot.Y);
        }

        [Fact]
        public void Only_a_place_of_zero_or_more_counts_as_placed()
        {
            Assert.False(PanelPlace.IsPlaced(-1f, -1f));
            Assert.False(PanelPlace.IsPlaced(10f, -1f));
            Assert.False(PanelPlace.IsPlaced(-1f, 10f));
            Assert.True(PanelPlace.IsPlaced(0f, 0f));
        }
    }
}
