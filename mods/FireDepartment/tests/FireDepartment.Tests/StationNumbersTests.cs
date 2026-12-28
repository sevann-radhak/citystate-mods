using FireDepartment.Core;
using Xunit;

namespace FireDepartment.Tests
{
    public class StationNumbersTests
    {
        [Fact]
        public void The_game_names_of_police_and_fire_are_right()
        {
            Assert.True(StationIds.NumbersAreRight("Police", "Fire", "Police", "Fire"));
            Assert.True(StationIds.NumbersAreRight("POL", "FIR", "POL", "FIR"));
        }

        [Theory]
        [InlineData("Fire", "Fire", "Police", "Fire")] // police service has another name
        [InlineData("Police", "Police", "Police", "Fire")] // fire service has another name
        [InlineData("Police", "Fire", "Fire", "Fire")] // police estate has another name
        [InlineData("Police", "Fire", "Police", "Police")] // fire estate has another name
        public void One_wrong_name_is_not_right(string service8, string service9, string estate11, string estate12)
        {
            Assert.False(StationIds.NumbersAreRight(service8, service9, estate11, estate12));
        }

        [Fact]
        public void A_null_name_is_not_right()
        {
            Assert.False(StationIds.NumbersAreRight(null, "Fire", "Police", "Fire"));
            Assert.False(StationIds.NumbersAreRight("Police", null, "Police", "Fire"));
            Assert.False(StationIds.NumbersAreRight("Police", "Fire", null, "Fire"));
            Assert.False(StationIds.NumbersAreRight("Police", "Fire", "Police", null));
        }

        [Fact]
        public void Another_case_is_not_right()
        {
            Assert.False(StationIds.NumbersAreRight("Police", "fire", "Police", "Fire"));
        }
    }
}
