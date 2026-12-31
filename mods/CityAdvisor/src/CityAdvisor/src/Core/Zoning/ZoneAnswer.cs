using System;
using System.Collections.Generic;
using System.Linq;
using CityAdvisor.src.Core.City;

namespace CityAdvisor.src.Core.Zoning
{
    /// <summary>The state of the "Where to zone" answer of one class (2.6.0 A4). Reading and Failed are set by the caller while it reads.</summary>
    public enum ZoneAnswerState { Reading, FixLots, Places, None, Failed }

    /// <summary>Why there is no place: no land of the right value (Land), or no free side near the land that fits (FreeLand).</summary>
    public enum ZoneMissing { None, Land, FreeLand }

    public sealed class ZoneAnswer
    {
        /// <summary>Most places an answer shows.</summary>
        public const int MaxPlaces = 5;

        public TaxClass Class;
        public ZoneAnswerState State;
        public ZoneMissing Missing;
        public int EmptyLots;
        public ZoneCause Cause;
        public bool FreeChecked;
        public IReadOnlyList<ZonePlace> Places = Array.Empty<ZonePlace>();

        /// <summary>
        /// The answer of a class. <paramref name="fittingSides"/> is the number of sides where the land fits (before the free check).
        /// <paramref name="places"/> are the sides that also look free, already ordered by <see cref="ZoneRank.Order"/>.
        /// </summary>
        public static ZoneAnswer Of(TaxClass c, int emptyLots, ZoneCause cause, int fittingSides, IReadOnlyList<ZonePlace> places, bool freeChecked)
        {
            var answer = new ZoneAnswer
            {
                Class = c,
                EmptyLots = emptyLots,
                Cause = cause,
                FreeChecked = freeChecked,
            };
            if (ZoneGuide.FixLotsFirstRule(emptyLots, cause))
            {
                answer.State = ZoneAnswerState.FixLots;
                return answer;
            }
            IReadOnlyList<ZonePlace> shown = (places ?? Array.Empty<ZonePlace>()).Take(MaxPlaces).ToList();
            if (shown.Count > 0)
            {
                answer.State = ZoneAnswerState.Places;
                answer.Places = shown;
                return answer;
            }
            answer.State = ZoneAnswerState.None;
            answer.Missing = fittingSides <= 0 ? ZoneMissing.Land : ZoneMissing.FreeLand;
            return answer;
        }
    }
}
