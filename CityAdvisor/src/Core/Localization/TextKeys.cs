namespace CityAdvisor.src.Core.Localization
{
    /// <summary>
    /// Keys of the user-facing texts that are not tied to one problem.
    /// Every value lives in Loc/&lt;Language&gt;.json. Keys are English identifiers, never text.
    /// </summary>
    public static class TextKeys
    {
        private const string Prefix = "cityadvisor.";

        // Panel
        public const string PanelTitle = Prefix + "panel.title";
        public const string PanelSummary = Prefix + "panel.summary";
        public const string PanelFooter = Prefix + "panel.footer";
        public const string PanelShowingAll = Prefix + "panel.showingAll";
        public const string PanelShowing = Prefix + "panel.showing";
        public const string PanelClearFilter = Prefix + "panel.clearFilter";
        public const string PanelKeepFilter = Prefix + "panel.keepFilter";
        public const string PanelKeepFilterTooltip = Prefix + "panel.keepFilterTooltip";
        public const string TabProblems = Prefix + "tab.problems";
        public const string TabBuildings = Prefix + "tab.buildings";
        public const string ProblemsNone = Prefix + "problems.none";

        // Detail box
        public const string DetailEmpty = Prefix + "detail.empty";
        public const string DetailUsers = Prefix + "detail.users";
        public const string DetailWorkers = Prefix + "detail.workers";
        public const string DetailProblem = Prefix + "detail.problem";
        public const string DetailSolution = Prefix + "detail.solution";
        public const string DetailNoProblem = Prefix + "detail.noProblem";
        public const string DetailNoAction = Prefix + "detail.noAction";
        public const string DetailNetwork = Prefix + "detail.network";

        // Buttons
        public const string ActionView = Prefix + "action.view";
        public const string ActionHide = Prefix + "action.hide";
        public const string ActionGo = Prefix + "action.go";

        // Category cards
        public const string CardNone = Prefix + "card.none";
        public const string CardUsage = Prefix + "card.usage";
        public const string CardNetwork = Prefix + "card.network";
        public const string CardCritical = Prefix + "card.critical";
        public const string CardWarning = Prefix + "card.warning";
        public const string CardOk = Prefix + "card.ok";

        // Values
        public const string ValueRatio = Prefix + "value.ratio";
        public const string ValueWorkers = Prefix + "value.workers";
        public const string ValueNoService = Prefix + "value.noService";

        // Markers and toolbar
        public const string MarkerOn = Prefix + "marker.on";
        public const string MarkerOff = Prefix + "marker.off";
        public const string ToolbarTooltip = Prefix + "toolbar.tooltip";
        public const string BuildingName = Prefix + "building.name";
        public const string BuildingParkFallback = Prefix + "building.parkFallback";

        // Settings page
        public const string SettingsHeader = Prefix + "settings.header";
        public const string SettingsMarkers = Prefix + "settings.markers";
        public const string SettingsLabels = Prefix + "settings.labels";
        public const string SettingsMarkerSize = Prefix + "settings.markerSize";
        public const string SettingsRings = Prefix + "settings.rings";
        public const string SettingsDock = Prefix + "settings.dock";

        // Service areas and rings
        public const string RingsStrength = Prefix + "rings.strength";
        public const string SettingsRingStrength = Prefix + "settings.ringStrength";
        public const string ShowingSub = Prefix + "panel.showingSub";
        public const string DoFirst = Prefix + "panel.doFirst";
        public const string ChipCount = Prefix + "chip.count";
        public const string KindElementary = Prefix + "kind.elementary";
        public const string KindHighSchool = Prefix + "kind.highSchool";
        public const string KindUniversity = Prefix + "kind.university";
        public const string MarkerTooltip = Prefix + "marker.tooltip";
        public const string RingsToggle = Prefix + "rings.toggle";
        public const string RingsTooltip = Prefix + "rings.tooltip";
        public const string DetailServed = Prefix + "detail.served";
        public const string DetailAverageDistance = Prefix + "detail.averageDistance";
        public const string DetailFarthest = Prefix + "detail.farthest";
        public const string DetailBeyond = Prefix + "detail.beyond";
        public const string DetailBeyondTooltip = Prefix + "detail.beyondTooltip";
        public const string ValueLots = Prefix + "value.lots";
        public const string NoticeOldFolder = Prefix + "notice.oldFolder";
        public const string DetailCityWide = Prefix + "detail.cityWide";
        public const string DetailMoreLots = Prefix + "detail.moreLots";
        public const string ValueMeters = Prefix + "value.meters";

        /// <summary>Prefix of the category names: cityadvisor.category.&lt;key&gt;.</summary>
        public const string CategoryPrefix = Prefix + "category.";

        /// <summary>Text that says how many buildings a problem affects.</summary>
        public const string ProblemAffects = Prefix + "problem.affects";

        /// <summary>Fix line used when expansion is possible / not possible.</summary>
        public const string FixOverCapacityExpand = Prefix + "fix.overCapacityExpand";
        public const string FixOverCapacityMax = Prefix + "fix.overCapacityMax";
        public const string FixFundingSuffix = Prefix + "fix.fundingSuffix";

        // Trend, cost and insight (v5)
        public const string TrendLabel = Prefix + "trend.label";
        public const string TrendUnknown = Prefix + "trend.unknown";
        public const string TrendStable = Prefix + "trend.stable";
        public const string TrendFalling = Prefix + "trend.falling";
        public const string TrendRising = Prefix + "trend.rising";
        public const string TrendRisingNow = Prefix + "trend.risingNow";
        public const string InsightExpensive = Prefix + "insight.expensive";
        public const string CostLabel = Prefix + "cost.label";
        public const string CostValue = Prefix + "cost.value";
        public const string CardFullNow = Prefix + "card.fullNow";
        public const string CardFullIn = Prefix + "card.fullIn";
        public const string PanelStaff = Prefix + "panel.staff";
        public const string PanelStaffVacant = Prefix + "panel.staffVacant";
        public const string PanelStaffExtra = Prefix + "panel.staffExtra";
        public const string PanelStaffTooltip = Prefix + "panel.staffTooltip";
        public const string DetailWorkersVacant = Prefix + "detail.workersVacant";
        public const string PanelCostTooltip = Prefix + "panel.costTooltip";
        public const string PanelMonthlyCost = Prefix + "panel.monthlyCost";

        // Sort and filter of the Buildings tab (v5)
        public const string SortLabel = Prefix + "sort.label";
        public const string SortUsage = Prefix + "sort.usage";
        public const string SortCost = Prefix + "sort.cost";
        public const string SortTrend = Prefix + "sort.trend";
        public const string SortName = Prefix + "sort.name";
        public const string FilterLabel = Prefix + "filter.label";
        public const string FilterAll = Prefix + "filter.all";
        public const string FilterProblems = Prefix + "filter.problems";
        public const string FilterFull = Prefix + "filter.full";
        public const string FilterClosed = Prefix + "filter.closed";

        /// <summary>Prefix of the status labels used on building rows.</summary>
        public const string StatusPrefix = Prefix + "status.";

        public const string ConfigTitle = Prefix + "config.title";
        public const string ConfigLanguage = Prefix + "config.language";
        public const string ConfigFollowGame = Prefix + "config.followGame";
        public const string ConfigResetIcon = Prefix + "config.resetIcon";
        public const string ConfigResetAll = Prefix + "config.resetAll";
        public const string ConfigResetConfirm = Prefix + "config.resetConfirm";
        public const string ConfigResetYes = Prefix + "config.resetYes";
        public const string ConfigResetNo = Prefix + "config.resetNo";
        public const string ConfigTooltip = Prefix + "config.tooltip";
    }
}
