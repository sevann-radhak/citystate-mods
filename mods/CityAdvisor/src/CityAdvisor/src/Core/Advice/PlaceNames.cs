using CityAdvisor.src.Core.Domain;
using CityAdvisor.src.Core.Localization;
using System.Linq;

namespace CityAdvisor.src.Core.Advising
{
    /// <summary>The words for the places of a card: "home" only when they are homes. Keys only, no text.</summary>
    public static class PlaceNames
    {
        /// <summary>The label of the marker of a single place ("Affected home", "Affected shop"...).</summary>
        public static string MarkerKey(PlaceKind kind)
        {
            return kind switch
            {
                PlaceKind.Home => TextKeys.MapAffectedHome,
                PlaceKind.Shop => TextKeys.MapAffectedShop,
                PlaceKind.Office => TextKeys.MapAffectedOffice,
                PlaceKind.Industry => TextKeys.MapAffectedIndustry,
                PlaceKind.Street => TextKeys.MapAffectedStreet,
                PlaceKind.Stop => TextKeys.MapAffectedStop,
                PlaceKind.Junction => TextKeys.MapAffectedJunction,
                _ => TextKeys.MapAffectedBuilding,
            };
        }

        /// <summary>The map button: "Go to the home" or "Show homes (N)" when every place is a home, else the same with buildings.</summary>
        public static string ButtonKey(Advice card)
        {
            bool homes = AllHomes(card);
            return card.Places.Count == 1
                ? (homes ? TextKeys.ActionGoHome : TextKeys.ActionGoBuilding)
                : (homes ? TextKeys.ActionShowHomes : TextKeys.ActionShowBuildings);
        }

        /// <summary>The tooltip of the map button: about homes only when every place is a home.</summary>
        public static string TooltipKey(Advice card)
        {
            return card.MapAction is CardMapAction.Homes or CardMapAction.HomesAndStops && AllHomes(card)
                ? TextKeys.ActionShowHomesTooltip
                : TextKeys.ActionShowPlacesTooltip;
        }

        private static bool AllHomes(Advice card) => card.Places.Count > 0 && card.Places.Select((_, i) => card.KindOfPlace(i)).All(k => k == PlaceKind.Home);
    }
}
