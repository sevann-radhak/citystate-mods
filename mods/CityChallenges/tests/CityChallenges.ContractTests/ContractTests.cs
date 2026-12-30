using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Xunit;
using Xunit.Abstractions;

namespace CityChallenges.ContractTests
{
    /// <summary>
    /// The game members that the mod uses now are checked against the installed game
    /// (Assembly-CSharp.dll, loaded by path). When the DLL is not there, every test passes with a message.
    /// </summary>
    public partial class ContractTests
    {
        private const string Str = "System.String";
        private const string Single = "System.Single";
        private const string Int = "System.Int32";
        private const string Bool = "System.Boolean";
        private const string Double = "System.Double";
        private const string FloatArray = "System.Single[]";
        private const string IntArray = "System.Int32[]";
        private const string Void = "System.Void";

        private readonly ITestOutputHelper output;

        public ContractTests(ITestOutputHelper output)
        {
            this.output = output;
        }

        /// <summary>Runs the checks when the game is there; otherwise passes with a message.</summary>
        private void WithGame(string feature, System.Action<MemberCheck> checks)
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

        /// <summary>Checks that each member exists on the game type, with any type and any access. Fails once with all the missing names.</summary>
        private static void NeedMembers(string feature, string typeName, params string[] members)
        {
            System.Type type = GameAssembly.TypeOf(typeName);
            Assert.True(type != null, feature + ": the game has no type " + typeName);

            var missing = members
                .Where(name => type.GetMember(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance
                    | BindingFlags.Static | BindingFlags.FlattenHierarchy).Length == 0)
                .ToList();
            Assert.True(missing.Count == 0,
                feature + ": " + typeName + " is missing " + string.Join(", ", missing) + " in the installed game.");
        }

        [Fact]
        public void ModLifecycle_SGCodeModHasTheMethodsTheModOverrides()
        {
            WithGame("Mod lifecycle: the mod is loaded and the city is saved and unloaded", _ =>
            {
                NeedMembers("Mod lifecycle", "SGCodeMod", "OnLoad", "OnSceneReady", "OnLoadData", "OnCityReady",
                    "OnSave", "OnSceneUnloading", "OnSettingsUI");
            });
        }

        [Fact]
        public void ModApi_MonthStartedEventExists()
        {
            WithGame("Monthly checks: the challenges are checked at each month change", c =>
            {
                c.Event("SGModAPI", "MonthStarted", "System.Action", isStatic: true);
            });
        }

        [Fact]
        public void ModApi_EscapeHandlersExist()
        {
            WithGame("Escape key: the window closes before the game menu opens", _ =>
            {
                NeedMembers("Escape key", "SGModAPI", "EscapeHandlers");
            });
        }

        [Fact]
        public void ModApi_ToolButtonAndKeyMethodsExist()
        {
            WithGame("Medal button and window key", c =>
            {
                // Same form as Fire Department, which uses both in the game now.
                c.Method("SGModAPI", "AddToolButton", isStatic: true, isPublic: true, returnType: "UnityEngine.UI.Button",
                    "UnityEngine.Sprite", Str, "UnityEngine.Events.UnityAction");
                c.Method("SGModAPI", "RegisterKey", isStatic: true, isPublic: true, returnType: "SGModKey",
                    "SGCodeMod", Str, Str, "UnityEngine.KeyCode");
            });
        }

        [Fact]
        public void ModApi_NotifyAndLoadSpriteExist()
        {
            WithGame("Notices and the medal pictures", _ =>
            {
                NeedMembers("Notices and pictures", "SGModAPI", "Notify", "LoadSprite");
            });
        }

        [Fact]
        public void ModApi_NotifyTakesTextAndSeconds()
        {
            WithGame("Notices: the text and the time on screen", c =>
            {
                c.Method("SGModAPI", "Notify", isStatic: true, isPublic: true, returnType: "System.Void", Str, Single);
            });
        }

