using System;
using System.Collections.Generic;
using System.Linq;

namespace CityChallenges.Core
{
    /// <summary>A plot held by the fire service (1.7 extra "rebuilt"), kept by its place: the lot index can change, the place does not.</summary>
    public sealed class HeldPlace
    {
        public HeldPlace(int index, float x, float z)
        {
            Index = index;
            X = x;
            Z = z;
        }

        /// <summary>The index of the lot in the game when it was held. 0 or more.</summary>
        public int Index { get; set; }

        /// <summary>The place of the lot in metres.</summary>
        public float X { get; set; }

        /// <summary>The place of the lot in metres.</summary>
        public float Z { get; set; }
    }

    /// <summary>What the game holds now at a listed place.</summary>
    public enum PlotState
    {
        /// <summary>No lot is at the place any more: the place goes out of the list.</summary>
        Missing,

        /// <summary>The lot exists and is not built (empty or being built): the place stays in the list.</summary>
        Open,

        /// <summary>The lot is built again: the count goes up by one and the place goes out of the list.</summary>
        Built
    }

    /// <summary>The state of the "rebuilt" extra: the plots held now, and how many were built again.</summary>
    public sealed class RebuiltState
    {
        /// <summary>Plots built again since the city started. This is the number of the metric rebuiltLots.</summary>
        public int Count { get; set; }

        /// <summary>The held places, the oldest first.</summary>
        public List<HeldPlace> Places { get; } = new List<HeldPlace>();

        /// <summary>The game month of the last monthly step. Not saved: -1 after a load.</summary>
        public int Month { get; set; } = -1;
    }

    public static class RebuiltRules
    {
        /// <summary>At most this many held places. The oldest goes out first.</summary>
        public const int MaxPlaces = 200;

        /// <summary>The key of the state in a lot entry of the lot slot.</summary>
        public const string StateKey = "state";

        /// <summary>The state of a plot that the fire service holds.</summary>
        public const string HeldState = "held";

        /// <summary>True when a lot entry of the lot slot says the plot is held. Any other value, or no entry, is false.</summary>
        public static bool IsHeld(IDictionary<string, object> entry)
        {
            object raw;
            return entry != null && entry.TryGetValue(StateKey, out raw) && raw is string && (string)raw == HeldState;
        }

        /// <summary>
        /// One monthly step: each listed place is asked for its state. Built: the count goes up and the place goes out.
        /// Missing: the place goes out. Open: the place stays. Then the newly held places are added, once each.
        /// </summary>
        public static void Advance(RebuiltState state, Func<HeldPlace, PlotState> plotOf, IList<HeldPlace> held)
        {
            if (state == null) throw new ArgumentNullException("state");
            if (plotOf == null) throw new ArgumentNullException("plotOf");

            for (int i = 0; i < state.Places.Count; i++)
            {
                PlotState now = plotOf(state.Places[i]);
                if (now == PlotState.Open) continue;
                if (now == PlotState.Built) state.Count++;
                state.Places.RemoveAt(i);
                i--;
            }

            if (held != null)
            {
                foreach (HeldPlace place in held)
                {
                    if (place == null || state.Places.Any(p => Near(p, place))) continue;
                    state.Places.Add(place);
                }
            }

            while (state.Places.Count > MaxPlaces) state.Places.RemoveAt(0);
        }

        /// <summary>Within one metre: the same place.</summary>
        public static bool Near(HeldPlace a, HeldPlace b)
        {
            float dx = a.X - b.X, dz = a.Z - b.Z;
            return dx * dx + dz * dz <= 1f;
        }
    }
}
