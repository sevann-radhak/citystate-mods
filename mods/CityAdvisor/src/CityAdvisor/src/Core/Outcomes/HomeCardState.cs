namespace CityAdvisor.src.Core.Outcomes
{
    /// <summary>What the home card shows beside the game's info panel (1.9.0 A).</summary>
    public enum HomeCardState
    {
        /// <summary>No card, no button.</summary>
        Hidden,
        /// <summary>Only the small button with the mod's icon, beside the game's panel. The card is not read.</summary>
        Folded,
        /// <summary>The full card.</summary>
        Open,
    }

    /// <summary>
    /// The decision of the home card (1.9.0 A). Pure code: the game and Unity do not touch it.
    /// Order of the rules: no home in the game's panel, then a home the player hid, then "Go" from a list (it wins over folded
    /// and over the option off), then the option off, then folded. The forced home ends at the first fold ("–").
    /// </summary>
    public static class HomeCardDecision
    {
        /// <param name="hasLot">The game's info panel shows a home.</param>
        /// <param name="lotHidden">The player hid the card of this home ("Ver su clase", or the close button of an earlier version).</param>
        /// <param name="forced">The home was opened with "Go" from a list: shown open, even with the option off.</param>
        /// <param name="enabled">The option "wealth card of a home" is on.</param>
        /// <param name="folded">The player folded the card (saved setting).</param>
        public static HomeCardState Decide(bool hasLot, bool lotHidden, bool forced, bool enabled, bool folded)
        {
            if (!hasLot || lotHidden)
            {
                return HomeCardState.Hidden;
            }
            if (forced)
            {
                return HomeCardState.Open;
            }
            if (!enabled)
            {
                return HomeCardState.Hidden;
            }
            return folded ? HomeCardState.Folded : HomeCardState.Open;
        }
    }
}