        [Fact]
        public void CityReader_CommonMembers()
        {
            WithGame("City sample: month, population, not ready, statistics, cheated flag, stars", c =>
            {
                c.Field("World", "_", "World", isStatic: true, isPublic: true);
                c.Field("World", "totalMonths", Int, isStatic: false, isPublic: true);
                c.Field("World", "population", Int, isStatic: false, isPublic: true);
                c.Property("World", "cityWarmingUp", Bool, isStatic: true, isPublic: true);
                c.Field("World", "version", Str, isStatic: false, isPublic: true);
                c.Field("StatsUI", "_", "StatsUI", isStatic: true, isPublic: true);
                c.Field("StatsUI", "currentSnapshot", FloatArray, isStatic: false, isPublic: true);
                c.Field("StatsUI", "cheated", Bool, isStatic: false, isPublic: true);
                c.Field("StatsUI", "milestoneStars", Int, isStatic: false, isPublic: true);
            });
        }

        [Fact]
        public void CityReader_BudgetAndParkMembers()
        {
            WithGame("City sample: cash flow, debt, reserves, best park score", c =>
            {
                c.Field("Budget", "_", "Budget", isStatic: true, isPublic: true);
                c.Field("Budget", "monthlyCashFlow", Double, isStatic: false, isPublic: true);
                c.Field("Budget", "debtTotal", Double, isStatic: false, isPublic: true);
                c.Field("Budget", "reservesTotal", Double, isStatic: false, isPublic: true);
                c.Field("Parks", "_", "Parks", isStatic: true, isPublic: true);
                c.Field("Parks", "parks", "System.Collections.Generic.List<Parks+Park>", isStatic: false, isPublic: true);
                c.Field("Parks+Park", "score", Single, isStatic: false, isPublic: true);
                c.Field("Parks+Park", "cells", "System.Collections.Generic.List<System.Int64>", isStatic: false, isPublic: true);
            });
        }

        [Fact]
        public void CityReader_RankingEstateAndLotMembers()
        {
            WithGame("City sample: GDP and HDI rank, middle and upper share, residential tax, floors", c =>
            {
                c.Field("GameRank", "_", "GameRank", isStatic: true, isPublic: true);
                c.Field("GameRank", "cityPosition", IntArray, isStatic: false, isPublic: true);
                c.Field("World", "estateManager", "EstateManager", isStatic: false, isPublic: true);
                c.Method("EstateManager", "Get", isStatic: false, isPublic: true, returnType: "Estate", "EstateType");
                c.Field("Estate", "population", Int, isStatic: false, isPublic: true);
                c.Field("Estate", "taxRate", Single, isStatic: false, isPublic: true);
                c.Field("LotManager", "lots", "LotUnit[]", isStatic: true, isPublic: true);
                c.Field("LotUnit", "data", "LotData", isStatic: false, isPublic: true);
                c.Property("LotUnit", "rci", "RCI", isStatic: false, isPublic: true);
                c.Field("LotData", "state", "LotState", isStatic: false, isPublic: true);
                c.Field("LotData", "residents", Int, isStatic: false, isPublic: true);
                c.Field("LotData", "floorsReal", "System.Byte", isStatic: false, isPublic: true);
            });
        }

        [Fact]
        public void CityReader_EnumValues()
        {
            WithGame("City sample: estate classes, lot state and zone types", c =>
            {
                c.EnumValue("EstateType", "LC", 0);
                c.EnumValue("EstateType", "MC", 1);
                c.EnumValue("EstateType", "UC", 2);
                c.EnumValue("LotState", "Built", 4);
                c.EnumValue("RCI", "R", 0);
                c.EnumValue("RCI", "C", 1);
                c.EnumValue("RCI", "I", 2);
                c.EnumValue("RCI", "O", 3);
            });
        }

