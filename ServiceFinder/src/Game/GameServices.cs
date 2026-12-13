using ServiceFinder.src.Core.Coverage;
using ServiceFinder.src.Core.Domain;
using ServiceFinder.src.UI;
using UnityEngine;

namespace ServiceFinder.src.Game
{
    /// <summary>Game actions and game icons used by the mod. Every access is null-checked.</summary>
    public static class GameServices
    {
        /// <summary>Finds the lot of a snapshot again by its index. Null when the index is no longer valid.</summary>
        public static LotUnit LotAt(int index)
        {
            LotUnit[] lots = LotManager.lots;
            return lots != null && index >= 0 && index < lots.Length ? lots[index] : null;
        }

        /// <summary>Moves the game camera to the building and opens the game's inspector.</summary>
        public static void GoTo(BuildingSnapshot building)
        {
            Vector3 position = new(building.X, building.Y, building.Z);
            Metropolis_Camera._?.MoveCameraTo(position, keepZoom: true);

            LotUnit lot = LotAt(building.LotIndex);
            if (Census._ != null && lot != null)
            {
                Census._.ShowLotData(lot);
            }
        }

        /// <summary>Moves the game camera to a point in the world, keeping the zoom.</summary>
        public static void MoveTo(float x, float y, float z)
        {
            Metropolis_Camera._?.MoveCameraTo(new Vector3(x, y, z), keepZoom: true);
        }

        /// <summary>The game's own name of a coverage service, e.g. "Elementary School". Falls back to the enum name.</summary>
        public static string NameOf(CoverageService service)
        {
            string fallback = service.ToString();
            ServiceType type = ServiceTypes.ToServiceType(service);
            if (Loc._ == null || EstateUtils.serviceTypeData == null || (int)type >= EstateUtils.serviceTypeData.Length)
            {
                return fallback;
            }

            string key = EstateUtils.serviceTypeData[(int)type].locKey;
            if (string.IsNullOrEmpty(key))
            {
                return fallback;
            }

            string text = Loc._.Text(key);
            return string.IsNullOrEmpty(text) || text == "'" + key + "'" ? fallback : text;
        }

        /// <summary>The game's own colour of a category. Null when the game data is not ready.</summary>
        public static Color? ColorOf(Category category)
        {
            EstateType? estate = EstateOf(category);
            if (!estate.HasValue || LotManager._ == null || LotManager._.estateData == null
                || (int)estate.Value >= LotManager._.estateData.Length)
            {
                return null;
            }

            Color color = EstateUtils.GetEstateColor(estate.Value);
            color.a = 1f;
            return color;
        }

        private static EstateType? EstateOf(Category category)
        {
            return category switch
            {
                Category.Education => EstateType.EDU,
                Category.Health => EstateType.HOS,
                Category.Security => EstateType.POL,
                Category.Energy => EstateType.POW,
                Category.Water => EstateType.WAT,
                Category.Waste => EstateType.WAS,
                Category.Parks => EstateType.LEI,
                Category.Transport => EstateType.TRA,
                _ => null,
            };
        }

        /// <summary>The game icon of a category. Parks use the mod's own tree icon.</summary>
        public static Sprite IconFor(Category category)
        {
            MainInterface ui = MainInterface._;
            return category switch
            {
                Category.Education => ui?.educationIcon,
                Category.Health => ui?.healthIcon,
                Category.Security => ui?.securityIcon,
                Category.Energy => ui?.powerIcon,
                Category.Water => ui?.waterIcon,
                Category.Waste => ui?.wasteIcon,
                Category.Parks => UiSprites.Tree,
                Category.Transport => Census._?.spriteBus,
                _ => null,
            };
        }
    }
}
