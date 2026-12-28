using System.Collections.Generic;
using System.Linq;
using FireDepartment.Core;
using Xunit;

namespace FireDepartment.Tests
{
    public class FireSignsTests
    {
        [Theory]
        [InlineData("Fireworks")]
        [InlineData("fireworksShow")]
        [InlineData("CoincidentPoints")]
        [InlineData("Forest")]
        [InlineData("")]
        public void Names_without_a_fire_word_are_not_found(string name)
        {
            Assert.Empty(FireSigns.Find(new[] { name }));
        }

        [Fact]
        public void Null_names_are_not_found()
        {
            Assert.Empty(FireSigns.Find(new string[] { null }));
        }

        [Theory]
        [InlineData("Fire")]
        [InlineData("FireManager")]
        [InlineData("Wildfire")]
        [InlineData("LotState.Burning")]
        [InlineData("Alert.Disaster")]
        [InlineData("IncidentLog")]
        [InlineData("BlazeFx")]
        [InlineData("FireworksFire")]
        public void Names_with_a_fire_word_are_found(string name)
        {
            Assert.Equal(new[] { name }, FireSigns.Find(new[] { name }));
        }

        [Fact]
        public void Each_name_is_found_once_and_sorted()
        {
            List<string> found = FireSigns.Find(new[] { "Wildfire", "Fire", "Fire", "Forest", "Burn", null, "" });
            Assert.Equal(new[] { "Burn", "Fire", "Wildfire" }, found);
        }

        [Fact]
        public void The_fire_words_are_found_without_regard_to_case()
        {
            Assert.Equal(new[] { "fIRE" }, FireSigns.Find(new[] { "fIRE" }));
        }

        [Fact]
        public void No_names_give_no_result()
        {
            Assert.Equal(new List<string>(), FireSigns.Find(Enumerable.Empty<string>()));
            Assert.Equal(new List<string>(), FireSigns.Find(null));
        }
    }
}
