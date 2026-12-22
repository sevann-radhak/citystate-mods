namespace CityAdvisor.src.Core.Domain
{
    /// <summary>
    /// A service building of another mod (design 2.4): its service type is not one the game has. City Advisor does not know its
    /// rules, so it has no level, no advice and no place in the network sums. Only the name, the workers and the monthly cost, when the game gives them.
    /// TypeName is null when the building has no name; MonthlyCost is null when the game gives none.
    /// </summary>
    public sealed record OtherModBuilding(int LotIndex, string TypeName, int Workers, float? MonthlyCost);
}