        [Fact]
        public void HistoryReader_StatisticsHistoryMembers()
        {
            WithGame("City history: the statistics history of the city, its month count and the value reader", c =>
            {
                c.Field("StatsUI", "history", "CityStatsHistory", isStatic: false, isPublic: true);
                c.Field("CityStatsHistory", "totalRecordedMonths", Int, isStatic: false, isPublic: true);
                c.Field("CityStatsHistory", "data", FloatArray, isStatic: false, isPublic: true);
                c.Method("CityStatsHistory", "GetValue", isStatic: false, isPublic: true, returnType: Single, Int, Int);
                c.Constant("CityStatsHistory", "TOTAL_VARIABLES", 69);
                c.Constant("CityStatsHistory", "MAX_MONTHS", 2400);
            });
        }
            [Fact]
        public void Notices_FireworksBudgetAndToolTipMembers()
        {
            WithGame("Notices and rewards: fireworks for gold medals, the cash prize, the tooltip that a notice must not replace", c =>
            {
                c.Field("Fireworks", "_", "Fireworks", isStatic: true, isPublic: true);
                c.Method("Fireworks", "Launch", isStatic: false, isPublic: true, returnType: Void, Int);
                c.Field("Budget", "_", "Budget", isStatic: true, isPublic: true);
                c.Method("Budget", "AutoLoanAmount", isStatic: true, isPublic: true, returnType: Double);
                c.Method("Budget", "Charge", isStatic: false, isPublic: true, returnType: Void, Double);
                c.Field("ToolTip", "_", "ToolTip", isStatic: true, isPublic: true);
                c.Field("ToolTip", "hovered", "ToolTipTrigger", isStatic: false, isPublic: true);
            });
        }

        [Fact]
        public void Settings_AndKeyMembers()
        {
            WithGame("Options file and the window key", c =>
            {
                NeedMembers("Options file", "SGModSettings", "Load", "Save");
                c.Property("SGCodeMod", "Folder", Str, isStatic: false, isPublic: true);
                c.Property("SGCodeMod", "Name", Str, isStatic: false, isPublic: true);
                c.Property("SGModKey", "Down", Bool, isStatic: false, isPublic: true);
                c.Method("SGModAPI", "LoadSprite", isStatic: true, isPublic: true, returnType: "UnityEngine.Sprite", Str);
            });
        }

        [Fact]
        public void Loc_LanguageMembers()
        {
            WithGame("Texts: the game language and its change event", c =>
            {
                c.Property("Loc", "_", "Loc", isStatic: true, isPublic: true);
                c.Property("Loc", "Language", Str, isStatic: false, isPublic: true);
                c.Event("Loc", "OnLanguageChanged", "System.Action", isStatic: true);
            });
        }

        [Fact]
        public void FollowPanel_CanvasAndScalerMembers()
        {
            WithGame("Follow panel: the canvas above the city, the game's scale, and the screen parts that hide it", c =>
            {
                c.Field("MainInterface", "_", "MainInterface", isStatic: true, isPublic: true);
                c.Field("MainInterface", "alertCanvas", "UnityEngine.Canvas", isStatic: false, isPublic: true);
                c.Field("MainInterface", "uiCanvas", "UnityEngine.Canvas", isStatic: false, isPublic: true);
                c.Field("Raycaster", "_", "Raycaster", isStatic: true, isPublic: true);
                c.Field("Raycaster", "canvasScaler", "UnityEngine.UI.CanvasScaler", isStatic: false, isPublic: true);
            });
        }

        [Fact]
        public void FollowPanel_OptionsPageMembers()
        {
            WithGame("Options page: toggles and the guide button on the game's settings page", c =>
            {
                c.Method("SGModSettingsUI", "AddToggle", isStatic: false, isPublic: true, returnType: "UnityEngine.UI.Toggle",
                    Str, Bool, "System.Action<System.Boolean>");
                c.Method("SGModSettingsUI", "AddButton", isStatic: false, isPublic: true, returnType: "UnityEngine.UI.Button",
                    Str, "System.Action");
            });
        }

