using System.Collections.Generic;
using System.Linq;

namespace CityAdvisor.src.Core.Advising
{
    /// <summary>
    /// 2.1.0: the colour of each alert in "All on the map". A card takes a colour when it comes on the map and keeps it: a new order of the
    /// list does not change it. The map, the legend and the list all ask here, so they show the same colour. Pure.
    /// </summary>
    public sealed class AlertSlots
    {
        private readonly int colours;
        private readonly Dictionary<string, int> slots = new();
        private HashSet<string> present = new();

        public AlertSlots(int colours)
        {
            this.colours = colours;
        }

        /// <summary>Forgets all the colours: the next focus starts with the order of its list.</summary>
        public void Clear()
        {
            slots.Clear();
            present = new HashSet<string>();
        }

        /// <summary>The cards on the map now, in the order of the list. True when a card came or went: the legend must be drawn again.</summary>
        public bool Update(IEnumerable<string> cardIds)
        {
            List<string> ids = cardIds.Distinct().ToList();
            bool changed = !present.SetEquals(ids);
            present = new HashSet<string>(ids);
            foreach (string id in ids)
            {
                _ = Of(id);
            }
            return changed;
        }

        /// <summary>
        /// The colour of a card, from 0. A new card takes the first colour that no card had; then one of a card that went away; then,
        /// with more cards than colours, the one with the fewest cards.
        /// </summary>
        public int Of(string cardId)
        {
            if (slots.TryGetValue(cardId, out int known))
            {
                return known;
            }

            int slot = Enumerable.Range(0, colours)
                .OrderBy(c => slots.Count(s => s.Value == c && present.Contains(s.Key)))
                .ThenBy(c => slots.Count(s => s.Value == c))
                .ThenBy(c => c)
                .First();
            slots[cardId] = slot;
            return slot;
        }
    }
}
