namespace CityAdvisor.src.Core.Domain
{
    /// <summary>
    /// One park lot (ServiceType.Park, EstateType.LEI; EstateUtils.cs:31). The game creates none itself; other mods can.
    /// A park has no users or coverage (LotManager.cs:112-126).
    /// </summary>
    /// <remarks>
    /// B13: Radius is the distance from the centre to the farthest corner of the lot (its bezier points), in metres.
    /// 0 when the game gives no corners: the centre is then used, as before.
    /// </remarks>
    public sealed record ParkSnapshot(int LotIndex, float X, float Y, float Z, bool IsBuilt, int Jobs, int Workers, float MonthlyCost, float Radius = 0f);
}
