namespace CityAdvisor.src.Core.Transit
{
    /// <summary>2.3.0 §4.1: the kind of guide a card starts: connect lanes, move a stop by hand, or a detour.</summary>
    public enum GuideKind { Lanes, Drag, Detour }

    /// <summary>What the guide needs from the card. It is kept when the tool opens: a later scan does not change it.</summary>
    public sealed record GuideInfo(GuideKind Kind, int LineId, int LineNumber, int TargetRoad);

    /// <summary>The step of the guide to show.</summary>
    public enum GuideText { Fix, Lanes, ToStop, Drag, Done }

    /// <summary>2.3.0 §4.1: the step of the guide, from what the game shows and what the line has now.</summary>
    public static class BusGuide
    {
        /// <summary>The step to show. routeChanged: the line has a new route since the lanes were connected (or since the start).</summary>
        public static GuideText Step(GuideKind kind, bool laneEditorOn, bool busListOn, bool connected, bool routeChanged, bool routeUsesTarget)
        {
            if (kind == GuideKind.Detour)
            {
                return routeChanged && routeUsesTarget ? GuideText.Done : GuideText.Fix;
            }
            if (kind == GuideKind.Lanes && !connected)
            {
                return laneEditorOn ? GuideText.Lanes : GuideText.Fix;
            }
            if (routeChanged)
            {
                return GuideText.Done;
            }
            return busListOn ? GuideText.Drag : GuideText.ToStop;
        }

        /// <summary>
        /// True when the line has a new route. The game puts a new list each time a stop moves, also when the streets stay the same, so
        /// the lists are compared by reference. A route that cannot be read (null) is not a change: the guide never says "Done" for it.
        /// </summary>
        public static bool RouteChanged(object before, object now)
        {
            return before != null && now != null && !ReferenceEquals(before, now);
        }

        /// <summary>The arguments of a step text: {0} line, {1} the game's bus line list. The Fix step uses the arguments of its card.</summary>
        public static object[] ArgsOf(int lineNumber, string busList) => new object[] { lineNumber, busList };
    }
}
