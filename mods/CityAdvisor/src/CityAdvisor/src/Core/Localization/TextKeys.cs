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
        public const string PanelClearFilter = Prefix + "panel.clearFilter";
        public const string PanelShowMore = Prefix + "panel.showMore";
        public const string ZoneHide = Prefix + "zone.hide";   // CD3i: "Hide places", the button that closes the places of a class
        public const string ZoneWaitGame = Prefix + "zone.block.waitGame";   // CD3m: the read waits for the game to run
        public const string PanelKeepFilter = Prefix + "panel.keepFilter";
        public const string PanelKeepFilterTooltip = Prefix + "panel.keepFilterTooltip";
        public const string TabProblems = Prefix + "tab.problems";
        public const string TabBuildings = Prefix + "tab.buildings";
        public const string ProblemsNone = Prefix + "problems.none";
        public const string ProblemsWatch = Prefix + "problems.watch";

        /// <summary>1.6.0 §1.9.3: the first row of the problems list while the game warms up (its data is not yet real).</summary>
        public const string ProblemsReading = Prefix + "problems.reading";

        /// <summary>1.6.0 §1.9.3: the row that says the game is still measuring the traffic (the bus-line advice waits for it).</summary>
        public const string ProblemsTraffic = Prefix + "problems.traffic";
        public const string CardHomesAtRisk = Prefix + "card.homesAtRisk";
        public const string CardHomesAtRiskOne = CardHomesAtRisk + HealthKeys.OneSuffix;
        public const string CardGameAlerts = Prefix + "card.gameAlerts";

        // Detail box
        public const string DetailEmpty = Prefix + "detail.empty";
        public const string DetailUsers = Prefix + "detail.users";
        public const string DetailWorkers = Prefix + "detail.workers";
        public const string DetailProblem = Prefix + "detail.problem";
        public const string DetailSolution = Prefix + "detail.solution";
        public const string DetailNetwork = Prefix + "detail.network";

        // "If you do nothing": the consequence line of a card (AdviceTexts.Consequence, ProblemKeys.Consequence)
        public const string DetailConsequence = Prefix + "detail.consequence";
        public const string ConsequenceFull = Prefix + "consequence.full";
        public const string ConsequenceFullEducation = Prefix + "consequence.full.education";
        public const string ConsequenceFullHealth = Prefix + "consequence.full.health";
        public const string ConsequenceFullSecurity = Prefix + "consequence.full.security";
        public const string ConsequenceFillingSoon = Prefix + "consequence.fillingSoon";
        public const string ConsequenceFewWorkers = Prefix + "consequence.fewWorkers";
        public const string ConsequenceNoWorkers = Prefix + "consequence.noWorkers";
        public const string ConsequenceNetwork = Prefix + "consequence.network";
        public const string ConsequenceExpenses = Prefix + "consequence.expenses";
        public const string ConsequenceBusFleetShort = Prefix + "consequence.busFleetShort";
        public const string ConsequenceFinanceNegative = Prefix + "consequence.finance.negative";
        public const string ConsequenceFinanceNegativeNow = Prefix + "consequence.finance.negativeNow";
        public const string ConsequenceFinanceDebt = Prefix + "consequence.finance.debt";
        public const string ConsequenceDemandAbandon = Prefix + "consequence.demand.abandon";
        public const string ConsequenceDemandMax = Prefix + "consequence.demand.max";
        public const string ConsequenceAlertJobs = Prefix + "consequence.alert.jobs";
        public const string ConsequenceAlertWorkers = Prefix + "consequence.alert.workers";
        public const string ConsequenceAlertParking = Prefix + "consequence.alert.parking";
        public const string ConsequenceAlertAccess = Prefix + "consequence.alert.access";
        public const string ConsequenceAlertFlood = Prefix + "consequence.alert.flood";
        public const string ConsequenceCrime = Prefix + "consequence.crime";
        public const string ConsequenceHealth = Prefix + "consequence.health";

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
        public const string ScanFailedNotice = Prefix + "notice.scanFailed";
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
        public const string ChipCount = Prefix + "chip.count";
        public const string KindElementary = Prefix + "kind.elementary";
        public const string KindHighSchool = Prefix + "kind.highSchool";
        public const string KindUniversity = Prefix + "kind.university";
        public const string MarkerTooltip = Prefix + "marker.tooltip";
        public const string MarkerLevelCritical = Prefix + "marker.level.critical";
        public const string MarkerLevelWarning = Prefix + "marker.level.warning";
        public const string MarkerLevelWatch = Prefix + "marker.level.watch";
        public const string MarkerLevelOk = Prefix + "marker.level.ok";
        public const string RingsToggle = Prefix + "rings.toggle";
        public const string RingsTooltip = Prefix + "rings.tooltip";
        public const string DetailBeyondTooltip = Prefix + "detail.beyondTooltip";
        public const string DetailCityWide = Prefix + "detail.cityWide";
        public const string DetailMoreLots = Prefix + "detail.moreLots";

        /// <summary>Prefix of the category names: cityadvisor.category.&lt;key&gt;.</summary>
        public const string CategoryPrefix = Prefix + "category.";

        // Bus depots and nature
        public const string DetailBuses = Prefix + "detail.buses";
        public const string ValueBusesInUse = Prefix + "value.busesInUse";
        public const string PanelBuses = Prefix + "panel.buses";
        public const string DetailBusesFree = Prefix + "detail.busesFree";
        public const string DetailBusesCity = Prefix + "detail.busesCity";
        public const string DetailBusesCityFree = Prefix + "detail.busesCityFree";
        public const string DetailBusesMissing = Prefix + "detail.busesMissing";
        public const string CardNatureBelow = Prefix + "card.natureBelow";
        public const string CardNatureHelp = Prefix + "card.natureHelp";
        public const string NatureTooltip = Prefix + "map.natureTooltip";

        // Transit lines (v8.2)
        public const string LegendTitle = Prefix + "legend.title";
        public const string LegendLine = Prefix + "legend.line";
        // 2.3.0 §4.3: the bus guide's step texts (the card of the guide)
        public const string GuideLanes = Prefix + "guide.lanes";
        public const string GuideToStop = Prefix + "guide.toStop";
        public const string GuideDrag = Prefix + "guide.drag";
        public const string GuideDone = Prefix + "guide.done";
        public const string LegendNumbers = Prefix + "legend.numbers";
        public const string LegendNoStats = Prefix + "legend.noStats";
        public const string LegendMoney = Prefix + "legend.money";
        public const string LegendMoneyNeed = Prefix + "legend.moneyNeed";
        public const string LegendMoneyFree = Prefix + "legend.moneyFree";
        public const string LegendMoneyTotal = Prefix + "legend.moneyTotal";

        // Map layers in the options window (v8.2)
        public const string ConfigMapLayers = Prefix + "config.mapLayers";
        public const string LayerLines = Prefix + "layer.lines";
        public const string LayerStops = Prefix + "layer.stops";
        public const string LayerVehiclesOff = Prefix + "layer.vehiclesOff";
        public const string LayerNatureSources = Prefix + "layer.natureSources";
        public const string LayerLowNature = Prefix + "layer.lowNature";

        // Vehicles on the map (v8.4)
        public const string ConfigFleets = Prefix + "config.fleets";
        public const string LayerFleetShow = Prefix + "layer.fleetShow";
        public const string LayerFleetParked = Prefix + "layer.fleetParked";
        public const string LayerFleetAllView = Prefix + "layer.fleetAllView";
        public const string FleetBus = Prefix + "fleet.bus";
        public const string FleetSchoolBus = Prefix + "fleet.schoolBus";
        public const string FleetAmbulance = Prefix + "fleet.ambulance";
        public const string FleetGarbage = Prefix + "fleet.garbage";
        public const string FleetPolice = Prefix + "fleet.police";
        public const string FleetGroupBus = Prefix + "fleet.group.bus";
        public const string FleetGroupSchoolBus = Prefix + "fleet.group.schoolBus";
        public const string FleetGroupAmbulance = Prefix + "fleet.group.ambulance";
        public const string FleetGroupGarbage = Prefix + "fleet.group.garbage";
        public const string FleetGroupPolice = Prefix + "fleet.group.police";
        public const string FleetLine = Prefix + "fleet.line";
        public const string FleetMoving = Prefix + "fleet.moving";
        public const string FleetAtStop = Prefix + "fleet.atStop";
        public const string FleetWaiting = Prefix + "fleet.waiting";
        public const string FleetParked = Prefix + "fleet.parked";
        public const string FleetTooltip = Prefix + "fleet.tooltip";
        public const string DetailFleet = Prefix + "detail.fleet";
        public const string DetailFleetGarbage = Prefix + "detail.fleetGarbage";
        public const string DetailFleetGame = Prefix + "detail.fleetGame";
        // Vehicle card and follow (v8.5)
        public const string FleetCardTitle = Prefix + "fleet.cardTitle";
        public const string FleetOnRoad = Prefix + "fleet.onRoad";
        public const string FleetCardState = Prefix + "fleet.cardState";
        public const string FleetFollow = Prefix + "fleet.follow";
        public const string FleetUnfollow = Prefix + "fleet.unfollow";
        public const string FleetEndParked = Prefix + "fleet.endParked";
        public const string FleetEndGone = Prefix + "fleet.endGone";

        // 1.8.0: fire trucks of another mod, burned lots, what's new
        public const string FleetFire = Prefix + "fleet.fire";
        public const string FleetGroupFire = Prefix + "fleet.group.fire";
        public const string FleetOnScene = Prefix + "fleet.onScene";
        public const string FleetReturning = Prefix + "fleet.returning";
        public const string FleetEndReturned = Prefix + "fleet.endReturned";
        public const string ChipOnScene = Prefix + "card.chipOnScene";
        public const string CardToFire = Prefix + "card.toFire";
        public const string DetailFleetOut = Prefix + "detail.fleetOut";
        public const string DetailFleetOutOnly = Prefix + "detail.fleetOutOnly";
        public const string DetailAreaFireNote = Prefix + "detail.areaFireNote";
        public const string LotEventTitle = Prefix + "lotEvent.title";
        public const string LotEventBurning = Prefix + "lotEvent.burning";
        public const string LotEventDamaged = Prefix + "lotEvent.damaged";
        public const string LotEventHeld = Prefix + "lotEvent.held";
        public const string LotEventHeldFix = Prefix + "lotEvent.heldFix";
        public const string LotEventLandValue = Prefix + "lotEvent.landValue";
        public const string LotEventValueTitle = Prefix + "lotEvent.valueTitle";   // 1.8.1
        public const string WhatsNewV181KeysTitle = Prefix + "whatsnew.v181.keys.title";   // 1.8.1
        public const string WhatsNewV181KeysBody = Prefix + "whatsnew.v181.keys.body";
        public const string WhatsNewV220StoryTitle = Prefix + "whatsnew.v220.story.title";   // 2.2.0
        public const string WhatsNewV220StoryBody = Prefix + "whatsnew.v220.story.body";
        public const string WhatsNewV270AchievementsTitle = Prefix + "whatsnew.v270.achievements.title";   // 2.7.0: achievements, and private schools on the map
        public const string WhatsNewV270AchievementsBody = Prefix + "whatsnew.v270.achievements.body";
        public const string WhatsNewV260ZonesTitle = Prefix + "whatsnew.v260.zones.title";   // 2.6.0: where to zone, and the parks
        public const string WhatsNewV260ZonesBody = Prefix + "whatsnew.v260.zones.body";
        public const string WhatsNewV251TransitTitle = Prefix + "whatsnew.v251.transit.title";   // 2.5.1: ferries and cable cars
        public const string WhatsNewV251TransitBody = Prefix + "whatsnew.v251.transit.body";
        public const string WhatsNewV240FerryTitle = Prefix + "whatsnew.v240.ferry.title";   // 2.4.0: the ferry lines
        public const string WhatsNewV240FerryBody = Prefix + "whatsnew.v240.ferry.body";
        public const string WhatsNewV250PaperTitle = Prefix + "whatsnew.v250.paper.title";   // 2.5.0: the yearly newspaper
        public const string WhatsNewV250PaperBody = Prefix + "whatsnew.v250.paper.body";
        public const string WhatsNewV230GuideTitle = Prefix + "whatsnew.v230.guide.title";   // 2.3.0: the bus guide card
        public const string WhatsNewV230GuideBody = Prefix + "whatsnew.v230.guide.body";
        public const string WhatsNewV221MouseTitle = Prefix + "whatsnew.v221.mouse.title";   // 2.2.1
        public const string WhatsNewV221MouseBody = Prefix + "whatsnew.v221.mouse.body";
        public const string WhatsNewV210BusTitle = Prefix + "whatsnew.v210.bus.title";   // 2.1.0
        public const string WhatsNewV210BusBody = Prefix + "whatsnew.v210.bus.body";
        public const string WhatsNewV210ChartsTitle = Prefix + "whatsnew.v210.charts.title";
        public const string WhatsNewV210ChartsBody = Prefix + "whatsnew.v210.charts.body";
        public const string WhatsNewV210PrivateTitle = Prefix + "whatsnew.v210.private.title";
        public const string WhatsNewV210PrivateBody = Prefix + "whatsnew.v210.private.body";
        public const string WhatsNewV200LookTitle = Prefix + "whatsnew.v200.look.title";   // 2.0.0
        public const string WhatsNewV200LookBody = Prefix + "whatsnew.v200.look.body";
        public const string WhatsNewV200IconsTitle = Prefix + "whatsnew.v200.icons.title";
        public const string WhatsNewV200IconsBody = Prefix + "whatsnew.v200.icons.body";
        public const string WhatsNewV200FirstBody = Prefix + "whatsnew.v200.first.body";   // Its title is PanelDoFirst
        public const string WhatsNewV190FoldTitle = Prefix + "whatsnew.v190.fold.title";   // 1.9.0 A (main card)
        public const string WhatsNewV190FoldBody = Prefix + "whatsnew.v190.fold.body";
        public const string WhatsNewV190ToolbarTitle = Prefix + "whatsnew.v190.toolbar.title";   // 1.9.0 C
        public const string WhatsNewV190ToolbarBody = Prefix + "whatsnew.v190.toolbar.body";
        public const string WhatsNewV190F1Title = Prefix + "whatsnew.v190.f1.title";   // 1.9.0 D
        public const string WhatsNewV190F1Body = Prefix + "whatsnew.v190.f1.body";
        public const string WhatsNewV180TrucksTitle = Prefix + "whatsnew.v180.trucks.title";
        public const string WhatsNewV180TrucksBody = Prefix + "whatsnew.v180.trucks.body";

        // Vehicle card (SPEC v8.5, 1c): state chips, row labels and values, buttons
        public const string ChipOnRoad = Prefix + "card.chipOnRoad";
        public const string ChipStopped = Prefix + "card.chipStopped";
        public const string ChipAtStop = Prefix + "card.chipAtStop";
        public const string ChipParked = Prefix + "card.chipParked";
        public const string CardOwner = Prefix + "card.owner";
        public const string CardStatus = Prefix + "card.status";
        public const string CardOnDuty = Prefix + "card.onDuty";
        public const string CardSpeed = Prefix + "card.speed";
        public const string CardKmh = Prefix + "card.kmh";
        public const string CardLine = Prefix + "card.line";
        public const string CardReturning = Prefix + "card.returning";
        public const string CardLineRiders = Prefix + "card.lineRiders";
        public const string CardPerBus = Prefix + "card.perBus";
        public const string CardPerBusValue = Prefix + "card.perBusValue";
        public const string CardBusesOnLine = Prefix + "card.busesOnLine";
        public const string CardLineSpeed = Prefix + "card.lineSpeed";
        public const string CardLineBalance = Prefix + "card.lineBalance";
        public const string CardLineFree = Prefix + "card.lineFree";
        public const string CardPercent = Prefix + "card.percent";
        public const string CardDestination = Prefix + "card.destination";
        public const string CardDistance = Prefix + "card.distance";
        public const string CardGoDestination = Prefix + "card.goDestination";
        public const string CardShowRoute = Prefix + "card.showRoute";
        public const string CardHideRoute = Prefix + "card.hideRoute";
        public const string CardTrashPiles = Prefix + "card.trashPiles";
        public const string CardWasteLoad = Prefix + "card.wasteLoad";
        public const string DetailFleetStaff = Prefix + "detail.fleetStaff";

        // SPEC v8.8: destination name fallback and the list of active vehicles in the Buildings tab
        public const string CardBuilding = Prefix + "card.building";
        public const string FleetListTitle = Prefix + "fleetList.title";
        public const string FleetListNone = Prefix + "fleetList.none";
        public const string FleetListDestination = Prefix + "fleetList.destination";
        public const string FleetListMore = Prefix + "fleetList.more";

        // Panel (SPEC v8.5, 2 and 5)
        public const string PanelIconsTooltip = Prefix + "panel.iconsTooltip";
        public const string PanelHeaderProblems = Prefix + "panel.header.problems";
        public const string FocusBar = Prefix + "focus.bar";
        public const string MoneyCash = Prefix + "money.cash";
        public const string MoneyLoan = Prefix + "money.loan";
        public const string MoneyNo = Prefix + "money.no";
        public const string MoneyMonthly = Prefix + "money.monthly";
        public const string MoneyMonthsAfter = Prefix + "money.monthsAfter";
        /// <summary>1.3.0: the monthly cost alone, while the balance of the game is not confirmed (from a load until the first new month).</summary>
        public const string MoneyMonthlyOnly = Prefix + "money.monthlyOnly";
        public const string MoneyFirst = Prefix + "money.first";

        // Buildings that are off: switch them on before you build (1.3.0)
        public const string SwitchOnFirstNoCost = Prefix + "switchOn.firstNoCost";
        public const string SwitchOnDepots = Prefix + "switchOn.depots";
        public const string HealthPartHospitalsOff = Prefix + "health.part.hospitalsOff";
        public const string SwitchOnLater = Prefix + "switchOn.later";
        public const string SwitchOnOneHospital = Prefix + "switchOn.oneHospital";
        public const string SwitchOnOne = Prefix + "switchOn.one";
        public const string SwitchOnMore = Prefix + "switchOn.more";
        public const string SwitchOnMoreHospitals = Prefix + "switchOn.moreHospitals";
        /// <summary>1.3.0: the same steps when the monthly balance is already negative.</summary>
        public const string SwitchOnMoreNegative = Prefix + "switchOn.more.negative";
        public const string SwitchOnMoreHospitalsNegative = Prefix + "switchOn.moreHospitals.negative";
        public const string SwitchOnNegative = Prefix + "switchOn.negative";
        public const string CrimeWhyPoliceOff = Prefix + "crime.why.policeOff";
        public const string HealthFixImproveNear = Prefix + "health.fix.improveNear";
        public const string HealthFixImproveWhy = Prefix + "health.fix.improveWhy";
        public const string CardNoMoney = Prefix + "card.noMoney";
        public const string CardMoneyRisk = Prefix + "card.moneyRisk";
        public const string FocusExit = Prefix + "focus.exit";
        public const string FocusCardOff = Prefix + "focus.cardOff";
        public const string FocusBarAll = Prefix + "focus.barAll";
        /// <summary>1.6.0 §1.4: the focus waits while its line settles after an edit. No placeholders.</summary>
        public const string FocusReading = Prefix + "focus.reading";
        /// <summary>1.6.0 §1.4: the focus closed because its card is no longer needed. No placeholders.</summary>
        public const string FocusGone = Prefix + "focus.gone";
        public const string CityAlertsMapAll = Prefix + "city.alerts.mapAll";
        public const string ModeServicesBadge = Prefix + "mode.services.badge";
        public const string PanelHeaderHelp = Prefix + "panel.header.help";
        public const string ToolbarTooltipCount = Prefix + "toolbar.tooltipCount";
        public const string ProblemsCity = Prefix + "problems.city";
        public const string ProblemsServices = Prefix + "problems.services";
        public const string CardFirst = Prefix + "card.first";
        public const string ModeCityBadge = Prefix + "mode.city.badge";
        public const string CityAlertsTitle = Prefix + "city.alerts.title";
        public const string CityAlertsNone = Prefix + "city.alerts.none";
        public const string CityAlertsShow = Prefix + "city.alerts.show";
        public const string CityAlertsOpen = Prefix + "city.alerts.open";
        public const string ActionCityGoal = Prefix + "action.cityGoal";
        public const string PanelHeaderCritical = Prefix + "panel.headerCritical";
        public const string PanelHeaderWarning = Prefix + "panel.headerWarning";
        public const string PanelHeaderWatch = Prefix + "panel.headerWatch";
        public const string PanelNoServices = Prefix + "panel.noServices";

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
        public const string InsightExpensiveSave = Prefix + "insight.expensiveSave";
        public const string FixLowBuildingBudgetCost = Prefix + "fix.lowBuildingBudgetCost";
        public const string FixLowBuildingBudgetGroup = Prefix + "fix.lowBuildingBudgetGroup";
        public const string CostLabel = Prefix + "cost.label";
        public const string CostValue = Prefix + "cost.value";
        public const string CardFullNow = Prefix + "card.fullNow";
        public const string CauseFillingSoon = Prefix + "cause.fillingSoon";   // Also ProblemKeys.Cause(FillingSoon)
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
        public const string ConfigTextSize = Prefix + "config.textSize";
        public const string ConfigTextSizeValue = Prefix + "config.textSizeValue";
        public const string ConfigTextSizeReset = Prefix + "config.textSizeReset";
        public const string ActionShowHomes = Prefix + "action.showHomes";
        public const string ActionGoHome = Prefix + "action.goHome";
        public const string ActionShowHomesTooltip = Prefix + "action.showHomesTooltip";
        public const string ActionShowBuildings = Prefix + "action.showBuildings";
        public const string ActionGoBuilding = Prefix + "action.goBuilding";
        public const string ActionShowPlacesTooltip = Prefix + "action.showPlacesTooltip";
        public const string ActionShowLine = Prefix + "action.showLine";
        public const string ActionShowStreets = Prefix + "action.showStreets";

        /// <summary>1.6.0 §1.4: the button of a bus lane card that marks its junction ("Show the junction"). No placeholders.</summary>
        public const string ActionShowJunction = Prefix + "action.showJunction";

        /// <summary>1.6.0 §1.4: the button of a slow line card that marks its streets ("Show streets (N)"). {0} the number of streets.</summary>
        public const string ActionShowLossStreets = Prefix + "action.showLossStreets";

        /// <summary>1.5.0 P4: the button of the bus lane corridor card that marks its streets ("Show the streets").</summary>
        public const string ActionShowCorridorStreets = Prefix + "action.showCorridorStreets";

        /// <summary>1.5.0 P5: marks the old part of a detour in red and the new part in green.</summary>
        public const string ActionShowDetour = Prefix + "action.showDetour";

        public const string ActionGoStop = Prefix + "action.goStop";

        /// <summary>2.3.0 §8.2: the button that opens the game's lane editor from a bus lane card. Short: the button is narrow. The game's name of the tool is in its tooltip.</summary>
        public const string ActionOpenTool = Prefix + "action.openTool";
        public const string ActionShowHomesStops = Prefix + "action.showHomesStops";
        public const string MapAffectedHome = Prefix + "map.affectedHome";
        public const string MapAffectedBuilding = Prefix + "map.affectedBuilding";
        public const string MapAffectedShop = Prefix + "map.affectedShop";
        public const string MapAffectedOffice = Prefix + "map.affectedOffice";
        public const string MapAffectedIndustry = Prefix + "map.affectedIndustry";
        public const string MapAffectedStreet = Prefix + "map.affectedStreet";
        public const string MapAffectedStop = Prefix + "map.affectedStop";
        public const string MapAffectedJunction = Prefix + "map.affectedJunction";
        public const string ConfigResetIcon = Prefix + "config.resetIcon";
        public const string ConfigResetAll = Prefix + "config.resetAll";
        public const string ConfigResetConfirm = Prefix + "config.resetConfirm";
        public const string ConfigResetYes = Prefix + "config.resetYes";
        public const string ConfigResetNo = Prefix + "config.resetNo";
        public const string ConfigTooltip = Prefix + "config.tooltip";
        public const string ConfigRuleMods = Prefix + "config.ruleMods";
        public const string ConfigRuleModsTooltip = Prefix + "config.ruleMods.tooltip";
        public const string ConfigKeys = Prefix + "config.keys";
        public const string ConfigKeyClash = Prefix + "config.keyClash";
        public const string KeyNoticeTitle = Prefix + "keyNotice.title";   // 1.8.1
        public const string OtherModsTitle = Prefix + "otherMods.title";
        public const string OtherModsNote = Prefix + "otherMods.note";
        public const string OtherModsRow = Prefix + "otherMods.row";

        /// <summary>2.1.0: the private schools list.</summary>
        public const string PrivateTitle = Prefix + "private.title";
        public const string PrivateNote = Prefix + "private.note";
        public const string PrivateRow = Prefix + "private.row";
        public const string PrivateWaiting = Prefix + "private.waiting";
        public const string PrivateWaitingOther = Prefix + "private.waitingOther";
        public const string PrivateMode0 = Prefix + "private.mode0";
        public const string PrivateMode1 = Prefix + "private.mode1";
        public const string PrivateMode2 = Prefix + "private.mode2";
        public const string PrivateRelief = Prefix + "private.relief";

        /// <summary>2.1.0: the 12-month charts of the City tab.</summary>
        public const string ChartTitle = Prefix + "chart.title";
        public const string ChartResidents = Prefix + "chart.residents";
        public const string ChartFlow = Prefix + "chart.flow";
        public const string ChartTaxes = Prefix + "chart.taxes";
        public const string ChartCosts = Prefix + "chart.costs";
        public const string ChartQol = Prefix + "chart.qol";
        public const string ChartAgo = Prefix + "chart.ago";
        public const string ChartNow = Prefix + "chart.now";
        public const string ChartWait = Prefix + "chart.wait";
        public const string HelpCharts = Prefix + "help.charts";

        // Welcome tour (SPEC welcome-tour): window texts and the eight steps
        public const string WelcomeTitle = Prefix + "welcome.title";
        public const string WelcomeStep = Prefix + "welcome.step";
        public const string WelcomeNext = Prefix + "welcome.next";
        public const string WelcomeBack = Prefix + "welcome.back";
        public const string WelcomeSkip = Prefix + "welcome.skip";
        public const string WelcomeDone = Prefix + "welcome.done";
        public const string WelcomeStep1Title = Prefix + "welcome.s1.title";
        public const string WelcomeStep2Title = Prefix + "welcome.s2.title";
        public const string WelcomeStep4Title = Prefix + "welcome.s4.title";
        public const string WelcomeStep5Title = Prefix + "welcome.s5.title";
        public const string WelcomeStep1Body = Prefix + "welcome.s1.body";
        public const string WelcomeStep2Body = Prefix + "welcome.s2.body";
        public const string WelcomeStep4Body = Prefix + "welcome.s4.body";
        public const string WelcomeStep5Body = Prefix + "welcome.s5.body";
        public const string WelcomeStep3Title = Prefix + "welcome.s3.title";
        public const string WelcomeStep3Body = Prefix + "welcome.s3.body";
        public const string ConfigShowTour = Prefix + "config.showTour";

        // Release 1.1.0: capacity bands, the City tab, finances and the payment check
        public const string FixNearlyFullMax = Prefix + "fix.nearlyFullMax";
        public const string FixFullMax = Prefix + "fix.fullMax";
        public const string FixFillingSoonMax = Prefix + "fix.fillingSoonMax";
        public const string FixExpandGain = Prefix + "fix.expandGain";
        public const string FixExpandFinal = Prefix + "fix.expandFinal";
        public const string FixExpandLoan = Prefix + "fix.expandLoan";
        public const string FixExpandNoCash = Prefix + "fix.expandNoCash";
        public const string FixMixedMax = Prefix + "fix.mixedMax";
        public const string ProblemGroupFullest = Prefix + "problem.groupFullest";
        public const string DetailLevel = Prefix + "detail.level";
        public const string DetailStudents = Prefix + "detail.students";
        public const string DetailResidentsServed = Prefix + "detail.residentsServed";
        public const string HelpOverFull = Prefix + "help.overFull";
        public const string StopTitle = Prefix + "stop.title";
        public const string StopBuses = Prefix + "stop.buses";
        public const string StopReach = Prefix + "stop.reach";
        public const string StopMissing = Prefix + "stop.missing";
        public const string LegendCommute = Prefix + "legend.commute";
        public const string LegendShowAll = Prefix + "legend.showAll";
        public const string LegendRowTooltip = Prefix + "legend.rowTooltip";
        public const string CityReading = Prefix + "city.reading";
        public const string BudgetLowerTitle = Prefix + "budget.lower.title";
        public const string BudgetLowerCause = Prefix + "budget.lower.cause";
        public const string BudgetLowerFix = Prefix + "budget.lower.fix";
        public const string HealthFixFunding = Prefix + "health.fix.funding";
        public const string HealthFixSwitchOnFirst = Prefix + "health.fix.switchOnFirst";
        public const string HealthFixSwitchOnThenBuild = Prefix + "health.fix.switchOnThenBuild";
        public const string CityHeadStars = Prefix + "city.head.stars";
        public const string CityHeadFlow = Prefix + "city.head.flow";
        public const string CityVerdictSurplus = Prefix + "city.verdict.surplus";
        public const string CityVerdictDeficit = Prefix + "city.verdict.deficit";
        public const string CityVerdictUrgent = Prefix + "city.verdict.urgent";
        public const string CityTaxCover = Prefix + "city.taxCover";
        public const string CityPulseProductivityLabel = Prefix + "city.pulse.productivityLabel";
        public const string CityPulseFix = Prefix + "city.pulse.fix";
        public const string CityPulseParts = Prefix + "city.pulse.parts";
        public const string DetailArea = Prefix + "detail.area";
        public const string DetailBudget = Prefix + "detail.budget";
        public const string HelpLegend = Prefix + "help.legend";
        public const string HelpCityVerdict = Prefix + "help.city.verdict";
        public const string HelpCityCash = Prefix + "help.city.cash";
        public const string CityHeadPopTip = Prefix + "city.head.popTip";
        public const string CityHeadPopTip12 = Prefix + "city.head.popTip12";
        public const string CityTrendN = Prefix + "city.trendN";
        public const string HelpCityTrendNote = Prefix + "help.city.trendNote";
        public const string HelpCityFlow = Prefix + "help.city.flow";
        public const string HelpCityTax = Prefix + "help.city.tax";
        public const string HelpCityCosts = Prefix + "help.city.costs";
        public const string HelpCityDebt = Prefix + "help.city.debt";
        public const string HelpCityLimit = Prefix + "help.city.limit";
        public const string HelpCityLoan = Prefix + "help.city.loan";
        public const string HelpCityRepayment = Prefix + "help.city.repayment";
        public const string HelpCityInterest = Prefix + "help.city.interest";
        public const string HelpCityReserves = Prefix + "help.city.reserves";
        public const string HelpCityInflation = Prefix + "help.city.inflation";
        public const string HelpCitySpending = Prefix + "help.city.spending";
        public const string HelpCityTaxes = Prefix + "help.city.taxes";
        public const string HelpCityDemand = Prefix + "help.city.demand";
        public const string HelpPulse = Prefix + "help.pulse";
        public const string HelpPulseProductivity = Prefix + "help.pulse.productivity";
        public const string HelpPulseEdulvl = Prefix + "help.pulse.edulvl";
        public const string HelpPulseCol = Prefix + "help.pulse.col";
        public const string HelpPulseQol = Prefix + "help.pulse.qol";
        public const string HelpPulseEnviron = Prefix + "help.pulse.environ";
        public const string HelpPulseInfrast = Prefix + "help.pulse.infrast";
        public const string HelpPulseBcondi = Prefix + "help.pulse.bcondi";
        public const string ModeServices = Prefix + "mode.services";
        public const string ModeCity = Prefix + "mode.city";
        public const string ChipBuses = Prefix + "chip.buses";
        public const string CauseDepotFullFree = Prefix + "cause.depotFullFree";
        public const string CityNoData = Prefix + "city.noData";
        public const string CityStarsTitle = Prefix + "city.stars.title";
        public const string CityStarsAll = Prefix + "city.stars.all";
        public const string CityStarsCheated = Prefix + "city.stars.cheated";
        public const string CityGoalDone = Prefix + "city.goal.done";
        public const string CityGoalMissing = Prefix + "city.goal.missing";
        public const string CityGoalAtLeast = Prefix + "city.goal.atLeast";
        public const string CityGoalAtMost = Prefix + "city.goal.atMost";
        public const string CityTrend3 = Prefix + "city.trend3";
        public const string CityTrend12 = Prefix + "city.trend12";
        public const string CityStarHelps = Prefix + "city.starHelps";
        public const string CityFinanceTitle = Prefix + "city.finance.title";
        public const string CityBalance = Prefix + "city.finance.balance";
        public const string CityCashFlow = Prefix + "city.finance.cashFlow";
        public const string CityTaxRevenue = Prefix + "city.finance.taxRevenue";
        public const string CityServiceCosts = Prefix + "city.finance.serviceCosts";
        public const string CityDebt = Prefix + "city.finance.debt";
        public const string CityDebtValue = Prefix + "city.finance.debtValue";
        public const string CityDebtLimit = Prefix + "city.finance.debtLimit";
        public const string CityLoanRoom = Prefix + "city.finance.loanRoom";
        public const string CityLoanOff = Prefix + "city.finance.loanOff";
        public const string CityRepayment = Prefix + "city.finance.repayment";
        public const string CityRepaymentValue = Prefix + "city.finance.repaymentValue";
        public const string CityInterest = Prefix + "city.finance.interest";
        public const string CityReserves = Prefix + "city.finance.reserves";
        public const string CityInflation = Prefix + "city.finance.inflation";
        public const string CityInflationValue = Prefix + "city.finance.inflationValue";
        public const string CitySpendTitle = Prefix + "city.finance.spending";
        public const string CitySpendParks = Prefix + "city.finance.parks";
        public const string CityTaxTitle = Prefix + "city.finance.taxes";
        public const string CityTaxValue = Prefix + "city.tax.value";
        public const string CityTaxNobody = Prefix + "city.tax.nobody";
        public const string CityTaxLand = Prefix + "city.tax.land";   // 1.9.0 B
        public const string CityTaxLandRate = Prefix + "city.tax.landRate";   // 1.9.0 B: money per lot tile
        public const string CityTaxLandStep = Prefix + "city.tax.landStep";   // 2.7.0 G2: money per 0.1 step of land tax
        public const string CityTaxLandAbove = Prefix + "city.tax.landAbove";   // 2.7.0 G2: cost of the rate above neutral
        public const string CityTaxLowIncome = Prefix + "city.tax.lowIncome";
        public const string CityTaxMiddleIncome = Prefix + "city.tax.middleIncome";
        public const string CityTaxHighIncome = Prefix + "city.tax.highIncome";
        public const string CityTaxBasicRetail = Prefix + "city.tax.basicRetail";
        public const string CityTaxAdvancedRetail = Prefix + "city.tax.advancedRetail";
        public const string CityTaxBasicOffice = Prefix + "city.tax.basicOffice";
        public const string CityTaxAdvancedOffice = Prefix + "city.tax.advancedOffice";
        public const string CityTaxBasicIndustry = Prefix + "city.tax.basicIndustry";
        public const string CityTaxAdvancedIndustry = Prefix + "city.tax.advancedIndustry";
        public const string CityDemandTitle = Prefix + "city.demand.title";
        public const string CityDemandHomes = Prefix + "city.demand.homes";
        public const string CityDemandBusiness = Prefix + "city.demand.business";

        // Demand in plain words (1.3.0, C4)
        public const string DemandHomesRisk = Prefix + "demand.homes.risk";
        public const string DemandHomesRiskDown = Prefix + "demand.homes.riskDown";
        public const string DemandHomesSurplus = Prefix + "demand.homes.surplus";
        public const string DemandHomesMax = Prefix + "demand.homes.max";
        public const string DemandHomesNeed = Prefix + "demand.homes.need";
        public const string DemandJobsRisk = Prefix + "demand.jobs.risk";
        public const string DemandJobsSurplus = Prefix + "demand.jobs.surplus";
        public const string DemandJobsMax = Prefix + "demand.jobs.max";
        public const string DemandJobsNeed = Prefix + "demand.jobs.need";
        public const string DemandBalance = Prefix + "demand.balance";
        public const string DemandRising = Prefix + "demand.rising";
        public const string DemandFalling = Prefix + "demand.falling";
        public const string DemandToward = Prefix + "demand.toward";
        public const string DemandTowardSurplus = Prefix + "demand.towardSurplus";
        public const string DemandTowardBalance = Prefix + "demand.towardBalance";
        public const string DemandNamed = Prefix + "demand.named";
        public const string DemandNamesMore = Prefix + "demand.names.more";
        public const string DemandFixLines = Prefix + "demand.fixLines";
        public const string DemandJoined = Prefix + "demand.joined";
        public const string DemandLines = Prefix + "demand.lines";
        public const string DemandAbandonTitle = Prefix + "demand.abandon.title";
        public const string DemandAbandonFixHomes = Prefix + "demand.abandon.fixHomes";
        public const string DemandAbandonFixHigh = Prefix + "demand.abandon.fixHigh";
        public const string DemandAbandonFixJobs = Prefix + "demand.abandon.fixJobs";
        public const string DemandAbandonFixJobsTax = Prefix + "demand.abandon.fixJobsTax";
        public const string DemandSurplusTitle = Prefix + "demand.surplus.title";
        public const string DemandSurplusFix = Prefix + "demand.surplus.fix";
        public const string DemandMaxTitle = Prefix + "demand.max.title";
        public const string DemandMaxFix = Prefix + "demand.max.fix";
        public const string CityPulseTitle = Prefix + "city.pulse.title";
        public const string CityPracticesTitle = Prefix + "city.practices.title";
        public const string CityPracticesProtect = Prefix + "city.practices.protect";
        public const string CityPracticesRead = Prefix + "city.practices.read";
        public const string CityPracticesStop = Prefix + "city.practices.stop";
        public const string CityPracticesCheck = Prefix + "city.practices.check";
        public const string FinanceBankruptTitle = Prefix + "finance.bankrupt.title";
        public const string FinanceBankruptCause = Prefix + "finance.bankrupt.cause";
        public const string FinanceBankruptFix = Prefix + "finance.bankrupt.fix";
        public const string FinanceBankruptFixTax = Prefix + "finance.bankrupt.fixTax";
        public const string FinanceBankruptFixTaxPart = Prefix + "finance.bankrupt.fixTaxPart";
        public const string FinanceBankruptFixWait = Prefix + "finance.bankrupt.fixWait";
        public const string FinanceNegativeTitle = Prefix + "finance.negative.title";
        public const string FinanceNegativeCause = Prefix + "finance.negative.cause";
        public const string FinanceNegativeCauseNow = Prefix + "finance.negative.causeNow";
        /// <summary>2.7.0 C4: the deficit is covered by the money of other mods.</summary>
        public const string FinanceCovered = Prefix + "finance.covered";
        /// <summary>2.7.0 G3: the raise of the land tax that can help a deficit ("also possible").</summary>
        public const string FinanceLandRaise = Prefix + "finance.landRaise";
        public const string FinanceWithBenefit = Prefix + "finance.withBenefit";   // 2.7.0 rev 1: after the months, when other mods pay part
        /// <summary>2.7.0 G4: the land tax is high and there is spare cash: title, cause and fix.</summary>
        public const string FinanceLandTaxTitle = Prefix + "finance.landTax.title";
        public const string FinanceLandTaxCause = Prefix + "finance.landTax.cause";
        public const string FinanceLandTaxFix = Prefix + "finance.landTax.fix";
        public const string FinanceNegativeNote = Prefix + "finance.negative.note";
        public const string FinanceNegativeFixDebt = Prefix + "finance.negative.fixDebt";
        public const string FinanceNegativeFixDebtRate = Prefix + "finance.negative.fixDebtRate";
        public const string FinanceNegativeFixDebtStop = Prefix + "finance.negative.fixDebtStop";
        public const string FinanceNegativeFixTax = Prefix + "finance.negative.fixTax";
        public const string FinanceNegativeFixTaxPart = Prefix + "finance.negative.fixTaxPart";
        public const string CityVerdictParts = Prefix + "city.verdict.parts";
        public const string FinanceNegativeFix = Prefix + "finance.negative.fix";
        /// <summary>1.3.2 F11: a negative balance in a city with no residents (population 0 read): no tax to raise.</summary>
        public const string FinanceNegativeFixEmpty = Prefix + "finance.negative.fixEmpty";
        public const string FinanceDebtTitle = Prefix + "finance.debt.title";
        public const string FinanceDebtCause = Prefix + "finance.debt.cause";
        public const string FinanceDebtFix = Prefix + "finance.debt.fix";
        public const string FinanceDebtFixRate = Prefix + "finance.debt.fixRate";
        public const string FinanceIdleDebtTitle = Prefix + "finance.idleDebt.title";
        public const string FinanceIdleDebtCause = Prefix + "finance.idleDebt.cause";
        public const string FinanceIdleDebtConsequence = Prefix + "finance.idleDebt.consequence";
        public const string FinanceIdleDebtFix = Prefix + "finance.idleDebt.fix";
        public const string FinanceIdleDebtFixTax = Prefix + "finance.idleDebt.fixTax";
        public const string FinanceIdleTaxTitle = Prefix + "finance.idleTax.title";
        public const string FinanceIdleTaxCause = Prefix + "finance.idleTax.cause";
        public const string FinanceIdleTaxFix = Prefix + "finance.idleTax.fix";
        public const string FinanceIdleTaxFixOne = FinanceIdleTaxFix + HealthKeys.OneSuffix;
        public const string FinanceIdleDebtFixTaxOne = FinanceIdleDebtFixTax + HealthKeys.OneSuffix;
        public const string FinanceIdleFundTitle = Prefix + "finance.idleFund.title";
        public const string FinanceIdleFundCause = Prefix + "finance.idleFund.cause";
        public const string FinanceIdleFundConsequence = Prefix + "finance.idleFund.consequence";
        public const string FinanceIdleFundFix = Prefix + "finance.idleFund.fix";

        /// <summary>1.5.0 P2e: {0} the fund with the money moved in, {1} its gain a month, {2} the rate it earns (% a year, at most 2).</summary>
        public const string FinanceIdleFundGain = Prefix + "finance.idleFund.gain";

        public const string FinanceFundDebtTitle = Prefix + "finance.fundDebt.title";
        public const string FinanceFundDebtCause = Prefix + "finance.fundDebt.cause";
        public const string FinanceFundDebtFix = Prefix + "finance.fundDebt.fix";
        public const string PlanPrice = Prefix + "plan.price";
        public const string PlanPayCash = Prefix + "plan.payCash";
        public const string PlanPayLoan = Prefix + "plan.payLoan";
        public const string PlanPayNo = Prefix + "plan.payNo";

        // Release 1.2.0: areas with low security, goal plans
        public const string CardAtRisk = Prefix + "card.atRisk";
        public const string CardAtRiskOne = CardAtRisk + HealthKeys.OneSuffix;
        public const string CitySecurityTitle = Prefix + "city.security.title";
        public const string CitySecurityTotal = Prefix + "city.security.total";
        public const string HelpCrime = Prefix + "help.crime";
        public const string CityGoalPlan = Prefix + "city.goal.plan";

        // Release 1.2.0, part F: focus band, staff first, game check, parks
        public const string FocusItem = Prefix + "focus.item";
        public const string FocusNameCrime = Prefix + "focus.name.crime";
        public const string FocusNameHealth = Prefix + "focus.name.health";
        public const string FocusNameJobs = Prefix + "focus.name.jobs";
        public const string FocusNameWorkers = Prefix + "focus.name.workers";
        public const string FocusNameLand = Prefix + "focus.name.land";
        public const string FocusNameParking = Prefix + "focus.name.parking";
        public const string FocusNameAccess = Prefix + "focus.name.access";
        public const string FocusNameFlood = Prefix + "focus.name.flood";
        public const string FocusNameExpenses = Prefix + "focus.name.expenses";
        public const string FixStaffFirst = Prefix + "fix.staffFirst";
        public const string FixExpandWaste = Prefix + "fix.expandWaste";
        public const string CauseExpensesStaff = Prefix + "cause.expensesStaff";
        public const string FixExpensesStaff = Prefix + "fix.expensesStaff";
        public const string CardParks = Prefix + "card.parks";
        public const string SettingsMachine = Prefix + "settings.machine";
        public const string NoticeUpdate = Prefix + "notice.update";
        public const string NoticeLayerFailed = Prefix + "notice.layerFailed";
        public const string ContractAlerts = Prefix + "contract.alerts";
        public const string ContractPulse = Prefix + "contract.pulse";
        public const string ContractFleet = Prefix + "contract.fleet";
        public const string ContractExpenses = Prefix + "contract.expenses";
        public const string ContractCrime = Prefix + "contract.crime";
        public const string ContractMenus = Prefix + "contract.menus";
        public const string ContractWealth = Prefix + "contract.wealth";
        public const string ContractClasses = Prefix + "contract.classes";
        public const string ContractStory = Prefix + "contract.story";   // 2.2.0: the household story part (Story)
        public const string CoachDoThis = Prefix + "coach.doThis";
        public const string CoachWhy = Prefix + "coach.why";

        // Release 1.2.1: what is new, theme, NEW chip
        public const string PanelAndMore = Prefix + "panel.andMore";
        public const string WhatsNewTitle = Prefix + "whatsnew.title";
        public const string WhatsNewShow = Prefix + "whatsnew.show";
        public const string WhatsNewTry = Prefix + "whatsnew.try";
        public const string WhatsNewClose = Prefix + "whatsnew.close";
        public const string WhatsNewV130ValueTitle = Prefix + "whatsnew.v130.value.title";
        public const string WhatsNewV130ValueBody = Prefix + "whatsnew.v130.value.body";
        public const string WhatsNewV130MoneyTitle = Prefix + "whatsnew.v130.money.title";
        public const string WhatsNewV130MoneyBody = Prefix + "whatsnew.v130.money.body";
        public const string WhatsNewV131HomeTitle = Prefix + "whatsnew.v131.home.title";
        public const string WhatsNewV131HomeBody = Prefix + "whatsnew.v131.home.body";
        public const string WhatsNewV131RiskTitle = Prefix + "whatsnew.v131.risk.title";
        public const string WhatsNewV131RiskBody = Prefix + "whatsnew.v131.risk.body";
        public const string WhatsNewV132ExpandTitle = Prefix + "whatsnew.v132.expand.title";
        public const string WhatsNewV132ExpandBody = Prefix + "whatsnew.v132.expand.body";
        public const string WhatsNewV140PlansTitle = Prefix + "whatsnew.v140.plans.title";
        public const string WhatsNewV140PlansBody = Prefix + "whatsnew.v140.plans.body";
        public const string WhatsNewV140IconTitle = Prefix + "whatsnew.v140.icon.title";
        public const string WhatsNewV140IconBody = Prefix + "whatsnew.v140.icon.body";
        public const string WhatsNewV141BusTitle = Prefix + "whatsnew.v141.bus.title";
        public const string WhatsNewV141BusBody = Prefix + "whatsnew.v141.bus.body";
        public const string WhatsNewV142RidersTitle = Prefix + "whatsnew.v142.riders.title";
        public const string WhatsNewV142RidersBody = Prefix + "whatsnew.v142.riders.body";
        public const string WhatsNewV142CountsTitle = Prefix + "whatsnew.v142.counts.title";
        public const string WhatsNewV142CountsBody = Prefix + "whatsnew.v142.counts.body";
        public const string WhatsNewV150BusTitle = Prefix + "whatsnew.v150.bus.title";
        public const string WhatsNewV150BusBody = Prefix + "whatsnew.v150.bus.body";
        public const string WhatsNewV150ClassTitle = Prefix + "whatsnew.v150.class.title";
        public const string WhatsNewV150ClassBody = Prefix + "whatsnew.v150.class.body";
        public const string WhatsNewV160ResultTitle = Prefix + "whatsnew.v160.result.title";
        public const string WhatsNewV160ResultBody = Prefix + "whatsnew.v160.result.body";
        public const string WhatsNewV160LotTitle = Prefix + "whatsnew.v160.lot.title";
        public const string WhatsNewV160LotBody = Prefix + "whatsnew.v160.lot.body";
        public const string WhatsNewV170BusinessTitle = Prefix + "whatsnew.v170.business.title";
        public const string WhatsNewV170BusinessBody = Prefix + "whatsnew.v170.business.body";
        public const string WhatsNewV170BusTitle = Prefix + "whatsnew.v170.bus.title";
        public const string WhatsNewV170BusBody = Prefix + "whatsnew.v170.bus.body";
        public const string WhatsNewV171FireTitle = Prefix + "whatsnew.v171.fire.title";
        public const string WhatsNewV171FireBody = Prefix + "whatsnew.v171.fire.body";
        public const string ConfigTheme = Prefix + "config.theme";
        public const string ConfigThemeLight = Prefix + "config.themeLight";
        public const string ConfigThemeDark = Prefix + "config.themeDark";
        public const string NewChip = Prefix + "new.chip";

        // Release 2.0.0: the new look
        public const string PanelDoFirst = Prefix + "panel.doFirst";
        public const string PanelServicesCost = Prefix + "panel.servicesCost";
        public const string PanelBackToProblems = Prefix + "panel.backToProblems";
        public const string CityGoalShowWhy = Prefix + "city.goal.showWhy";
        public const string CityGoalHideWhy = Prefix + "city.goal.hideWhy";
        public const string CityHeadResidentsLabel = Prefix + "city.head.residentsLabel";
        public const string CityHeadCashLabel = Prefix + "city.head.cashLabel";
        public const string CityHeadDebtLabel = Prefix + "city.head.debtLabel";
        public const string ConfigSectionLook = Prefix + "config.sectionLook";
        public const string ConfigSectionMap = Prefix + "config.sectionMap";
        public const string ConfigFleetsVisible = Prefix + "config.fleetsVisible";
    }
}
