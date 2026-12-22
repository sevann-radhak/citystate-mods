namespace CityAdvisor.src.Core.Domain
{
    /// <summary>What stands at a place marked on the map.</summary>
    public enum PlaceKind
    {
        /// <summary>A building of another or unknown kind (a public service, a park). The default.</summary>
        Building = 0,
        Home,
        Shop,
        Office,
        Industry,
        Street,
        Stop,

        /// <summary>1.6.0: a junction of streets (the bus lane card acts on it).</summary>
        Junction,
    }
}
