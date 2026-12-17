using CityAdvisor.src.Core.Domain;
using System;
using System.Collections.Generic;
using System.Linq;

namespace CityAdvisor.src.Core.Advising
{
    /// <summary>The places of all the city alerts, for the map focus "All city alerts".</summary>
    public static class FocusPlaces
    {
        /// <summary>
        /// The places of a card: its own places, or for a wasted money group (Expenses) the positions of its buildings.
        /// Empty for the other cards. The group card has no places of its own, so it gets no "Show homes" button.
        /// </summary>
        public static IReadOnlyList<MapTarget> PlacesOf(Advice card)
        {
            if (card == null)
            {
                return Array.Empty<MapTarget>();
            }

            if (card.Places.Count > 0)
            {
                return card.Places;
            }

            if (card.MapAction == CardMapAction.Line && card.Target != null)
            {
                return new[] { card.Target };   // A line card with no place of its own: the camera goes to its centre
            }

            return card.Group?.Problem is ProblemId.Expenses or ProblemId.NetworkExpenses
                ? card.Group.Buildings.Select(b => new MapTarget(b.Snapshot.X, b.Snapshot.Y, b.Snapshot.Z)).ToList()
                : Array.Empty<MapTarget>();
        }

        /// <summary>True for a card that can be drawn on the map in the all-alerts focus.</summary>
        public static bool IsMapAlert(Advice a)
        {
            return a.IsProblem
                && (a.IsCityProblem || a.Group?.Problem is ProblemId.Expenses or ProblemId.NetworkExpenses)
                && PlacesOf(a).Count > 0;
        }

        /// <summary>The cards that have places on the map, in the order of the City alerts list.</summary>
        public static IReadOnlyList<Advice> Cards(IEnumerable<Advice> all)
        {
            return all.Where(IsMapAlert)
                .OrderByDescending(a => a.Severity).ThenByDescending(a => a.Impact).ThenByDescending(a => a.Homes).ToList();
        }

        /// <summary>
        /// Round robin: the first place of each card, then the second of each, and so on, up to <paramref name="max"/>,
        /// so every card shows on the map. A place at the same whole metres as an earlier one is skipped.
        /// </summary>
        public static List<(int Card, MapTarget At)> Union(IReadOnlyList<Advice> cards, int max)
        {
            var result = new List<(int Card, MapTarget At)>();
            var seen = new HashSet<(int, int)>();
            int longest = cards.Count == 0 ? 0 : cards.Max(c => PlacesOf(c).Count);
            for (int i = 0; i < longest && result.Count < max; i++)
            {
                for (int c = 0; c < cards.Count && result.Count < max; c++)
                {
                    IReadOnlyList<MapTarget> own = PlacesOf(cards[c]);
                    if (i >= own.Count)
                    {
                        continue;
                    }

                    MapTarget p = own[i];
                    if (seen.Add(((int)Math.Round(p.X), (int)Math.Round(p.Z))))
                    {
                        result.Add((c, p));
                    }
                }
            }
            return result;
        }
    }
}
