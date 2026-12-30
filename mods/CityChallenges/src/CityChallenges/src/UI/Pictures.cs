using System.Collections.Generic;
using System.IO;
using CityChallenges.Core;
using UnityEngine;

namespace CityChallenges.UI
{
    /// <summary>The pictures of the mod: the medal button and the three medal pictures. Loaded at the scene start.</summary>
    internal static class Pictures
    {
        private static readonly Dictionary<string, Sprite> wonders = new Dictionary<string, Sprite>();
        private static string folder;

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
            folder = images;
            if (Button == null) Button = SGModAPI.LoadSprite(Path.Combine(images, "medal.png"));
            if (Bronze == null) Bronze = SGModAPI.LoadSprite(Path.Combine(images, "medal_bronze.png"));
            if (Silver == null) Silver = SGModAPI.LoadSprite(Path.Combine(images, "medal_silver.png"));
            if (Gold == null) Gold = SGModAPI.LoadSprite(Path.Combine(images, "medal_gold.png"));
        }

        /// <summary>The picture of a wonder (Images/wonder_id.jpg). Null when there is no file. Read once for each id.</summary>
        internal static Sprite Wonder(string id)
        {
            Sprite picture;
            if (wonders.TryGetValue(id, out picture) && picture != null) return picture;
            if (folder == null) return null;

            string path = Path.Combine(folder, "wonder_" + id + ".jpg");
            if (!File.Exists(path)) return null;
            picture = SGModAPI.LoadSprite(path);
            wonders[id] = picture;
            return picture;
        }

        /// <summary>The unlock picture of a wonder (Images/unlock_id.jpg, 912 x 513). Null when there is no file. Not kept: the card destroys it.</summary>
        internal static Sprite Unlock(string id)
        {
            if (folder == null || string.IsNullOrEmpty(id)) return null;
            string path = Path.Combine(folder, "unlock_" + id + ".jpg");
            return File.Exists(path) ? SGModAPI.LoadSprite(path) : null;
        }

        /// <summary>True when the picture file of a guide card exists.</summary>
        internal static bool HasGuide(string file)
        {
            return folder != null && !string.IsNullOrEmpty(file) && File.Exists(Path.Combine(folder, file));
        }

        /// <summary>
        /// A picture of a guide card (Images/name). Null when there is no file. Not kept: the window destroys it when it closes.
        /// </summary>
        internal static Sprite Guide(string file)
        {
            if (folder == null || string.IsNullOrEmpty(file)) return null;
            string path = Path.Combine(folder, file);
            return File.Exists(path) ? SGModAPI.LoadSprite(path) : null;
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
