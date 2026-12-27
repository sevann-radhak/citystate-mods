using System;
using Xunit;
using Xunit.Abstractions;

namespace FireDepartment.ContractTests
{
    /// <summary>
    /// Task 2 of Fire Department: every game class member that the mod uses (by name, by reflection or by a Harmony patch) is checked
    /// against the installed game (Assembly-CSharp.dll, loaded by path). Existence, static or instance, public or not, parameter types,
    /// return type or field type, and enum numbers. Each failure says which feature of the mod stops and which member differs.
    /// The mod's own copies of game enums are not linked here: the numbers are written in the tests.
    /// </summary>
    public class ContractTests
    {
        private const string Void = "System.Void";
        private const string Int = "System.Int32";
        private const string Single = "System.Single";
        private const string Byte = "System.Byte";
        private const string Bool = "System.Boolean";
        private const string Str = "System.String";
        private const string Vector3 = "UnityEngine.Vector3";
        private const string Color = "UnityEngine.Color";
        private const string Vector4 = "UnityEngine.Vector4";
        private const string Iterator = "System.Collections.IEnumerator";

        private readonly ITestOutputHelper output;

        public ContractTests(ITestOutputHelper output)
        {
            this.output = output;
        }

        /// <summary>Runs the checks when the game is there; otherwise passes with a message.</summary>
        private void WithGame(string feature, Action<MemberCheck> checks)
        {
            if (GameAssembly.Get() == null)
            {
                output.WriteLine(GameAssembly.SkipMessage());
                return;
            }
            var check = new MemberCheck(feature);
            checks(check);
            check.Verify();
        }

        // ---------- camera over a fire icon ----------

        [Fact]
        public void FireIcons_TheCameraMethodsAndThePointerFlagExist()
        {
            WithGame("Wheel and right drag over a fire icon", c =>
            {
                c.Method("Metropolis_Camera", "HandleScrollWheelZoom", isStatic: false, isPublic: false, returnType: Void);
                c.Method("Metropolis_Camera", "HandlePan", isStatic: false, isPublic: false, returnType: Void);
                c.Field("Raycaster", "overUI", Bool, isStatic: true, isPublic: true);
            });
        }

        // ---------- Save protection (P1, P2) ----------

        [Fact]
        public void SaveProtection_PackLotsAndAllLotsDataExist()
        {
            WithGame("Save protection (P1, P2): the city is saved", c =>
            {
                c.Method("DataConverter", "PackLots", isStatic: true, isPublic: true, returnType: "AllLotsData");
                c.Field("AllLotsData", "lotData", "LotData[]", isStatic: false, isPublic: true);
            });
        }

        [Fact]
        public void SaveProtection_RebuildLotsAndDataManagerExist()
        {
            WithGame("Save protection (P1, P2): the city is loaded and the operation check", c =>
            {
                c.Method("DataManager", "RebuildLots", isStatic: false, isPublic: true, returnType: Iterator, "LotData[]");
                c.Field("DataManager", "_", "DataManager", isStatic: true, isPublic: true);
                c.Property("DataManager", "operationActive", Bool, isStatic: false, isPublic: true);
            });
        }

        [Fact]
        public void SaveProtection_LotDataIsAClassWithTheFieldsTheSaveUses()
        {
            WithGame("Save protection (P1, P2): the lots in the save file", c =>
            {
                c.IsClass("LotData");
                c.Field("LotData", "service", Byte, isStatic: false, isPublic: true);
                c.Field("LotData", "estate", Byte, isStatic: false, isPublic: true);
                c.Field("LotData", "buildingSetID", Str, isStatic: false, isPublic: true);
                c.Field("LotData", "serviceFleet", "LotHousehold[]", isStatic: false, isPublic: true);
                c.Field("LotData", "state", "LotState", isStatic: false, isPublic: true);
                c.Field("LotData", "lotIndex", Int, isStatic: false, isPublic: true);
            });
        }

        [Fact]
        public void SaveProtection_ServiceAndEstateAndRciNumbers()
        {
            WithGame("Save protection (P1, P2): service, estate and RCI numbers in the save file", c =>
            {
                c.EnumValue("ServiceType", "Police", 8);
                c.EnumValue("ServiceType", "Fire", 9);
                c.EnumValue("EstateType", "POL", 11);
                c.EnumValue("EstateType", "FIR", 12);
                c.EnumValue("RCI", "S", 4);
            });
        }

        // ---------- Building family (P3, P4) ----------

