namespace CityAdvisor.src.Core.Domain
{
    /// <summary>
    /// One park lot (ServiceType.Park, EstateType.LEI; EstateUtils.cs:31). The game creates none itself; other mods can.
    /// A park has no users or coverage (LotManager.cs:112-126).
    /// </summary>
    public sealed record ParkSnapshot(int LotIndex, float X, float Y, float Z, bool IsBuilt, int Jobs, int Workers, float MonthlyCost);
}
