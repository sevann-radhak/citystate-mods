namespace CityAdvisor.src.Core.Domain
{
    /// <summary>Identifier of a diagnosis. Texts are looked up by key, never stored here.</summary>
    public enum ProblemId
    {
        None = 0,
        UnderConstruction,
        Upgrading,
        Vacant,
        Abandoned,
        Bankrupt,
        NoRoad,
        Flooded,
        SwitchedOff,
        NoWorkers,
        OverCapacity,
        NearlyFull,
        FewWorkers,
        NetworkOverloaded,
        NetworkNearLimit,
        FillingSoon,
        BusFleetShort,
        DepotUnused,
        LowNature,
        DepotFull,
        GettingFull,
        NetworkWatch,
        BusFleetTight,
        Full,
        Expenses,
        NetworkExpenses,
        NoWorkerRoute,
    }
}