        [Fact]
        public void BuildingFamily_VanillaIdsAndCatalogExist()
        {
            WithGame("Building family (P3, P4): the fire station buildings get their own IDs", c =>
            {
                c.Method("SGModManager", "BuildVanillaIDs", isStatic: true, isPublic: false, returnType: Void, "SGModScene");
                c.Field("SGModScene", "assets", "Assets", isStatic: false, isPublic: true);
                c.Method("VPIGCatalog", "Build", isStatic: true, isPublic: true, returnType: "VPIGCatalog", "Assets");
            });
        }

        [Fact]
        public void BuildingFamily_AssetsAndBuildingSetsExist()
        {
            WithGame("Building family (P3, P4): the building sets of the game", c =>
            {
                c.Field("Assets", "_", "Assets", isStatic: true, isPublic: true);
                c.Field("Assets", "allBuildingSets", "BuildingSets[]", isStatic: false, isPublic: true);
                c.Field("BuildingSets", "estate", "EstateType", isStatic: false, isPublic: true);
                c.Field("BuildingSets", "service", "ServiceType", isStatic: false, isPublic: true);
                c.Field("BuildingSets", "height", "BuildingHeight", isStatic: false, isPublic: true);
                c.Field("BuildingSets", "lod0Sets", "Set[]", isStatic: false, isPublic: true);
                c.Field("BuildingSets", "lod1Sets", "Set[]", isStatic: false, isPublic: true);
                c.Field("BuildingSets", "weathering", Single, isStatic: false, isPublic: true);
                c.Field("Set", "contentID", Str, isStatic: false, isPublic: true);
                c.BaseType("Set", "UnityEngine.ScriptableObject");
            });
        }

        // ---------- Own station building ----------

        [Fact]
        public void OwnBuilding_PickStylesExists()
        {
            WithGame("Own station building: the style of a new station", c =>
            {
                c.Method("LotBuilding", "PickStyles", isStatic: false, isPublic: true, returnType: Void, "LotUnit", "UnityEngine.Vector2Int");
                c.Field("LotData", "set", "System.Byte[]", isStatic: false, isPublic: true);
                c.Method("SGModBuilding", "GetID", isStatic: true, isPublic: true, returnType: Str, "BuildingSets", Int);
            });
        }

        [Fact]
        public void OwnBuilding_GetSubSetExists()
        {
            WithGame("Own station building: the garages", c =>
            {
                c.Method("LotBuilding", "GetSubSet", isStatic: false, isPublic: true, returnType: Byte, "LotUnit", Int, "BlockData");
                c.Field("LotTile", "shape", "System.Byte[]", isStatic: false, isPublic: true);
                c.Field("LotTile", "rotation", "System.Byte[]", isStatic: false, isPublic: true);
                c.Field("LotTile", "buildingEntrance", Bool, isStatic: false, isPublic: true);
                c.Method("LotUnit", "RequireUndergroundParking", isStatic: false, isPublic: true, returnType: Bool);
                foreach ((string name, int value) in new[] { ("U", 0), ("L", 1), ("H", 2), ("I", 3), ("O", 4) }) c.EnumValue("Shape", name, value);
                foreach ((string name, int value) in new[] { ("Building", 0), ("ParkingSlot", 1), ("ParkingAccess", 2), ("WalkingAccess", 3), ("Prop", 4), ("Tree", 5), ("Free", 6) })
                {
                    c.EnumValue("TileType", name, value);
                }
            });
        }

        [Fact]
        public void OwnBuilding_BuildParkingFenceExists()
        {
            WithGame("Own station building: the open way before the garages", c =>
            {
                c.Method("LotBuilding", "BuildParkingFence", isStatic: false, isPublic: true, returnType: Void, "LotUnit");
                c.Field("LotUnit", "propAtlas", "System.Collections.Generic.List<UnityEngine.GameObject>", isStatic: false, isPublic: true);
                c.Method("Assets", "GetParkingFence", isStatic: false, isPublic: true, returnType: "Set", "EstateType", "UnityEngine.Vector2Int");
            });
        }

        [Fact]
        public void OwnBuilding_RowsOfASetAreTheSame()
        {
            WithGame("Own station building: the rows of a set", c =>
            {
                c.Constant("Set", "SubSetCount", 8);
                c.Field("Set", "material", "UnityEngine.Material", isStatic: false, isPublic: true);
                c.Method("Set", "SetSubSetArray", isStatic: false, isPublic: true, returnType: Void, Int, "UnityEngine.GameObject[]");
                c.Method("SGModBuildingCategory", "NeutralMask", isStatic: true, isPublic: true, returnType: "UnityEngine.Texture2D");
                c.Field("Assets", "lod1Atlas", "UnityEngine.Material", isStatic: false, isPublic: true);
            });
        }

        // ---------- Own station building: the way before the garages (1.4) ----------

