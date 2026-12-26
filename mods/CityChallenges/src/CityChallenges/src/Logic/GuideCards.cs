using CityChallenges.Core;

namespace CityChallenges.Logic
{
    /// <summary>
    /// The welcome guide: its three cards, in order. The text of each card is a key of the text file.
    /// The guide is read in about 30 seconds at most: a word count test checks the English texts.
    /// </summary>
    public static class GuideCards
    {
        /// <summary>The text keys of the cards, first card first.</summary>
        public static readonly string[] Keys =
        {
            TextKeys.Guide1,
            TextKeys.Guide2,
            TextKeys.Guide3
        };

        /// <summary>The number of cards. Always three in 1.0.</summary>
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
