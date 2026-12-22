using System.Collections.Generic;
using SaveGuard.Core;
using Xunit;

namespace SaveGuard.Tests
{
    public class TabPlaceTests
    {
        // Measured in the game's Save and Load window.
        private static readonly Box Save = new Box(-595f, 754f, 432f, 120f);
        private static readonly Box Load = new Box(-267f, 778f, 416f, 96f);
        private static readonly Box Close = new Box(757.85f, 772f, 64f, 64f);

        [Fact]
        public void The_free_place_is_after_load_when_only_the_close_button_is_beside_it()
        {
            bool free = TabPlace.TryNext(2, Save, Load, new[] { Close }, out Box next);

            Assert.True(free);
            Assert.Equal(61f, next.X);
            Assert.Equal(778f, next.Y);
            Assert.Equal(416f, next.Width);
            Assert.Equal(96f, next.Height);
        }

        [Fact]
        public void Three_tabs_or_one_tab_have_no_place()
        {
            Assert.False(TabPlace.TryNext(3, Save, Load, new[] { Close }, out _));
            Assert.False(TabPlace.TryNext(1, Save, Load, new[] { Close }, out _));
        }

        [Fact]
        public void An_object_on_the_place_takes_it()
        {
            var other = new Box(100f, 778f, 200f, 96f);

            Assert.False(TabPlace.TryNext(2, Save, Load, new[] { Close, other }, out _));
        }

        [Fact]
        public void Load_left_of_save_or_at_the_same_x_has_no_place()
        {
            var leftOfSave = new Box(-700f, 778f, 416f, 96f);
            var sameX = new Box(Save.X, 778f, 416f, 96f);

            Assert.False(TabPlace.TryNext(2, Save, leftOfSave, new[] { Close }, out _));
            Assert.False(TabPlace.TryNext(2, Save, sameX, new[] { Close }, out _));
        }

        [Fact]
        public void Boxes_that_only_touch_do_not_overlap()
        {
            var a = new Box(0f, 0f, 100f, 100f);
            var b = new Box(100f, 0f, 100f, 100f);

            Assert.False(a.Overlaps(b));
            Assert.False(b.Overlaps(a));
        }

        [Fact]
        public void An_object_that_only_touches_the_place_does_not_block_it()
        {
            // The place is 416 wide and centred on 61: its right edge is at 269. This object starts at 269.
            var touching = new Box(369f, 778f, 200f, 96f);

            Assert.True(TabPlace.TryNext(2, Save, Load, new[] { touching }, out _));
        }
    }
}
