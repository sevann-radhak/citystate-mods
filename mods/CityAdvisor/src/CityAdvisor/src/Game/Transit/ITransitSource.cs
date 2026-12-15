using CityAdvisor.src.Core.Transit;
using System.Collections.Generic;

namespace CityAdvisor.src.Game.Transit
{
    /// <summary>
    /// Reads one transit mode from the game. The map layer and the panel loop over the sources, so a new mode
    /// (tram, train, metro) is one more source.
    /// </summary>
    public interface ITransitSource
    {
        TransitMode Mode { get; }

        /// <summary>The lines with shape, stops, colour and the game's numbers. Called once per scan.</summary>
        IReadOnlyList<TransitLine> ReadLines();

        /// <summary>Drops any cached shape: the road network changed, or a new city loads.</summary>
        void Invalidate();
    }
}
