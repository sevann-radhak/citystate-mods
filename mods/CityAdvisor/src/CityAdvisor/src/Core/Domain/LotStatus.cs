namespace CityAdvisor.src.Core.Domain
{
    /// <summary>
    /// The game's LotState, copied so the rules and the tests do not need the game. The names and values are the game's
    /// (the contract test compares them). The reader casts the byte: keep the order.
    /// </summary>
    public enum LotStatus : byte
    {
        Provisional = 0,
        Vacant = 1,
        Constructing = 2,
        Upgrading = 3,
        Built = 4,
        AbandonedPower = 5,
        AbandonedWater = 6,
        AbandonedRoadAccess = 7,
        AbandonedTransport = 8,
        AbandonedLowDemand = 9,
        AbandonedLowLandValue = 10,
        AbandonedFlood = 11,
    }
}
