namespace CityAdvisor.src.Core.Analysis
{
    /// <summary>
    /// 1.6.0 §1.9.3: which notice the problems list shows while the game is still warming up or still measuring the traffic.
    /// Pure: the game's flags go in, the rows come out. The flags come from World.cityWarmingUp and the congestion passes.
    /// </summary>
    public static class ProblemsNotice
    {
        /// <summary>
        /// Warming up (the game has not finished its first passes): the reading row, with or without cards, and never "no problems".
        /// Else, when the traffic is still unmeasured and a bus line exists: the traffic row, also with cards, so that "no problems"
        /// never hides that the bus advice is missing. Else nothing is noticed; with no cards, the list says "no problems".
        /// </summary>
        public static ProblemsNoticeRows Of(bool warmingUp, bool trafficSettling, int cards)
        {
            if (warmingUp)
            {
                return new ProblemsNoticeRows(Reading: true, Traffic: false, NoProblems: false);
            }
            return new ProblemsNoticeRows(Reading: false, Traffic: trafficSettling, NoProblems: !trafficSettling && cards <= 0);
        }
    }

    /// <summary>The rows the problems list adds. <see cref="NoProblems"/> is the "no problems" row, shown only when nothing else is.</summary>
    public sealed record ProblemsNoticeRows(bool Reading, bool Traffic, bool NoProblems);
}
