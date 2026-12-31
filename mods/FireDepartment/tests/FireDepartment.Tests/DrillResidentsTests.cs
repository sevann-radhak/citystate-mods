using FireDepartment.Core;
using Xunit;

namespace FireDepartment.Tests
{
    public class DrillResidentsTests
    {
        [Fact]
        public void An_empty_building_has_no_people()
        {
            Assert.False(Drills.HasPeople(0, 0));
        }

        [Fact]
        public void A_building_with_residents_or_workers_has_people()
        {
            Assert.True(Drills.HasPeople(1, 0));
            Assert.True(Drills.HasPeople(0, 2));
            Assert.True(Drills.HasPeople(5, 7));
        }
    }
}