        [Fact]
        public void OwnBuilding_CarParkPlanAndTheTilesOfTheLotExist()
        {
            WithGame("Own station building: the way before the garages in the car park", c =>
            {
                c.Method("LotParking", "ReadParkingTiles", isStatic: false, isPublic: true, returnType: Void, "LotUnit", "Unity.Collections.NativeArray<System.Byte>", Int);
                c.Method("LotParking", "DesignSurfaceParking", isStatic: false, isPublic: true, returnType: Void, "LotUnit");
                c.Method("LotParking", "UpdateBitwise", isStatic: false, isPublic: false, returnType: Void, "LotUnit");
                c.Field("LotUnit", "data", "LotData", isStatic: false, isPublic: true);
                c.Field("LotData", "grid", "LotTile[]", isStatic: false, isPublic: true);
                c.Field("LotData", "xSize", Int, isStatic: false, isPublic: true);
                c.Field("LotData", "zSize", Int, isStatic: false, isPublic: true);
                c.Field("LotData", "entranceX", "System.ValueTuple<System.Byte, System.Byte>", isStatic: false, isPublic: true);
                c.Field("LotData", "moveX", Vector3, isStatic: false, isPublic: true);
                c.Field("LotData", "moveZ", Vector3, isStatic: false, isPublic: true);
                c.Field("LotTile", "exists", Bool, isStatic: false, isPublic: true);
                c.Field("LotTile", "userSet", Bool, isStatic: false, isPublic: true);
                c.Field("LotTile", "type", Byte, isStatic: false, isPublic: true);
                c.Field("LotTile", "position", Vector3, isStatic: false, isPublic: true);
                c.Method("LotUnit", "CanPave", isStatic: false, isPublic: true, returnType: Bool, "LotTile", Bool);
                c.Method("LotUnit", "SetTileType", isStatic: false, isPublic: true, returnType: Void, "LotTile", "TileType", Bool, Bool, Byte);
                c.Method("LotUnit", "RequireUndergroundParking", isStatic: false, isPublic: true, returnType: Bool);
            });
        }

        [Fact]
        public void OwnBuilding_PropRegisterAndTheRoadBesideTheLotExist()
        {
            WithGame("Own station building: no prop where a garage needs the way", c =>
            {
                c.Method("VPIGPropManager", "Register", isStatic: true, isPublic: true, returnType: Void, "System.Object", "UnityEngine.GameObject", "UnityEngine.Matrix4x4", Int);
                c.Field("LotData", "accessAllRoadsIndex", Int, isStatic: false, isPublic: true);
                c.Field("LotManager", "_", "LotManager", isStatic: true, isPublic: true);
                c.Field("LotManager", "cellSize", Single, isStatic: false, isPublic: true);
                c.Field("RoadManager", "_", "RoadManager", isStatic: true, isPublic: true);
                c.Method("RoadManager", "GetRoad", isStatic: false, isPublic: true, returnType: "SplineComputer", Int);
                c.Field("SplineComputer", "roadData", "RoadData", isStatic: false, isPublic: true);
                c.Method("SplineComputer", "Project", isStatic: false, isPublic: true, returnType: "Dreamteck.Splines.SplineSample", Vector3, "System.Double", "System.Double");
                c.Field("Dreamteck.Splines.SplineSample", "position", Vector3, isStatic: false, isPublic: true);

                c.Field("SplineComputer", "allRoadsIndex", Int, isStatic: false, isPublic: true);
                c.Method("SplineComputer", "UpdateStreetLights", isStatic: false, isPublic: true, returnType: Void);
                c.Method("SplineComputer", "RecordTreePositions", isStatic: false, isPublic: true, returnType: Void);
                c.Field("LotUnit", "draft", "LotUnit", isStatic: false, isPublic: true);
                c.Field("LotUnit", "original", "LotUnit", isStatic: false, isPublic: true);
            });
        }

        // ---------- Menu ----------

        [Fact]
        public void Menu_LotDesignerPresetsAndTutorialExist()
        {
            WithGame("Menu: the service presets of the lot designer", c =>
            {
                c.Field("LotDesigner", "_", "LotDesigner", isStatic: true, isPublic: true);
                c.Field("LotDesigner", "servicePresets", "System.Collections.Generic.List<LotDesignerPreset>", isStatic: false, isPublic: true);
                c.Method("LotDesigner", "ApplyServicePreset", isStatic: false, isPublic: true, returnType: Void, "UnityEngine.GameObject");
                c.Field("LotDesignerPreset", "presetName", Str, isStatic: false, isPublic: true);
                c.Field("Tutorial", "_", "Tutorial", isStatic: true, isPublic: true);
            });
        }

        // ---------- Station data ----------