        [Fact]
        public void WelcomeGuide_OpeningMembers()
        {
            WithGame("Welcome guide: opens 4 s after the city is on screen, and not while a window of the game is open", c =>
            {
                c.Field("MainInterface", "loadingTime", Single, isStatic: true, isPublic: true);
                c.Field("DataUI", "_", "DataUI", isStatic: true, isPublic: true);
                c.Field("DataUI", "cityApproved", Bool, isStatic: false, isPublic: true);
                c.Field("SGModUIResources", "parent", "UnityEngine.RectTransform", isStatic: false, isPublic: true);
            });
        }

        [Fact]
        public void Window_SGModUIResourcesMembers()
        {
            WithGame("Window: the kit window, its labels, buttons, pictures, lists and rows", c =>
            {
                c.Field("SGModUIResources", "_", "SGModUIResources", isStatic: true, isPublic: true);
                c.Method("SGModUIResources", "CreateWindow", isStatic: false, isPublic: true, returnType: "UnityEngine.RectTransform",
                    Str, Single, Single, "UnityEngine.RectTransform&", "System.Action");
                c.Method("SGModUIResources", "CloseWindow", isStatic: true, isPublic: true, returnType: Void,
                    "UnityEngine.GameObject", "System.Action");
                c.Method("SGModUIResources", "CreateContainer", isStatic: true, isPublic: true, returnType: "UnityEngine.RectTransform",
                    "UnityEngine.Transform", Str, Single, Single, Single, Single);
                c.Method("SGModUIResources", "CreatePanel", isStatic: false, isPublic: true, returnType: "UnityEngine.RectTransform",
                    "UnityEngine.Transform", Single, Single, Single, Single, Bool);
                c.Method("SGModUIResources", "CreateLabel", isStatic: false, isPublic: true, returnType: "TMPro.TextMeshProUGUI",
                    "UnityEngine.Transform", Str, Single, Single, Single, Single, Single, "TMPro.TextAlignmentOptions", Bool);
                c.Method("SGModUIResources", "CreateButton", isStatic: false, isPublic: true, returnType: "UnityEngine.UI.Button",
                    "UnityEngine.Transform", Str, Single, Single, Single, Single, "UnityEngine.Events.UnityAction", Single);
                c.Method("SGModUIResources", "SetButtonColors", isStatic: false, isPublic: true, returnType: Void,
                    "UnityEngine.UI.Button", Bool);
                c.Method("SGModUIResources", "CreateImage", isStatic: false, isPublic: true, returnType: "UnityEngine.UI.Image",
                    "UnityEngine.Transform", "UnityEngine.Sprite", Single, Single, Single, Single);
                c.Method("SGModUIResources", "CreateScrollList", isStatic: false, isPublic: true, returnType: "UnityEngine.UI.ScrollRect",
                    "UnityEngine.Transform", Single, Single, Single, Single, "UnityEngine.RectTransform&", Single);
                c.Method("SGModUIResources", "AddRow", isStatic: true, isPublic: true, returnType: "UnityEngine.RectTransform",
                    "UnityEngine.RectTransform", Single);
            });
        }

        [Fact]
        public void SaveFolder_DataManagerHoldsTheActiveSaveFolder()
        {
            WithGame("Save: the medal file of the previous save is found in the game's save folder", c =>
            {
                c.Field("DataManager", "_", "DataManager", isStatic: true, isPublic: true);
                c.Field("DataManager", "activeSaveFolder", Str, isStatic: false, isPublic: false);
            });
        }

        [Fact]
        public void Paths_BudgetEconomyAndEstateMembers()
        {
            WithGame("City paths: the debt interest, the tax income of this month, the migration, the demand caps and the payment", c =>
            {
                c.Field("Budget", "debtInterest", Double, isStatic: false, isPublic: true);
                c.Field("Budget", "totalTaxRevenue", Double, isStatic: false, isPublic: true);
                c.Method("Budget", "Charge", isStatic: false, isPublic: true, returnType: Void, Double);
                c.Field("World", "economy", "Economy", isStatic: false, isPublic: true);
                c.Field("Economy", "lastLCMigration", Single, isStatic: false, isPublic: true);
                c.Field("Economy", "lastMCMigration", Single, isStatic: false, isPublic: true);
            });
        }

