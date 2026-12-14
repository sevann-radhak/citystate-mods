using System.Collections.Generic;
using System.Linq;
using CityAdvisor.src.Core.Analysis;
using CityAdvisor.src.Core.Coverage;
using CityAdvisor.src.Core.Domain;
using Xunit;

namespace CityAdvisor.Tests
{
    /// <summary>F6 shows every marker, unless the player keeps the panel's filter.</summary>
    public class MarkerSetTests
    {
        private static BuildingReport Report(Category category, ServiceKind kind, int lot)
        {
            var snap = new BuildingSnapshot { LotIndex = lot, Category = category, Kind = kind, IsBuilt = true, IsOpen = true };
            return new BuildingReport(snap, lot, Diagnosis.Ok, 0.5f);
        }

        private static List<BuildingReport> City()
        {
            return new List<BuildingReport>
            {
                Report(Category.Education, ServiceKind.Elementary, 1),
                Report(Category.Education, ServiceKind.HighSchool, 2),
                Report(Category.Education, ServiceKind.University, 3),
                Report(Category.Security, ServiceKind.Police, 4),
                Report(Category.Waste, ServiceKind.Landfill, 5),
                Report(Category.Health, ServiceKind.None, 6),
            };
        }

        [Fact]
        public void MarkersShowEveryBuildingWhateverThePanelFilterIs()
        {
            List<BuildingReport> city = City();
            Assert.Equal(city.Count, city.Count(b => MarkerSet.Unfiltered.PassesBuilding(b)));
        }

        [Fact]
        public void PanelFilterStillNarrowsTheListButNotTheMarkers()
        {
            List<BuildingReport> city = City();
            var panel = new ViewFilter(new[] { Category.Education }, new[] { ServiceKind.Elementary }, BuildingFilter.All);
            Assert.Equal(1, panel.Buildings(city).Count);
            Assert.Equal(city.Count, city.Count(b => MarkerSet.Unfiltered.PassesBuilding(b)));
        }

        [Fact]
        public void TheKeptCategoriesComeBackFromTheSettings()
        {
            var saved = new[] { (int)Category.Security, (int)Category.Health };

            Assert.Equal(new[] { Category.Security, Category.Health }, MarkerSet.KeptCategories(true, saved));
            Assert.Empty(MarkerSet.KeptCategories(false, saved));            // Cleared
            Assert.Empty(MarkerSet.KeptCategories(true, new int[0]));
            Assert.Empty(MarkerSet.KeptCategories(true, null));
            Assert.Equal(new[] { Category.Health }, MarkerSet.KeptCategories(true, new[] { 99, (int)Category.Health, (int)Category.Health }));
        }

        [Theory]
        [InlineData(false, false, 6)]   // Panel closed: every building
        [InlineData(true, false, 1)]    // Panel on screen: its filter
        [InlineData(false, true, 1)]    // Panel closed with a kept filter
        [InlineData(true, true, 1)]
        public void AKeptFilterAppliesWithThePanelClosed(bool panelVisible, bool kept, int expected)
        {
            var panel = new ViewFilter(new[] { Category.Education }, new[] { ServiceKind.Elementary }, BuildingFilter.All);

            Assert.Equal(expected, MarkerSet.For(panel, panelVisible, kept).Buildings(City()).Count);
        }
    }
}