        [Fact]
        public void StationData_LotManagerEstateDataExist()
        {
            WithGame("Station data: the estate settings the station numbers are read from", c =>
            {
                c.Field("LotManager", "_", "LotManager", isStatic: true, isPublic: true);
                c.Field("LotManager", "estateData", "EstateData[]", isStatic: false, isPublic: true);
                c.Field("EstateData", "Type", "EstateType", isStatic: false, isPublic: true);
                c.Field("EstateData", "rci", "RCI", isStatic: false, isPublic: true);
                c.Field("EstateData", "wealth", Byte, isStatic: false, isPublic: true);
                c.Field("EstateData", "residentsPerBlock", Int, isStatic: false, isPublic: true);
                c.Field("EstateData", "maxFloorRealAllowed", Int, isStatic: false, isPublic: true);
                c.Field("EstateData", "blockConstructionTime", Single, isStatic: false, isPublic: true);
                c.Field("EstateData", "highRiseMinFloorReal", Byte, isStatic: false, isPublic: true);
                c.Field("EstateData", "powerPerOccupant", Single, isStatic: false, isPublic: true);
                c.Field("EstateData", "waterPerOccupant", Single, isStatic: false, isPublic: true);
                c.Field("EstateData", "wastePerOccupant", Single, isStatic: false, isPublic: true);
                c.Field("EstateData", "houseUtilityFactor", Single, isStatic: false, isPublic: true);
                c.Field("EstateData", "minLandValue", Single, isStatic: false, isPublic: true);
                c.Field("EstateData", "minLandValueBracket", Int, isStatic: false, isPublic: true);
                c.Field("EstateData", "maxLandValueBracket", Int, isStatic: false, isPublic: true);
                c.Field("EstateData", "landValueEffectAtOneFloor", Single, isStatic: false, isPublic: true);
                c.Field("EstateData", "landValueEffectAtMaxFloor", Single, isStatic: false, isPublic: true);
                c.Field("EstateData", "pollutionEffect", Single, isStatic: false, isPublic: true);
                c.Field("EstateData", "pollutionSensitivity", Single, isStatic: false, isPublic: true);
                c.Field("EstateData", "noiseEffect", Single, isStatic: false, isPublic: true);
                c.Field("EstateData", "securityResilience", Single, isStatic: false, isPublic: true);
                c.Field("EstateData", "sizeBonusStartJobs", Int, isStatic: false, isPublic: true);
                c.Field("EstateData", "sizeBonusFullJobs", Int, isStatic: false, isPublic: true);
                c.Field("EstateData", "sizeBonusMax", Single, isStatic: false, isPublic: true);
                c.Field("EstateData", "color", Color, isStatic: false, isPublic: true);
            });
        }

        [Fact]
        public void StationData_ServiceTypeDataAndRciLookupExist()
        {
            WithGame("Station data: capacity per worker and the RCI of an estate", c =>
            {
                c.Field("EstateUtils", "serviceTypeData", "ServiceTypeData[]", isStatic: true, isPublic: true);
                c.Field("ServiceTypeData", "capacityPerWorker", Single, isStatic: false, isPublic: true);
                c.Method("EstateUtils", "GetRCI", isStatic: true, isPublic: true, returnType: "RCI", "EstateType");
            });
        }

        [Fact]
        public void StationData_WorldEstatesAndFireAndPoliceBrandsExist()
        {
            WithGame("Station data: the estates of the world and the fire and police prefabs", c =>
            {
                c.Field("World", "_", "World", isStatic: true, isPublic: true);
                c.Field("World", "estateManager", "EstateManager", isStatic: false, isPublic: true);
                c.Field("EstateManager", "estates", "Estate[]", isStatic: false, isPublic: true);
                c.Field("Estate", "rci", "RCI", isStatic: false, isPublic: true);
                c.Field("PropsLibrary", "_", "PropsLibrary", isStatic: true, isPublic: true);
                c.Field("PropsLibrary", "Fire", "BrandSet", isStatic: false, isPublic: true);
                c.Field("PropsLibrary", "Police", "BrandSet", isStatic: false, isPublic: true);
            });
        }

        // ---------- Icons (P5) ----------

        [Fact]
        public void Icons_ServiceIconAndAlertImagesExist()
        {
            WithGame("Icons (P5): the service icon of a lot on the map and the alert images", c =>
            {
                // Real form: private, instance. Harmony patches it by name.
                c.Method("MainInterface", "ServiceIcon", isStatic: false, isPublic: false, returnType: "UnityEngine.Sprite", "EstateType");
                c.Field("MainInterface", "alertIconPrefab", "UnityEngine.UI.Image", isStatic: false, isPublic: true);
                c.Field("MainInterface", "alertCanvas", "UnityEngine.Canvas", isStatic: false, isPublic: true);
            });
        }

