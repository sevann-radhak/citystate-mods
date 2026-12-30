namespace CityAdvisor.src.Core.Transit
{
    /// <summary>
    /// A kind of public transit. The values are the game's TransitTool.Transit (Bus, Train, Tram), the same number the game
    /// writes in TransitStopData.transitType. The game runs buses only today. A new mode is one more ITransitSource that reads
    /// the stops of its own type; the rules, the cards and the map work per line, so they need only its texts and its numbers.
    /// </summary>
    public enum TransitMode
    {
        Bus = 0,
        Train = 1,
        Tram = 2,

        /// <summary>A ferry line of another mod (OutsideTransit). Not a mode of the game: the values from 100 are never in transitType.</summary>
        Ferry = 100,

        /// <summary>2.5.1: a cable car line of another mod.</summary>
        CableCar = 101,

        /// <summary>2.5.1: a line of another mod of a kind this version does not know. Neutral words, no advice.</summary>
        OtherLine = 199,
    }
}
