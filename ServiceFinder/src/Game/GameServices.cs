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
            if (Metropolis_Camera._ != null)
            {
                Metropolis_Camera._.MoveCameraTo(position, keepZoom: true);
            }

            LotUnit lot = LotAt(building.LotIndex);
            if (Census._ != null && lot != null)
            {
                Census._.ShowLotData(lot);
            }
        }

        /// <summary>The game icon of a category. Parks use the mod's own tree icon.</summary>
        public static Sprite IconFor(Category category)
        {
            MainInterface ui = MainInterface._;
            return category switch
            {
                Category.Education => ui != null ? ui.educationIcon : null,
                Category.Health => ui != null ? ui.healthIcon : null,
                Category.Security => ui != null ? ui.securityIcon : null,
                Category.Energy => ui != null ? ui.powerIcon : null,
                Category.Water => ui != null ? ui.waterIcon : null,
                Category.Waste => ui != null ? ui.wasteIcon : null,
                Category.Parks => UiSprites.Tree,
                Category.Transport => Census._ != null ? Census._.spriteBus : null,
                _ => null,
            };
        }
    }
}
