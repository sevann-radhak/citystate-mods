using Xunit;

namespace CityChallenges.ContractTests
{
    /// <summary>The game members of the real landmarks (lots, building walls, the keeper), checked against the installed game.</summary>
    public partial class ContractTests
    {
        [Fact]
        public void Landmarks_the_lots_and_their_data_have_the_members_used()
        {
            WithGame("Landmarks: lots", check =>
            {
                NeedMembers("lots", "LotManager", "lots");
                NeedMembers("lots", "LotUnit", "data", "estate", "rci", "serviceType", "finished", "propParent", "signsParent");
                NeedMembers("lots", "LotData", "grid", "lotRotation", "workers", "floorsReal", "zoningMinFloors",
                    "zoningMaxFloors", "height", "houseRise", "center", "xSize", "zSize", "booleans", "IsAbandoned");
                NeedMembers("lots", "LotTile", "position", "type", "exists");
                NeedMembers("lots", "Raycaster", "targetLot", "overUI", "hit", "GetTerrainHeightAt");
                NeedMembers("lots", "Census", "_", "RebuildBuildingMesh");
                NeedMembers("lots", "World", "_", "StartCoroutine");
            });
        }

        [Fact]
        public void Landmarks_the_building_walls_and_props_have_the_members_used()
        {
            WithGame("Landmarks: walls", check =>
            {
                NeedMembers("walls", "VPIGBuildingManager", "_", "lotSlots", "buildings", "SetBlockMatrix");
                NeedMembers("walls", "SGBuildingExtras", "Unregister");
                NeedMembers("walls", "VPIGPropManager", "Unregister");
                NeedMembers("walls", "SunShadows", "MarkDirty");
                NeedMembers("walls", "VPIGColorGPU", "wall");
                NeedMembers("walls", "VPIGBuildingManager+BuildingSlot", "active", "blockCount", "color", "bounds");
                NeedMembers("walls", "LotData", "booleans", "floorsReal", "zoningMinFloors", "zoningMaxFloors");
            });
        }

        [Fact]
        public void Landmarks_the_lot_events_are_there()
        {
            WithGame("Landmarks: lot events", check =>
            {
                NeedMembers("events", "SGModAPI", "LotBuilt", "LotRemoved");
            });
        }
    }
}
