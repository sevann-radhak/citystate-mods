using System.IO;
using UnityEngine;

namespace FireDepartment.UI
{
    /// <summary>Images of the mod. A sprite is not part of a scene, so the next city uses the same one.</summary>
    internal static class Sprites
    {
        internal static Sprite Fire { get; private set; }

        /// <summary>The button of the fire safety map in the maps menu, and the same button while the map is open.</summary>
        internal static Sprite Map { get; private set; }

        internal static Sprite MapOpen { get; private set; }

        internal static void Load(string modFolder)
        {
            if (Fire == null) Fire = SGModAPI.LoadSprite(Path.Combine(modFolder, "Images", "fire.png"));
            if (Map == null) Map = SGModAPI.LoadSprite(Path.Combine(modFolder, "Images", "map.png"));
            if (MapOpen == null) MapOpen = SGModAPI.LoadSprite(Path.Combine(modFolder, "Images", "map-open.png"));
        }
    }
}
