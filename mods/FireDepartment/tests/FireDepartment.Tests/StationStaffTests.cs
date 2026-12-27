using FireDepartment.Core;
using Xunit;

namespace FireDepartment.Tests
{
    public class StationStaffTests
    {
        [Theory]
        [InlineData(true, true, true, 0, 50, true)]    // under construction
        [InlineData(true, true, false, 50, 50, true)]  // finished this month
        [InlineData(true, true, false, 48, 50, true)]  // finished two months ago
        [InlineData(true, true, false, 47, 50, false)] // three months: no longer new
        [InlineData(false, true, true, 0, 50, false)]  // switched off
        [InlineData(true, false, true, 0, 50, false)]  // no money
        public void GettingReady(bool switchedOn, bool funded, bool building, int builtMonth, int month, bool expected)
            => Assert.Equal(expected, FireSchedule.GettingReady(switchedOn, funded, building, builtMonth, month));
    }
}
