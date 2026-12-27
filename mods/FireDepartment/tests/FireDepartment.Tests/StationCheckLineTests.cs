using FireDepartment.Core;
using Xunit;

namespace FireDepartment.Tests
{
    public class StationCheckLineTests
    {
        [Fact]
        public void Repaired()
            => Assert.Equal("Fire station without a model after the load: lot 7, style a/fire-0, floors 2. Repaired.",
                StationCheckLine.Of(7, "a/fire-0", 2, true, null));

        [Fact]
        public void Not_repaired_with_the_reason()
            => Assert.Equal("Fire station without a model after the load: lot 7, style (none), floors 2. Not repaired. X: y",
                StationCheckLine.Of(7, "", 2, false, "X: y"));
    }
}
