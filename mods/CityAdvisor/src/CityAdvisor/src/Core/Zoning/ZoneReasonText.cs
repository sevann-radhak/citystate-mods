using System;
using System.Collections.Generic;

namespace CityAdvisor.src.Core.Zoning
{
    /// <summary>One line of a place's reasons: the text key, its numbers, and whether it is a reason against (2.6.0 C).</summary>
    public sealed record ZoneReasonLine(string Key, object[] Args, bool Against);

    /// <summary>
    /// The text of the reasons of a place (2.6.0 C). Pure: it picks the key and rounds the numbers. The UI formats the text, in the
    /// game's language. A reason that is neutral or not read gives no line.
    /// </summary>
    public static class ZoneReasonText
    {
        /// <summary>The line of one reason, or null when it is not shown (neutral, not read, or a vote the key has no text for).</summary>
        public static ZoneReasonLine Of(ZoneReason r)
        {
            if (r == null || (r.Vote != ZoneVote.For && r.Vote != ZoneVote.Against))
            {
                return null;
            }
            bool against = r.Vote == ZoneVote.Against;
            switch (r.Kind)
            {
                case ZoneFactKind.Land:
                    return against ? null : Line(LotCheckKeys.ReasonLand, false, Whole(r.Value));
                case ZoneFactKind.Commute:
                    return Pair(against, LotCheckKeys.ReasonCommuteFor, LotCheckKeys.ReasonCommuteAgainst, Whole(r.Value / 60f));
                case ZoneFactKind.AirAndCalm:
                    return Pair(against, LotCheckKeys.ReasonAirFor, LotCheckKeys.ReasonAirAgainst, Whole(r.Value));
                case ZoneFactKind.Security:
                    return Pair(against, LotCheckKeys.ReasonSecurityFor, LotCheckKeys.ReasonSecurityAgainst, Whole(r.Value));
                case ZoneFactKind.Nature:
                    return Pair(against, LotCheckKeys.ReasonNatureFor, LotCheckKeys.ReasonNatureAgainst, Whole(r.Value));
                case ZoneFactKind.SchoolAndHospital:
                    if (!against)
                    {
                        return Line(LotCheckKeys.ReasonServicesFor, false);
                    }
                    // The missing service is a text of its own (the case of the phrase is in that text).
                    return Line(LotCheckKeys.ReasonServicesAgainst, true,
                        new CityAdvisor.src.Core.Advising.TextRef(r.Missing == CityAdvisor.src.Core.Coverage.CoverageService.Hospital
                            ? LotCheckKeys.ZoneServiceHospital : LotCheckKeys.ZoneServiceElementary));
                case ZoneFactKind.Residents:
                    return Pair(against, LotCheckKeys.ReasonResidentsFor, LotCheckKeys.ReasonResidentsAgainst, Whole(r.Value));
                case ZoneFactKind.Unemployed:
                    return against ? null : Line(LotCheckKeys.ReasonUnemployedFor, false, Whole(r.Value));
                case ZoneFactKind.HomesNear:
                    return against ? Line(LotCheckKeys.ReasonHomesNearAgainst, true) : null;
                case ZoneFactKind.Traffic:
                    return against ? Line(LotCheckKeys.ReasonTrafficAgainst, true, Whole(r.Value * 100f)) : null;
                default:
                    return null;
            }
        }

        /// <summary>The lines of a place as the panel shows them: up to two reasons for, then the one against.</summary>
        public static IReadOnlyList<ZoneReasonLine> LinesOf(ZonePlace place)
        {
            var lines = new List<ZoneReasonLine>();
            if (place == null)
            {
                return lines;
            }
            foreach (ZoneReason r in place.For ?? Array.Empty<ZoneReason>())
            {
                ZoneReasonLine line = Of(r);
                if (line != null)
                {
                    lines.Add(line);
                }
            }
            foreach (ZoneReason r in place.Against ?? Array.Empty<ZoneReason>())
            {
                ZoneReasonLine line = Of(r);
                if (line != null)
                {
                    lines.Add(line);
                }
            }
            return lines;
        }

        private static ZoneReasonLine Pair(bool against, string forKey, string againstKey, params object[] args) =>
            Line(against ? againstKey : forKey, against, args);

        private static ZoneReasonLine Line(string key, bool against, params object[] args) => new ZoneReasonLine(key, args, against);

        private static int Whole(float v) => (int)Math.Round(v, MidpointRounding.AwayFromZero);
    }
}
