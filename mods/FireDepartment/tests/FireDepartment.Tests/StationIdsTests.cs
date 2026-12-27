using FireDepartment.Core;
using Xunit;

namespace FireDepartment.Tests
{
    public class StationIdsTests
    {
        [Fact]
        public void Style_id_has_our_prefix_and_index()
        {
            Assert.Equal(StationIds.Prefix + "fire-3", StationIds.StyleId(3));
            Assert.Equal(StationIds.StyleId(0), StationIds.StyleId(-2));
            Assert.Equal("fc531809ebd042f5a881af1f8d3bb7b8/", StationIds.Prefix);
        }

        [Fact]
        public void Only_our_ids_are_ours()
        {
            Assert.True(StationIds.IsOurs(StationIds.StyleId(1)));
            Assert.False(StationIds.IsOurs(null));
            Assert.False(StationIds.IsOurs(string.Empty));
            Assert.False(StationIds.IsOurs("other-mod/fire-1"));
            Assert.False(StationIds.IsOurs(StationIds.ModId)); // no slash: not ours
        }

        [Theory]
        [InlineData(9, 0, true)]
        [InlineData(0, 12, true)]
        [InlineData(8, 11, false)]
        [InlineData(8, 0, false)]
        public void Fire_lot_is_service_9_or_estate_12(int service, int estate, bool expected)
        {
            Assert.Equal(expected, StationIds.IsFireLot((byte)service, (byte)estate));
        }

        [Fact]
        public void Police_lot_of_the_game_never_changes()
        {
            byte service = 8, estate = 11;
            string style = "vanilla-police";
            Assert.False(StationIds.Hide(ref service, ref estate, ref style));
            Assert.Equal((byte)8, service);
            Assert.Equal((byte)11, estate);
            Assert.Equal("vanilla-police", style);

            Assert.False(StationIds.Restore(ref service, ref estate, ref style, official: false));
            Assert.Equal((byte)8, service);
            Assert.Equal((byte)11, estate);
            Assert.Equal("vanilla-police", style);
        }

        [Fact]
        public void Hide_then_restore_gives_the_first_values_for_our_id()
        {
            byte service = 9, estate = 12;
            string style = StationIds.StyleId(2);

            Assert.True(StationIds.Hide(ref service, ref estate, ref style));
            Assert.Equal((byte)8, service);
            Assert.Equal((byte)11, estate);
            Assert.Equal(StationIds.StyleId(2), style);

            Assert.True(StationIds.Restore(ref service, ref estate, ref style, official: false));
            Assert.Equal((byte)9, service);
            Assert.Equal((byte)12, estate);
            Assert.Equal(StationIds.StyleId(2), style);
        }

        [Fact]
        public void The_brick_station_keeps_its_id_in_the_save()
        {
            Assert.Equal("fc531809ebd042f5a881af1f8d3bb7b8/fire-brick", StationIds.BrickStyle);
            byte service = 9, estate = 12;
            string style = StationIds.BrickStyle;

            Assert.True(StationIds.Hide(ref service, ref estate, ref style));
            Assert.False(StationIds.IsFireLot(service, estate)); // the save has a police station
            Assert.Equal(StationIds.BrickStyle, style);

            Assert.True(StationIds.Restore(ref service, ref estate, ref style, official: false));
            Assert.True(StationIds.IsFireLot(service, estate));
            Assert.Equal(StationIds.BrickStyle, style);
        }

        [Theory]
        [InlineData(false, false, false, "", true)] // the fire service is from this mod
        [InlineData(true, false, false, "", false)] // another mod's station
        [InlineData(true, false, false, "other/style", false)]
        [InlineData(true, false, true, "", true)] // ours in the file, the restore cleared the ID
        [InlineData(true, false, false, StationIds.BrickStyle, true)]
        [InlineData(true, true, true, "", false)] // stations of the game can always be loaded
        public void A_station_of_this_mod_is_hidden_also_when_another_mod_owns_the_service(
            bool official, bool gameStations, bool wasOurs, string styleId, bool expected)
        {
            Assert.Equal(expected, StationIds.MustHide(official, gameStations, wasOurs, styleId));
        }

        [Fact]
        public void The_brick_id_is_never_the_id_of_a_numbered_style()
        {
            for (int i = 0; i < 256; i++) Assert.NotEqual(StationIds.BrickStyle, StationIds.StyleId(i));
        }

        [Fact]
        public void Restore_official_clears_the_style_id()
        {
            byte service = 8, estate = 11;
            string style = StationIds.StyleId(2);
            Assert.True(StationIds.Restore(ref service, ref estate, ref style, official: true));
            Assert.Equal((byte)9, service);
            Assert.Equal((byte)12, estate);
            Assert.Equal(string.Empty, style);
        }

        [Fact]
        public void Foreign_style_id_becomes_ours_when_hidden()
        {
            byte service = 9, estate = 12;
            string style = "someone-else/fire-7";
            Assert.True(StationIds.Hide(ref service, ref estate, ref style));
            Assert.Equal(StationIds.StyleId(0), style);
        }

        [Fact]
        public void Second_hide_in_a_row_returns_false()
        {
            byte service = 9, estate = 12;
            string style = StationIds.StyleId(1);
            Assert.True(StationIds.Hide(ref service, ref estate, ref style));
            Assert.False(StationIds.Hide(ref service, ref estate, ref style));
            Assert.Equal((byte)8, service);
            Assert.Equal((byte)11, estate);
        }

        [Theory]
        [InlineData(0, 1)]   // a home
        [InlineData(1, 10)]  // a school
        [InlineData(10, 11)] // a prison
        public void Restore_changes_only_police_lots(int service, int estate)
        {
            byte s = (byte)service, e = (byte)estate;
            string style = StationIds.StyleId(1);
            Assert.False(StationIds.Restore(ref s, ref e, ref style, official: false));
            Assert.Equal((byte)service, s);
            Assert.Equal((byte)estate, e);
            Assert.Equal(StationIds.StyleId(1), style);
        }

        [Fact]
        public void Restore_of_a_fire_lot_or_a_foreign_style_does_nothing()
        {
            byte service = 9, estate = 12;
            string style = StationIds.StyleId(1);
            Assert.False(StationIds.Restore(ref service, ref estate, ref style, official: false));
            Assert.Equal((byte)9, service);

            byte police = 8, policeEstate = 11;
            string foreign = "someone-else/fire-1";
            Assert.False(StationIds.Restore(ref police, ref policeEstate, ref foreign, official: false));
            Assert.Equal((byte)8, police);
        }
    }
}