        // ---------- Map (P6) ----------

        [Fact]
        public void Map_BuildingBarsAndOverlaysExist()
        {
            WithGame("Map (P6): the building bars of the overlays on the map", c =>
            {
                c.Method("Overlays", "GetBuildingBar", isStatic: true, isPublic: true, returnType: Bool, "LotUnit", "Indicator", "System.Single&", "System.Int32&");
                // Private: the mod calls it by reflection to open the fire safety map.
                c.Method("Overlays", "DisplayBuildingBars", isStatic: false, isPublic: false, returnType: Void, "Indicator", Str);
                c.Method("Overlays", "TurnOffAllOverlays", isStatic: false, isPublic: true, returnType: Void);
                c.Method("Overlays", "RefreshBuildingBars", isStatic: false, isPublic: true, returnType: Void);
                c.Field("Overlays", "overlayType", "Indicator", isStatic: false, isPublic: true);
            });
        }

        // ---------- Windows: the panel and the guide give way to the game ----------

        [Fact]
        public void Windows_OpenToolsMenusAndWindowsExist()
        {
            WithGame("Windows: the map panel and the guide hide when the player opens something in the game", c =>
            {
                c.Field("ToolManager", "openMainTool", Str, isStatic: false, isPublic: true);
                c.Field("ToolManager", "optionsOpen", Bool, isStatic: false, isPublic: true);
                c.Field("ToolManager", "overlayOpen", Bool, isStatic: false, isPublic: true);
                c.Field("PlayerSettings", "settingsPanelOpened", Bool, isStatic: false, isPublic: true);
                c.Property("SGModUI", "IsOpen", Bool, isStatic: true, isPublic: true);
                c.Method("MainInterface", "IsCenterPanelOpen", isStatic: true, isPublic: true, returnType: Bool, "UnityEngine.GameObject");
                c.Field("MainInterface", "budgetPanel", "UnityEngine.GameObject", isStatic: false, isPublic: true);
                c.Field("MainInterface", "statsPanel", "UnityEngine.GameObject", isStatic: false, isPublic: true);
                c.Field("Census", "_", "Census", isStatic: true, isPublic: true);
                c.Field("CensusAgent", "_", "CensusAgent", isStatic: true, isPublic: true);
            });
        }

        [Fact]
        public void Vote_OpenItemPageOfTheWorkshopExists()
        {
            WithGame("Vote request: the Steam page of the mod opens on a click", c =>
            {
                c.Method("SGWorkshop", "OpenItemPage", isStatic: true, isPublic: true, returnType: Void, "System.UInt64");
            });
        }

        // ---------- Smoke: our own buffers for the smoke shader of the game ----------

        [Fact]
        public void Smoke_ShaderNamesAndBuffersAreTheSame()
        {
            WithGame("Smoke and flames of the fires", c =>
            {
                c.Field("Smoke", "_", "Smoke", isStatic: true, isPublic: true);
                c.Field("Smoke", "material", "UnityEngine.Material", isStatic: false, isPublic: true);
                c.Field("Smoke", "windSpeed", Single, isStatic: false, isPublic: true);
                c.Field("Smoke", "cycleSeconds", Single, isStatic: false, isPublic: true);
                c.Field("Smoke", "lodDistance", Single, isStatic: false, isPublic: true);
                // Private: the mod reads the shader names by reflection.
                foreach (string id in new[] { "OutletsId", "PlumesId", "TimeId", "WindId", "CycleId" })
                {
                    c.Field("Smoke", id, Int, isStatic: true, isPublic: false);
                }
                c.Constant("Smoke", "PUFFS", 64);
                c.Constant("Smoke", "OutletStride", 32);
                c.Constant("Smoke", "PlumeStride", 68);
                c.FieldsInOrder("Smoke+Outlet", "position", "since", "before", "after", "plume", "seed");
                c.FieldsInOrder("Smoke+PlumeGPU", "color", "opacity", "startSize", "endSize", "riseSpeed", "riseSeconds", "buoyancy", "lifetime",
                    "fadeStart", "puffs", "outletPuffs", "outletSeconds", "meander", "flipbookRate", "maxDistance");
                c.Field("VPIGFloraManager", "windDirection", Single, isStatic: false, isPublic: true);
            });
        }

        [Fact]
        public void Daylight_HourAndStartOfTheNightExist()
        {
            WithGame("Light of the day: flames, truck lights and water at dusk and at night", c =>
            {
                c.Field("Sun", "_", "Sun", isStatic: true, isPublic: true);
                c.Field("Sun", "hour", Single, isStatic: false, isPublic: true);
                c.Field("Sun", "maxHour", Single, isStatic: false, isPublic: true);
            });
        }

