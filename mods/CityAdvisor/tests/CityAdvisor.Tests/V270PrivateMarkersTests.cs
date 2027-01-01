using System.Collections.Generic;
using System.Linq;
using CityAdvisor.src.Core.Analysis;
using CityAdvisor.src.Core.Domain;
using Xunit;

namespace CityAdvisor.Tests
{
    // 2.7.0 I2: which private schools show a map icon.
    public class V270PrivateMarkersTests
    {
        private static PrivateSchool School(int lot, ServiceKind kind, bool built, float pupils) =>
            new PrivateSchool(lot, kind, "S" + lot, built, pupils, 10f, PrivateSchoolMode.Taxed, 1f, 0f, 0, 0f, 0f, 0f);

        private static List<PrivateSchool> Sample() => new List<PrivateSchool>
        {
            School(1, ServiceKind.Elementary, true, 30f),
            School(2, ServiceKind.HighSchool, false, 50f),
            School(3, ServiceKind.Elementary, false, 20f),
        };

        private static ViewFilter View(IEnumerable<Category> cats, IEnumerable<ServiceKind> kinds, BuildingFilter status) =>
            new ViewFilter(cats, kinds, status);

        [Fact]
        public void AllFiltersShowEverySchoolBuiltFirst()
        {
            var got = PrivateMarkers.Visible(Sample(), View(null, null, BuildingFilter.All));
            Assert.Equal(new[] { 1, 2, 3 }, got.Select(s => s.LotIndex).ToArray());
        }

        [Fact]
        public void AnyStatusFilterHidesAll()
        {
            Assert.Empty(PrivateMarkers.Visible(Sample(), View(null, null, BuildingFilter.Problems)));
            Assert.Empty(PrivateMarkers.Visible(Sample(), View(null, null, BuildingFilter.Full)));
            Assert.Empty(PrivateMarkers.Visible(Sample(), View(null, null, BuildingFilter.Closed)));
        }

        [Fact]
        public void OtherCategoriesHideAll()
        {
            Assert.Empty(PrivateMarkers.Visible(Sample(), View(new[] { Category.Health }, null, BuildingFilter.All)));
        }

        [Fact]
        public void EducationShowsAll()
        {
            var got = PrivateMarkers.Visible(Sample(), View(new[] { Category.Education }, null, BuildingFilter.All));
            Assert.Equal(3, got.Count);
        }

        [Fact]
        public void SubTypeKeepsOnlyThatKind()
        {
            var got = PrivateMarkers.Visible(Sample(), View(new[] { Category.Education }, new[] { ServiceKind.Elementary }, BuildingFilter.All));
            Assert.Equal(new[] { 1, 3 }, got.Select(s => s.LotIndex).ToArray());
        }

        [Fact]
        public void NullOrEmptyListGivesNothing()
        {
            Assert.Empty(PrivateMarkers.Visible(null, View(null, null, BuildingFilter.All)));
            Assert.Empty(PrivateMarkers.Visible(new List<PrivateSchool>(), View(null, null, BuildingFilter.All)));
        }

        [Fact]
        public void AtMostMaxIcons()
        {
            var many = Enumerable.Range(0, PrivateMarkers.Max + 50).Select(i => School(i, ServiceKind.Elementary, true, i)).ToList();
            Assert.Equal(PrivateMarkers.Max, PrivateMarkers.Visible(many, View(null, null, BuildingFilter.All)).Count);
        }
    }
}