        // The estate class implements a MemoryPack interface: this check needs MemoryPack.dll next to Assembly-CSharp.dll.
        [Fact]
        public void Paths_EstateMembers()
        {
            WithGame("City paths: the tax income, expenses, population and demand of each estate, and adding demand", c =>
            {
                c.Field("World", "estateManager", "EstateManager", isStatic: false, isPublic: true);
                c.Method("EstateManager", "Get", isStatic: false, isPublic: true, returnType: "Estate", "EstateType");
                c.Field("EstateManager", "estates", "Estate[]", isStatic: false, isPublic: true);
                c.Method("EstateManager", "AddDemand", isStatic: false, isPublic: true, returnType: Void, "EstateType", Single);
                c.Field("Estate", "population", Int, isStatic: false, isPublic: true);
                c.Field("Estate", "demand", Single, isStatic: false, isPublic: true);
                c.Field("Estate", "maxDemand", Single, isStatic: false, isPublic: true);
                c.Field("Estate", "taxIncome", Single, isStatic: false, isPublic: true);
                c.Field("Estate", "expenses", Single, isStatic: false, isPublic: true);
            });
        }

        [Fact]
        public void Paths_EstateTypeValues()
        {
            WithGame("City paths: the estate types of the paths (industry, commerce, middle class, education, traffic)", c =>
            {
                c.EnumValue("EstateType", "MC", 1);
                c.EnumValue("EstateType", "BO", 3);
                c.EnumValue("EstateType", "AO", 4);
                c.EnumValue("EstateType", "BR", 5);
                c.EnumValue("EstateType", "AR", 6);
                c.EnumValue("EstateType", "BI", 7);
                c.EnumValue("EstateType", "AI", 8);
                c.EnumValue("EstateType", "EDU", 9);
                c.EnumValue("EstateType", "TRA", 19);
            });
        }

        [Fact]
        public void Paths_TrafficLinesMembers()
        {
            WithGame("City paths: the cost of the transit lines before ticket sales (traffic path)", c =>
            {
                c.Field("TrafficManager", "_", "TrafficManager", isStatic: true, isPublic: true);
                c.Field("TrafficManager", "transitBusLineData", "System.Collections.Generic.List<TransitLineData>", isStatic: false, isPublic: true);
                c.Field("TransitLineData", "totalCost", Single, isStatic: false, isPublic: true);
            });
        }

        [Fact]
        public void Wonders_BudgetBalanceAndPropListMembers()
        {
            WithGame("Wonders: the cash balance, the charge, the prop list that shows the wonder's object, and the content id", c =>
            {
                c.Field("Budget", "balance", Double, isStatic: false, isPublic: true);
                c.Method("Budget", "Charge", isStatic: false, isPublic: true, returnType: Void, Double);
                c.Field("DataManager", "_", "DataManager", isStatic: true, isPublic: true);
                c.Field("DataManager", "allProps", "System.Collections.Generic.List<PropEntry>", isStatic: false, isPublic: true);
                c.Field("PropEntry", "go", "UnityEngine.GameObject", isStatic: false, isPublic: true);
                c.Field("PropEntry", "data", "PropData", isStatic: false, isPublic: true);
                c.Field("PropData", "contentID", Str, isStatic: false, isPublic: true);
            });
        }

        [Fact]
        public void Wonders_1_7_UnlockAndCityMembers()
        {
            WithGame("City 1.7: debt share, power and water reliability, bus lines, abandoned lots", c =>
            {
                c.Property("Budget", "debtToGdpRatio", Double, isStatic: false, isPublic: true);
                c.Field("PowerWaterWaste", "powerReliability", Single, isStatic: true, isPublic: true);
                c.Field("PowerWaterWaste", "waterReliability", Single, isStatic: true, isPublic: true);
                c.Field("TransitLineData", "users", Int, isStatic: false, isPublic: true);
                c.Method("LotData", "IsAbandoned", isStatic: false, isPublic: true, returnType: Bool);
            });
        }
    }
}
