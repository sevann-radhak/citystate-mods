using System.IO;
using CityChallenges.Core;
using UnityEngine;

namespace CityChallenges.UI
{
    /// <summary>The pictures of the mod: the medal button and the three medal pictures. Loaded at the scene start.</summary>
    internal static class Pictures
    {
        internal static Sprite Button { get; private set; }
        internal static Sprite Bronze { get; private set; }
        internal static Sprite Silver { get; private set; }
        internal static Sprite Gold { get; private set; }

        /// <summary>
        /// Reads the pictures from the mod's Images folder. A picture that is loaded already is not read again.
        /// A missing file gives no picture, not an error.
        /// </summary>
        internal static void Load(string modFolder)
        {
            string images = Path.Combine(modFolder, "Images");
            if (Button == null) Button = SGModAPI.LoadSprite(Path.Combine(images, "medal.png"));
            if (Bronze == null) Bronze = SGModAPI.LoadSprite(Path.Combine(images, "medal_bronze.png"));
            if (Silver == null) Silver = SGModAPI.LoadSprite(Path.Combine(images, "medal_silver.png"));
            if (Gold == null) Gold = SGModAPI.LoadSprite(Path.Combine(images, "medal_gold.png"));
        }

        /// <summary>The picture of a medal level. Bronze for None.</summary>
        internal static Sprite For(MedalLevel level)
        {
            switch (level)
            {
                case MedalLevel.Gold: return Gold;
                case MedalLevel.Silver: return Silver;
                default: return Bronze;
            }
        }
    }
}
