using FireDepartment.Core;
using Xunit;

namespace FireDepartment.Tests
{
    public class LightColorsTests
    {
        private static object Entry(string json) => Json.Parse(json);

        [Fact]
        public void Missing_entry_gives_the_default_colours()
        {
            LightColors.Read(null, out double[] first, out double[] second);
            Assert.Equal(LightColors.DefaultFirst, first);
            Assert.Equal(LightColors.DefaultSecond, second);
            Assert.Equal(new[] { 1.0, 0.08, 0.05 }, first);
            Assert.Equal(new[] { 1.0, 0.97, 0.92 }, second);
        }

        [Fact]
        public void Right_entry_gives_its_two_colours()
        {
            LightColors.Read(Entry("[[0, 0, 1], [1, 0.5, 0]]"), out double[] first, out double[] second);
            Assert.Equal(new[] { 0.0, 0.0, 1.0 }, first);
            Assert.Equal(new[] { 1.0, 0.5, 0.0 }, second);
        }

        [Theory]
        [InlineData("[[1, 0, 0]]")]                       // one colour
        [InlineData("[[1, 0, 0], [1, 1]]")]               // a colour of two numbers
        [InlineData("[[1, 0, 0], [1, 1, 1, 1]]")]         // a colour of four numbers
        [InlineData("[[1, 0, 0], 5]")]                    // not a colour
        [InlineData("[[1, 0, 0], [1, 1.5, 0]]")]          // above 1
        [InlineData("[[1, 0, 0], [1, -0.1, 0]]")]         // below 0
        [InlineData("[[1, 0, 0], [1, \"x\", 0]]")]        // not a number
        [InlineData("\"red\"")]                           // not a list
        [InlineData("{\"a\": 1}")]                        // not a list
        public void Wrong_entry_gives_the_default_colours(string json)
        {
            LightColors.Read(Entry(json), out double[] first, out double[] second);
            Assert.Equal(LightColors.DefaultFirst, first);
            Assert.Equal(LightColors.DefaultSecond, second);
        }
    }
}
