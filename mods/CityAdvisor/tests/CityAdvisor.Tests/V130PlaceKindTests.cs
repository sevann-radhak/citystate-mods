using CityAdvisor.src.Core.Advising;
using CityAdvisor.src.Core.Domain;
using CityAdvisor.src.Core.Localization;
using System.Linq;
using Xunit;

namespace CityAdvisor.Tests
{
    /// <summary>1.3.0: the marker and the map button say "home" only for homes.</summary>
    public class V130PlaceKindTests
    {
        private static Advice Card(params PlaceKind[] kinds) => new Advice
        {
            Places = kinds.Select((_, i) => new MapTarget(i, 2f, 3f)).ToList(),
            PlaceKinds = kinds,
        };

        [Theory]
        [InlineData(PlaceKind.Home, TextKeys.MapAffectedHome)]
        [InlineData(PlaceKind.Shop, TextKeys.MapAffectedShop)]
        [InlineData(PlaceKind.Office, TextKeys.MapAffectedOffice)]
        [InlineData(PlaceKind.Industry, TextKeys.MapAffectedIndustry)]
        [InlineData(PlaceKind.Street, TextKeys.MapAffectedStreet)]
        [InlineData(PlaceKind.Stop, TextKeys.MapAffectedStop)]
        [InlineData(PlaceKind.Junction, TextKeys.MapAffectedJunction)]
        [InlineData(PlaceKind.Building, TextKeys.MapAffectedBuilding)]
        public void TheMarkerNamesTheKindOfThePlace(PlaceKind kind, string key)
        {
            Assert.Equal(key, PlaceNames.MarkerKey(kind));
        }

        [Fact]
        public void APlaceWithoutAKindIsABuilding()
        {
            Assert.Equal(TextKeys.MapAffectedBuilding, PlaceNames.MarkerKey(new Advice { Places = new[] { new MapTarget(1f, 2f, 3f) } }.KindOfPlace(0)));
        }

        [Fact]
        public void TheButtonSaysHomesOnlyWhenEveryPlaceIsAHome()
        {
            Assert.Equal(TextKeys.ActionGoHome, PlaceNames.ButtonKey(Card(PlaceKind.Home)));
            Assert.Equal(TextKeys.ActionGoBuilding, PlaceNames.ButtonKey(Card(PlaceKind.Shop)));
            Assert.Equal(TextKeys.ActionShowHomes, PlaceNames.ButtonKey(Card(PlaceKind.Home, PlaceKind.Home)));
            Assert.Equal(TextKeys.ActionShowBuildings, PlaceNames.ButtonKey(Card(PlaceKind.Home, PlaceKind.Office)));
        }

        [Fact]
        public void TheTooltipSaysHomesOnlyForHomes()
        {
            Assert.Equal(TextKeys.ActionShowHomesTooltip, PlaceNames.TooltipKey(Card(PlaceKind.Home)));
            Assert.Equal(TextKeys.ActionShowPlacesTooltip, PlaceNames.TooltipKey(Card(PlaceKind.Industry)));
            Assert.Equal(TextKeys.ActionShowPlacesTooltip,
                PlaceNames.TooltipKey(Card(PlaceKind.Street) with { MapAction = CardMapAction.Streets }));
        }
    }
}