        // ---------- Wall colour (P8) ----------

        [Fact]
        public void WallColour_ResolveColorAndUpdateExist()
        {
            WithGame("Wall colour (P8): dark walls while a building burns", c =>
            {
                c.Method("VPIGBuildingRecordBuilder", "ResolveColor", isStatic: true, isPublic: true, returnType: "VPIGColorGPU", "LotUnit");
                c.Method("VPIGBuildingRecordBuilder", "ResolveWeathering", isStatic: true, isPublic: true, returnType: "System.Single", "LotUnit");
                c.Field("VPIGColorGPU", "wall", Vector4, isStatic: false, isPublic: true);
                c.Field("VPIGColorGPU", "accent", Vector4, isStatic: false, isPublic: true);
                c.Method("VPIGBuildingManager", "UpdateLotColor", isStatic: true, isPublic: true, returnType: Void, "LotUnit");
            });
        }

        // ---------- Empty lots (P9) ----------

        [Fact]
        public void EmptyLots_DevelopLotAndQueueExist()
        {
            WithGame("Empty lots (P9): the development of empty lots", c =>
            {
                c.Method("Economy", "DevelopLot", isStatic: false, isPublic: true, returnType: Iterator);
                c.Field("Economy", "toDevelop", "System.Collections.Generic.List<System.ValueTuple<LotUnit, System.Int32>>", isStatic: true, isPublic: true);
            });
        }

        // ---------- Fires ----------

        [Fact]
        public void Fires_LotsAndLotUnitMembersExist()
        {
            WithGame("Fires: the lots of the city, their service quality and their capacity", c =>
            {
                c.Field("LotManager", "lots", "LotUnit[]", isStatic: true, isPublic: true);
                c.Field("LotManager", "nextAvailableIndex", Int, isStatic: false, isPublic: true);
                c.Field("LotUnit", "data", "LotData", isStatic: false, isPublic: true);
                c.Field("LotUnit", "realtime", "LotRealtime", isStatic: false, isPublic: true);
                c.Field("LotRealtime", "serviceQuality", Single, isStatic: false, isPublic: true);
                // Real form: get-only properties computed from data, not fields.
                c.Property("LotUnit", "rci", "RCI", isStatic: false, isPublic: true);
                c.Property("LotUnit", "estate", "EstateType", isStatic: false, isPublic: true);
                c.Property("LotUnit", "serviceType", "ServiceType", isStatic: false, isPublic: true);
                c.Method("LotUnit", "GetServiceCapacity", isStatic: false, isPublic: true, returnType: Single);
            });
        }

        [Fact]
        public void Fires_LotDataFieldsExist()
        {
            WithGame("Fires: the lot data of a burning building (residents, jobs, floors, roads, build month)", c =>
            {
                c.Field("LotData", "serviceSubTo", "System.Int32[]", isStatic: false, isPublic: true);
                c.Field("LotData", "builtMonth", Int, isStatic: false, isPublic: true);
                c.Field("LotData", "floorsReal", Byte, isStatic: false, isPublic: true);
                c.Field("LotData", "center", Vector3, isStatic: false, isPublic: true);
                c.Field("LotData", "accessAllRoadsIndex", Int, isStatic: false, isPublic: true);
                c.Field("LotData", "residents", Int, isStatic: false, isPublic: true);
                c.Field("LotData", "workers", Int, isStatic: false, isPublic: true);
                c.Field("LotData", "jobs", Int, isStatic: false, isPublic: true);
            });
        }

        [Fact]
        public void Fires_TrafficNetworkAndWorldExist()
        {
            WithGame("Fires: the drive time to the station and the game clock", c =>
            {
                // The instance is read from the static field TrafficNetwork._ (not from the lot).
                c.Field("TrafficNetwork", "_", "TrafficNetwork", isStatic: true, isPublic: true);
                c.Method("TrafficNetwork", "EstimateDriveSeconds", isStatic: false, isPublic: true, returnType: Single, "LotData", "LotData");
                c.Property("World", "cityWarmingUp", Bool, isStatic: true, isPublic: true);
                c.Field("World", "totalMonths", Int, isStatic: false, isPublic: true);
                c.Field("World", "day", Int, isStatic: false, isPublic: true);
            });
        }

        // ---------- Building lost ----------

