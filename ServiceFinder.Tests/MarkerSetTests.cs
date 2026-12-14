using System.Collections.Generic;
using System.Linq;
using ServiceFinder.src.Core.Analysis;
using ServiceFinder.src.Core.Coverage;
using ServiceFinder.src.Core.Domain;
using Xunit;

namespace ServiceFinder.Tests
{
    /// <summary>F6 shows every marker: the panel's filters must not change the markers.</summary>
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
            var panel = new ViewFilter(Category.Education, new[] { ServiceKind.Elementary }, BuildingFilter.All);
            Assert.Equal(1, panel.Buildings(city).Count);
            Assert.Equal(city.Count, city.Count(b => MarkerSet.Unfiltered.PassesBuilding(b)));
        }
    }
}
