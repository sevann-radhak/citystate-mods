using FireDepartment.Core;
using Xunit;

namespace FireDepartment.Tests
{
    public class ServiceMenuTests
    {
        [Fact]
        public void Buttons_on_the_same_place_overlap()
        {
            Assert.True(ServiceMenu.Overlaps(100f, 50f, 100f, 50f, 120f));
            Assert.True(ServiceMenu.Overlaps(100f, 50f, 130f, 50f, 120f));
        }

        [Fact]
        public void Buttons_one_step_apart_do_not_overlap()
        {
            Assert.False(ServiceMenu.Overlaps(100f, 50f, 220f, 50f, 120f));
            Assert.False(ServiceMenu.Overlaps(100f, 50f, 100f, 200f, 120f));
        }

        [Fact]
        public void Our_button_goes_one_step_after_the_last_one()
        {
            Assert.Equal(460f, ServiceMenu.FreePlaceRight(new[] { 100f, 340f, 220f }, 120f));
        }

        [Fact]
        public void With_no_other_button_the_place_is_zero()
        {
            Assert.Equal(0f, ServiceMenu.FreePlaceRight(new float[0], 120f));
        }

        [Fact]
        public void The_reason_is_due_only_for_another_source_without_our_button_once()
        {
            Assert.True(ServiceMenu.ReasonDue(true, false, false));
            Assert.False(ServiceMenu.ReasonDue(false, false, false)); // the game's own stations, or none
            Assert.False(ServiceMenu.ReasonDue(true, true, false));   // our button is there
            Assert.False(ServiceMenu.ReasonDue(true, false, true));   // already shown this session
        }
    }
}
