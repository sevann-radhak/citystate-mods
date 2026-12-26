using System.Collections.Generic;
using System.IO;
using System.Linq;
using CityAdvisor.src.Core.Domain;
using Xunit;

namespace CityAdvisor.Tests
{
    /// <summary>2.0.0: every service and category has its own icon file, and every file is in the mod's Icons folder.</summary>
    public class IconNamesTests
    {
        private static string IconsDir()
        {
            string dir = System.AppContext.BaseDirectory;
            while (dir != null && !Directory.Exists(Path.Combine(dir, "src", "CityAdvisor", "Icons")))
            {
                dir = Path.GetDirectoryName(dir);
            }
            return Path.Combine(dir, "src", "CityAdvisor", "Icons");
        }

        [Fact]
        public void EveryServiceKindHasAName()
        {
            foreach (ServiceKind kind in System.Enum.GetValues(typeof(ServiceKind)))
            {
                string name = IconNames.For(ServiceKinds.CategoryOf(kind), kind);
                Assert.False(string.IsNullOrEmpty(name), "No icon for " + kind);
                Assert.EndsWith(".png", name);
            }
        }

        [Fact]
        public void EveryCategoryHasAName()
        {
            foreach (Category category in System.Enum.GetValues(typeof(Category)))
            {
                string name = IconNames.For(category, ServiceKind.None);
                Assert.False(string.IsNullOrEmpty(name), "No icon for " + category);
                Assert.EndsWith(".png", name);
            }
        }

        [Fact]
        public void EveryNameIsAFileInTheIconsFolder()
        {
            string dir = IconsDir();
            var names = new List<string> { IconNames.Ambulance };
            foreach (ServiceKind kind in System.Enum.GetValues(typeof(ServiceKind)))
            {
                names.Add(IconNames.For(ServiceKinds.CategoryOf(kind), kind));
            }
            foreach (Category category in System.Enum.GetValues(typeof(Category)))
            {
                names.Add(IconNames.For(category, ServiceKind.None));
                string reserve = IconNames.Fallback(category);
                if (reserve != null)
                {
                    names.Add(reserve);
                }
            }

            foreach (string name in names.Distinct())
            {
                Assert.True(File.Exists(Path.Combine(dir, name)), "Missing icon file: " + name);
            }
        }

        [Fact]
        public void TheThreeSchoolsHaveDifferentIcons()
        {
            string primary = IconNames.For(Category.Education, ServiceKind.Elementary);
            string secondary = IconNames.For(Category.Education, ServiceKind.HighSchool);
            string university = IconNames.For(Category.Education, ServiceKind.University);

            Assert.NotEqual(primary, secondary);
            Assert.NotEqual(secondary, university);
            Assert.NotEqual(primary, university);
        }

        [Theory]
        [InlineData(ServiceKind.Elementary, "primary.png")]
        [InlineData(ServiceKind.HighSchool, "secondary.png")]
        [InlineData(ServiceKind.University, "university.png")]
        [InlineData(ServiceKind.Police, "police.png")]
        [InlineData(ServiceKind.Fire, "fire.png")]
        [InlineData(ServiceKind.Prison, "prison.png")]
        [InlineData(ServiceKind.Landfill, "landfill.png")]
        [InlineData(ServiceKind.Recycling, "recycling.png")]
        public void EachKindHasItsOwnFile(ServiceKind kind, string expected)
        {
            Assert.Equal(expected, IconNames.For(ServiceKinds.CategoryOf(kind), kind));
        }

        [Theory]
        [InlineData(Category.Education, "secondary.png")]
        [InlineData(Category.Health, "hospital.png")]
        [InlineData(Category.Security, "police.png")]
        [InlineData(Category.Energy, "power.png")]
        [InlineData(Category.Water, "water.png")]
        [InlineData(Category.Waste, "recycling.png")]
        [InlineData(Category.Nature, "park.png")]
        [InlineData(Category.Transport, "bus.png")]
        public void EachCategoryWithoutAKindHasItsFile(Category category, string expected)
        {
            Assert.Equal(expected, IconNames.For(category, ServiceKind.None));
        }

        [Fact]
        public void TheReserveFilesAreTheOldOnesOnly()
        {
            Assert.Equal("education.png", IconNames.Fallback(Category.Education));
            Assert.Equal("health.png", IconNames.Fallback(Category.Health));
            Assert.Equal("security.png", IconNames.Fallback(Category.Security));
            Assert.Null(IconNames.Fallback(Category.Energy));
            Assert.Null(IconNames.Fallback(Category.Transport));
        }

        [Fact]
        public void TheAmbulanceHasItsOwnFile()
        {
            Assert.Equal("ambulance.png", IconNames.Ambulance);
        }
    }
}
