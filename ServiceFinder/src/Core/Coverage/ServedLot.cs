namespace ServiceFinder.src.Core.Coverage
{
    /// <summary>A lot served by a building, with the need that ties them together.</summary>
    public sealed class ServedLot
    {
        public ServedLot(LotNeedSnapshot lot, ServiceNeed need)
        {
            Lot = lot;
            Need = need;
        }

        public LotNeedSnapshot Lot { get; }

        public ServiceNeed Need { get; }
    }
}