        [Fact]
        public void BuildingLost_DemolishBoundsAndLotRemovalExist()
        {
            WithGame("Building lost: the building is removed after the fire", c =>
            {
                c.Method("VPIGBuildingManager", "DemolishLot", isStatic: true, isPublic: true, returnType: Single, "LotUnit");
                c.Method("VPIGBuildingManager", "TryGetBuildingBounds", isStatic: true, isPublic: true, returnType: Bool, "LotUnit", "UnityEngine.Bounds&");
                // A coroutine (IEnumerator). The mod runs its steps inside its own coroutine.
                c.Method("LotManager", "DestroyLot", isStatic: false, isPublic: true, returnType: Iterator, "LotUnit", Bool);
                c.Method("LotUnit", "ClearLandUseDecals", isStatic: false, isPublic: true, returnType: Void);
                c.Field("LotUnit", "lineRenderer", "UnityEngine.LineRenderer", isStatic: false, isPublic: true);
                c.Field("TerrainMaskMap", "_", "TerrainMaskMap", isStatic: true, isPublic: true);
                c.Method("TerrainMaskMap", "WriteLotState", isStatic: false, isPublic: true, returnType: Void, "LotUnit");
                c.Field("LotManager", "building", "LotBuilding", isStatic: true, isPublic: true);
                c.Method("LotBuilding", "BuildLotFence", isStatic: false, isPublic: true, returnType: Void, "LotUnit", Bool);
            });
        }

        [Fact]
        public void BuildingLost_LotStateNumbersAreTheSame()
        {
            WithGame("Building lost: the lot states the mod writes (Provisional, Vacant, Built)", c =>
            {
                c.EnumValue("LotState", "Provisional", 0);
                c.EnumValue("LotState", "Vacant", 1);
                c.EnumValue("LotState", "Built", 4);
            });
        }

        // ---------- Camera and mod events ----------

        [Fact]
        public void CameraAndInstance_MetropolisCameraExists()
        {
            WithGame("Camera: the camera moves to a burning lot", c =>
            {
                c.Field("Metropolis_Camera", "_", "Metropolis_Camera", isStatic: true, isPublic: true);
                c.Field("Metropolis_Camera", "cam", "UnityEngine.Camera", isStatic: true, isPublic: true);
                c.Method("Metropolis_Camera", "MoveCameraTo", isStatic: false, isPublic: true, returnType: Void, Vector3, Bool, Single);
            });
        }

        [Fact]
        public void ModApi_EventsExist()
        {
            WithGame("Mod API: the day, month and lot events that the fire system listens to", c =>
            {
                c.Event("SGModAPI", "DayPassed", "System.Action", isStatic: true);
                c.Event("SGModAPI", "MonthStarted", "System.Action", isStatic: true);
                c.Event("SGModAPI", "LotBuilt", "System.Action<LotUnit>", isStatic: true);
                c.Event("SGModAPI", "LotRemoved", "System.Action<LotUnit>", isStatic: true);
            });
        }

        [Fact]
        public void ModApi_ToolButtonAndKeyMethodsExist()
        {
            WithGame("Mod API: the fire tool button and the key of the fire tool", c =>
            {
                // Real form: static methods, not events.
                c.Method("SGModAPI", "AddToolButton", isStatic: true, isPublic: true, returnType: "UnityEngine.UI.Button",
                    "UnityEngine.Sprite", Str, "UnityEngine.Events.UnityAction");
                c.Method("SGModAPI", "RegisterKey", isStatic: true, isPublic: true, returnType: "SGModKey",
                    "SGCodeMod", Str, Str, "UnityEngine.KeyCode");
            });
        }

        [Fact]
        public void MapsMenu_ItsButtonsExist()
        {
            WithGame("Maps menu: the button of the fire safety map", c =>
            {
                c.Field("Overlays", "overlaySpriteGroup", "ButtonSpriteGroup", isStatic: false, isPublic: true);
                c.Field("ButtonSpriteGroup", "buttons", "ButtonSpriteGroup+GroupButton[]", isStatic: false, isPublic: true);
                c.Field("ButtonSpriteGroup+GroupButton", "buttonID", Str, isStatic: false, isPublic: true);
                c.Field("ButtonSpriteGroup+GroupButton", "button", "UnityEngine.UI.Button", isStatic: false, isPublic: true);
                c.Field("ButtonSpriteGroup+GroupButton", "activeSprite", "UnityEngine.Sprite", isStatic: false, isPublic: true);
                c.Field("ButtonSpriteGroup+GroupButton", "inactiveSprite", "UnityEngine.Sprite", isStatic: false, isPublic: true);
                c.Field("HoverIcon", "icon", "UnityEngine.UI.Graphic", isStatic: false, isPublic: true);
            });
        }

        // ---------- Fire trucks: routes of the traffic network, lots, roads ----------

