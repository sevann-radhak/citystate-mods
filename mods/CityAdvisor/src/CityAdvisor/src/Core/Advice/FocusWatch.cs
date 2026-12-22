namespace CityAdvisor.src.Core.Advising
{
    /// <summary>What the focus of a card shows, judged on each scan (1.6.0 §1.4).</summary>
    public enum FocusState
    {
        /// <summary>The card is still there: the focus is live.</summary>
        Live,

        /// <summary>The card is gone while its line settles after an edit: the focus keeps its last marks and says it is reading the line.</summary>
        Reading,

        /// <summary>The card is gone and its line has more bus lane now: the focus closes with the "Done" notice.</summary>
        Done,

        /// <summary>The card is gone for another reason: the focus closes with the "no longer needed" notice.</summary>
        Gone,
    }

    /// <summary>The rule of the focus when its card is not on the list any more (1.6.0 §1.4). Pure: no game reads.</summary>
    public static class FocusWatch
    {
        /// <summary>Metres of bus lane that count as a change for "Done". Below it the line did not get a bus lane.</summary>
        public const double DoneMeters = 1.0;

        /// <summary>
        /// Args: <paramref name="cardPresent"/> the card is on the list; <paramref name="lineSettling"/> its line is not settled yet;
        /// <paramref name="busLaneBefore"/> and <paramref name="busLaneNow"/> the metres of bus lane of the line when the focus
        /// started and now.
        /// </summary>
        public static FocusState Decide(bool cardPresent, bool lineSettling, double busLaneBefore, double busLaneNow)
        {
            if (cardPresent)
            {
                return FocusState.Live;
            }

            if (lineSettling)
            {
                return FocusState.Reading;
            }

            return busLaneNow > busLaneBefore + DoneMeters ? FocusState.Done : FocusState.Gone;
        }
    }
}
