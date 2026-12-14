namespace CityAdvisor.src.Core.Analysis
{
    /// <summary>
    /// Which help card is open. The mouse opens it after a short wait and it stays while the mouse is on the sign or on
    /// the card. A click on the sign keeps it open; the next click, anywhere, closes it. Pure logic.
    /// </summary>
    public sealed class HelpState
    {
        /// <summary>Seconds on the sign before the card opens, so it does not flash when the mouse only passes.</summary>
        public const float OpenDelay = 0.2f;

        /// <summary>Seconds the card stays after the mouse leaves: time to move from the sign to the card.</summary>
        public const float CloseDelay = 0.6f;

        private string hovered;      // Sign under the mouse, and since when
        private float hoveredSince;
        private float lastInside;    // Last time the mouse was on the open sign or its card
        private string dismissed;    // Closed with a click: does not open again until the mouse leaves the sign

        /// <summary>The open help. Null when none is open.</summary>
        public string Open { get; private set; }

        /// <summary>True when a click keeps the card open.</summary>
        public bool Pinned { get; private set; }

        /// <summary>One frame. <paramref name="over"/> is the sign under the mouse, or null.</summary>
        public void Update(string over, bool overCard, bool clicked, float now)
        {
            if (overCard && Open != null)
            {
                over = null;   // The card covers what is below it
            }
            if (over != hovered)
            {
                hovered = over;
                hoveredSince = now;
            }
            if (over != dismissed)
            {
                dismissed = null;
            }

            if (clicked)
            {
                if (over != null && !(Pinned && over == Open))
                {
                    Open = over;
                    Pinned = true;
                }
                else if (Open != null)
                {
                    Close();
                    dismissed = over;
                }
                return;
            }

            if (Pinned)
            {
                return;
            }
            if (over != null && over != Open && over != dismissed && now - hoveredSince >= OpenDelay)
            {
                Open = over;
            }
            if (Open == null)
            {
                return;
            }
            if (overCard || over == Open)
            {
                lastInside = now;
            }
            else if (now - lastInside >= CloseDelay)
            {
                Close();
            }
        }

        public void Close()
        {
            Open = null;
            Pinned = false;
        }
    }
}
