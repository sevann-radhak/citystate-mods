using System.Collections.Generic;
using CityAdvisor.src.Core.Domain;
using CityAdvisor.src.Core.Robustness;
using Xunit;

namespace CityAdvisor.Tests
{
    /// <summary>Design 2.4 (service types of other mods) and 2.5 (keys that clash with other mods' keys). Pure.</summary>
    public class ServiceAndKeyTests
    {
        [Theory]
        [InlineData(1)]
        [InlineData(2)]
        [InlineData(3)]
        [InlineData(6)]
        [InlineData(8)]
        [InlineData(16)]
        public void KnownGameServicesAreNotOtherMods(int type)
        {
            Assert.True(ServiceRules.IsKnown(type));
            Assert.False(ServiceRules.IsOtherMod(type));
        }

        [Theory]
        [InlineData(4)]
        [InlineData(5)]
        [InlineData(7)]
        [InlineData(17)]
        [InlineData(63)]
        public void HolesOfTheEnumAreOtherMods(int type)
        {
            Assert.False(ServiceRules.IsKnown(type));
            Assert.True(ServiceRules.IsOtherMod(type));
        }

        [Fact]
        public void NoneKeepsTheClassFallbackSoItIsNotOtherMods()
        {
            Assert.False(ServiceRules.IsOtherMod(0));
        }

        [Fact]
        public void ClashNamesTheOtherModOnly()
        {
            var keys = new List<(string Owner, int Key, bool Self)>
            {
                ("City Advisor", 120, true),
                ("Budget Assistant", 120, false),
                ("Other", 99, false),
            };

            IReadOnlyList<string> owners = KeyClash.OwnersOf(120, keys);

            Assert.Equal(new[] { "Budget Assistant" }, owners);
        }

        [Fact]
        public void OwnKeysNeverClash()
        {
            var keys = new List<(string Owner, int Key, bool Self)> { ("City Advisor", 120, true) };

            Assert.Empty(KeyClash.OwnersOf(120, keys));
        }

        [Fact]
        public void NoClashMeansNoLine()
        {
            Assert.Empty(KeyClash.OwnersOf(120, new List<(string Owner, int Key, bool Self)> { ("Other", 99, false) }));
            Assert.Empty(KeyClash.OwnersOf(120, null));
        }

        [Fact]
        public void TheSameOtherModCountsOnce()
        {
            var keys = new List<(string Owner, int Key, bool Self)>
            {
                ("<b>Metropolis Minimap</b>", 120, false),
                ("Metropolis Minimap", 120, false),
            };

            Assert.Equal(new[] { "Metropolis Minimap" }, KeyClash.OwnersOf(120, keys));
        }
    }
}
