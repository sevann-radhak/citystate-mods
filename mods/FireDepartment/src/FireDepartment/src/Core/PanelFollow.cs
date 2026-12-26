namespace FireDepartment.Core
{
    /// <summary>
    /// The card of the fire safety map follows the building panel of the game: it shows the building that the panel shows. The mod
    /// then reads no mouse: however the game took the click, the card has the same building as the panel.
    /// </summary>
    internal sealed class PanelFollow
    {
        private object last; // the building that the panel showed at the call before; null: the panel was closed

        /// <summary>Call it each frame with the building of the game's panel, or null. True when that is a new building.</summary>
        internal bool Changed(object shown)
        {
            if (ReferenceEquals(shown, last)) return false;

            last = shown;
            return shown != null; // a closed panel keeps the card
        }
    }
}
