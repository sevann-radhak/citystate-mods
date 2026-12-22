namespace CityAdvisor.src.Core.Transit
{
    /// <summary>
    /// 1.4.2 B6: the trip to work of one household: home and work place, its working members, and whether it goes by bus now
    /// (LotHousehold.transitUse). No game types.
    /// </summary>
    public readonly struct CommuteFlow
    {
        public CommuteFlow(float homeX, float homeZ, float workX, float workZ, int workers, bool byBus)
        {
            HomeX = homeX;
            HomeZ = homeZ;
            WorkX = workX;
            WorkZ = workZ;
            Workers = workers;
            ByBus = byBus;
        }

        public float HomeX { get; }

        public float HomeZ { get; }

        public float WorkX { get; }

        public float WorkZ { get; }

        public int Workers { get; }

        public bool ByBus { get; }
    }
}
