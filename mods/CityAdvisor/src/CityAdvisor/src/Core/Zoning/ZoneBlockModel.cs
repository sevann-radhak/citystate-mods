using System.Collections.Generic;
using System.Linq;

namespace CityAdvisor.src.Core.Zoning
{
    /// <summary>What one row of the zone block shows (2.6.0 C). The text is the UI's, by these kinds.</summary>
    public enum ZoneRowKind { Reading, FixLots, Place, MissingLand, MissingFreeLand, Failed }

    /// <summary>One row of the zone block. Place rows carry the number (1 to 5), and a warning when a reason against is shown.</summary>
    public sealed record ZoneRow(ZoneRowKind Kind, int Number = 0, bool Warning = false, int EmptyLots = 0);

    /// <summary>
    /// The rows of the "Where to zone" block for one class (2.6.0 C). Pure: no game and no text.
    /// A place with a reason against is a warning (yellow "!"); without one it is OK (green "✓"). Colour is never the only sign.
    /// </summary>
    public static class ZoneBlockModel
    {
        public static IReadOnlyList<ZoneRow> Rows(ZoneAnswer answer)
        {
            var rows = new List<ZoneRow>();
            if (answer == null)
            {
                return rows;
            }
            switch (answer.State)
            {
                case ZoneAnswerState.Reading:
                    rows.Add(new ZoneRow(ZoneRowKind.Reading));
                    return rows;
                case ZoneAnswerState.Failed:
                    rows.Add(new ZoneRow(ZoneRowKind.Failed));
                    return rows;
                case ZoneAnswerState.FixLots:
                    rows.Add(new ZoneRow(ZoneRowKind.FixLots, EmptyLots: answer.EmptyLots));
                    return rows;
                case ZoneAnswerState.None:
                    rows.Add(new ZoneRow(answer.Missing == ZoneMissing.Land ? ZoneRowKind.MissingLand : ZoneRowKind.MissingFreeLand));
                    return rows;
            }
            // Places: at most five, numbered from 1 in the order of the answer.
            int n = 0;
            foreach (ZonePlace p in answer.Places.Take(ZoneAnswer.MaxPlaces))
            {
                n++;
                rows.Add(new ZoneRow(ZoneRowKind.Place, n, Warning: p.Against != null && p.Against.Count > 0));
            }
            return rows;
        }
    }
}