        [Fact]
        public void FireTrucks_RouteMembersOfTheTrafficNetworkExist()
        {
            WithGame("Fire trucks: the route along the roads, the curves of the lanes and their speeds", c =>
            {
                c.Method("TrafficNetwork", "PathfindLots", isStatic: false, isPublic: true, returnType: "UnityEngine.Vector2Int[]",
                    "LotData", "LotData", "System.Byte", "System.Nullable<System.Boolean>", Bool);
                c.Method("TrafficNetwork", "GetConnectionDistance", isStatic: false, isPublic: true, returnType: Single,
                    "UnityEngine.Vector2Int", "System.Boolean&", "UnityEngine.Vector2Int");
                c.Method("TrafficNetwork", "GetBezierToOtherEnd", isStatic: false, isPublic: true, returnType: "BezierPath",
                    "UnityEngine.Vector2Int", "UnityEngine.Vector2Int");
                c.Method("TrafficNetwork", "LanePercent", isStatic: true, isPublic: true, returnType: Single, "UnityEngine.Vector2Int", Single);
                c.Field("TrafficNetwork", "roadDrivingSpeeds", "System.Single[]", isStatic: true, isPublic: true);
                c.Field("BezierPath", "p0", "Unity.Mathematics.float3", isStatic: false, isPublic: true);
                c.Field("BezierPath", "p1", "Unity.Mathematics.float3", isStatic: false, isPublic: true);
                c.Field("BezierPath", "p2", "Unity.Mathematics.float3", isStatic: false, isPublic: true);
                c.Field("BezierPath", "p3", "Unity.Mathematics.float3", isStatic: false, isPublic: true);
                c.Field("LotData", "accessSplinePercent", Single, isStatic: false, isPublic: true);
                c.Field("LotUnit", "lostRoadAccess", Bool, isStatic: false, isPublic: true);
                c.Field("RoadManager", "_", "RoadManager", isStatic: true, isPublic: true);
                c.Method("RoadManager", "GetRoad", isStatic: false, isPublic: true, returnType: "SplineComputer", Int);
            });
        }

        [Fact]
        public void FireTrucks_TrafficManagerSirenVehicleTypesAndServiceVehiclesExist()
        {
            WithGame("Fire trucks: the siren of the game, the vehicle types of the traffic and the vehicle that a lot of a service gets", c =>
            {
                c.Field("TrafficManager", "_", "TrafficManager", isStatic: true, isPublic: true);
                c.Field("TrafficManager", "siren", "UnityEngine.AudioSource", isStatic: false, isPublic: true);
                c.Field("TrafficManager", "agentTypes", "TrafficAgentType[]", isStatic: false, isPublic: true);
                c.Field("TrafficAgentType", "carPrefab", "UnityEngine.GameObject", isStatic: false, isPublic: true);
                c.Method("TrafficManager", "ServiceVehicleAgentType", isStatic: true, isPublic: true, returnType: "System.Byte", "LotUnit");
                // Fire is a service estate. ServiceVehicleAgentType has a case for EDU, HOS, POL and WAS only: for FIR it gives 255 (no vehicle).
                c.EnumValue("EstateType", "FIR", 12);
            });
        }

        [Fact]
        public void FireTrucks_CameraForTheDistanceOfTheTrucks_Exists()
        {
            WithGame("Fire trucks: the camera of the city, from which the trucks far away are not shown", c =>
            {
                c.Field("Metropolis_Camera", "cam", "UnityEngine.Camera", isStatic: true, isPublic: true);
            });
        }

        // ---------- One overload per patched method (Harmony finds it by name) ----------

        [Theory]
        [InlineData("DataConverter", "PackLots")]
        [InlineData("DataManager", "RebuildLots")]
        [InlineData("SGModManager", "BuildVanillaIDs")]
        [InlineData("VPIGCatalog", "Build")]
        [InlineData("MainInterface", "ServiceIcon")]
        [InlineData("Overlays", "GetBuildingBar")]
        [InlineData("VPIGBuildingRecordBuilder", "ResolveColor")]
        [InlineData("VPIGBuildingRecordBuilder", "ResolveWeathering")]
        [InlineData("Economy", "DevelopLot")]
        [InlineData("LotParking", "ReadParkingTiles")]
        [InlineData("LotParking", "DesignSurfaceParking")]
        [InlineData("VPIGPropManager", "Register")]
        public void PatchedMethod_HasExactlyOneOverloadWithThatName(string typeName, string methodName)
        {
            WithGame("Patches P1 to P9: the patched method is found by name", c =>
            {
                c.ExactlyOneOverload(typeName, methodName);
            });
        }

        [Fact]
        public void WhenTheGameIsMissingTheTestsSayWhy()
        {
            // Always passes: it only writes the state to the output.
            output.WriteLine(GameAssembly.Get() == null ? GameAssembly.SkipMessage() : "Game assembly loaded from " + GameAssembly.ManagedDir);
            Assert.NotNull(GameAssembly.ManagedDir);
        }
    }
}
