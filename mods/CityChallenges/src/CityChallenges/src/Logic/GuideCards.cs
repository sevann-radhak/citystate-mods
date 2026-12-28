using CityChallenges.Core;

namespace CityChallenges.Logic
{
    /// <summary>
    /// The welcome guide: its four cards, in order. The text of each card is a key of the text file, and each card has a picture.
    /// The guide is read in about 30 seconds at most: a word count test checks the English texts.
    /// </summary>
    public static class GuideCards
    {
        /// <summary>The text keys of the cards, first card first.</summary>
        public static readonly string[] Keys =
        {
            TextKeys.Guide1,
            TextKeys.Guide2,
            TextKeys.Guide3,
            TextKeys.Guide4
        };

        /// <summary>The picture file of each card, in the same order (Images folder of the mod).</summary>
        public static readonly string[] Pictures = { "guide1.jpg", "guide2.jpg", "guide3.jpg", "guide4.jpg" };

        /// <summary>The picture file of a card: the file at the card's index, or null when the list is empty or too short.</summary>
        public static string PictureOf(string[] files, int card)
        {
            if (files == null || card < 0 || card >= files.Length) return null;
            return files[card];
        }

        /// <summary>The number of cards. Four in 1.5.</summary>
        public static int Count
        {
            get { return Keys.Length; }
        }

        /// <summary>The button text of a card: "Next" on every card but the last, "Close" on the last one.</summary>
        public static string ButtonKey(int index)
        {
            return index >= Count - 1 ? TextKeys.GuideClose : TextKeys.GuideNext;
        }
    }
}
