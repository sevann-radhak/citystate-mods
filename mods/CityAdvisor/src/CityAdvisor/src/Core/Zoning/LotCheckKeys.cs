using CityAdvisor.src.Core.Localization;

namespace CityAdvisor.src.Core.Zoning
{
    /// <summary>The text keys of the list of a lot (design 4.4, 4.9.5) and of "Ver dónde" (design 4.3, 4.9.8). Pure.</summary>
    public static class LotCheckKeys
    {
        public const string Prefix = "cityadvisor.lotCheck.";
        public const string ZonePrefix = "cityadvisor.zone.";
        public const string Contract = "cityadvisor.contract.lotCheck";

        public const string TitleEmpty = Prefix + "title.empty";
        public const string TitleUp = Prefix + "title.up";
        public const string TitleGrow = Prefix + "title.grow";     // 1.7.0 C4: a business that might grow
        public const string ZoneFloors = Prefix + "zoneFloors";     // 1.7.0 C4: "Floors of the zone: {0} allowed, {1} needed"
        public const string MaxHeight = Prefix + "maxHeight";       // 1.7.0 C4: the sector has no taller building here
        public const string Access = Prefix + "access";
        public const string Utilities = Prefix + "utilities";
        public const string Demand = Prefix + "demand";
        public const string LandMin = Prefix + "landMin";
        public const string LandFit = Prefix + "landFit";
        public const string Wait = Prefix + "wait";
        public const string WaitOk = Prefix + "waitOk";
        public const string Wealth = Prefix + "wealth";
        public const string Allowed = Prefix + "allowed";
        public const string AllowedAny = Prefix + "allowedAny";
        public const string Half = Prefix + "half";
        public const string LandZone = Prefix + "landZone";
        public const string Ok = Prefix + "ok";
        public const string Held = Prefix + "held";                 // 1.7.2: all met, but a mod keeps the lot out of the queue: {0} the mods
        public const string HeldUnnamed = Prefix + "held.unnamed";  // 1.7.2: the same, when no mod name is known

        public const string FixUtilities = Prefix + "fix.utilities";
        public const string FixDemand = Prefix + "fix.demand";
        public const string FixDemandWait = Prefix + "fix.demandWait";
        public const string FixSmaller = Prefix + "fix.smaller";
        public const string FixAllow = Prefix + "fix.allow";
        public const string FixAllowAny = Prefix + "fix.allowAny";
        public const string FixWait = Prefix + "fix.wait";
        public const string FixFloors = Prefix + "fix.floors";
        public const string FixRoad = Prefix + "fix.road";
        public const string FixFlood = Prefix + "fix.flood";
        public const string FixLand = Prefix + "fix.land";
        public const string FixLandHome = Prefix + "fix.landHome";
        public const string FixLandCheap = Prefix + "fix.landCheap";
        public const string FixLandDear = Prefix + "fix.landDear";

        /// <summary>Names of the two utilities in the fix line (the same keys as the category names of the card).</summary>
        public const string Energy = "cityadvisor.category.energy";
        public const string Water = "cityadvisor.category.water";

        public const string ZoneShow = ZonePrefix + "show";
        public const string ZoneEmptyFirst = ZonePrefix + "emptyFirst";
        public const string ZoneAreas = ZonePrefix + "areas";
        public const string ZoneEmptyCause = ZonePrefix + "emptyCause";
        public const string CauseAccess = ZonePrefix + "cause.access";
        public const string CauseUtilities = ZonePrefix + "cause.utilities";
        public const string CauseDemand = ZonePrefix + "cause.demand";
        public const string CauseLand = ZonePrefix + "cause.land";
        public const string CauseTurn = ZonePrefix + "cause.turn";

        // 2.6.0 C: the "Where to zone" block under a demand row.
        public const string BlockReading = ZonePrefix + "block.reading";
        public const string BlockPlace = ZonePrefix + "block.place";
        public const string BlockTitle = ZonePrefix + "block.title";   // CD3g: "Best places (N)"
        public const string BlockOk = ZonePrefix + "block.ok";
        public const string BlockWarn = ZonePrefix + "block.warn";
        public const string BlockMissingLand = ZonePrefix + "block.missingLand";
        public const string BlockMissingFree = ZonePrefix + "block.missingFree";
        public const string BlockFailed = ZonePrefix + "block.failed";
        public const string BlockNote = ZonePrefix + "block.note";

        // 2.6.0 C: the reasons of a place (one line each, for or against).
        public const string ReasonLand = ZonePrefix + "reason.land";
        public const string ReasonCommuteFor = ZonePrefix + "reason.commute.for";
        public const string ReasonCommuteAgainst = ZonePrefix + "reason.commute.against";
        public const string ReasonAirFor = ZonePrefix + "reason.air.for";
        public const string ReasonAirAgainst = ZonePrefix + "reason.air.against";
        public const string ReasonSecurityFor = ZonePrefix + "reason.security.for";
        public const string ReasonSecurityAgainst = ZonePrefix + "reason.security.against";
        public const string ReasonNatureFor = ZonePrefix + "reason.nature.for";
        public const string ReasonNatureAgainst = ZonePrefix + "reason.nature.against";
        public const string ReasonServicesFor = ZonePrefix + "reason.services.for";
        public const string ReasonServicesAgainst = ZonePrefix + "reason.services.against";
        public const string ReasonResidentsFor = ZonePrefix + "reason.residents.for";
        public const string ReasonResidentsAgainst = ZonePrefix + "reason.residents.against";
        public const string ReasonUnemployedFor = ZonePrefix + "reason.unemployed.for";
        public const string ReasonHomesNearAgainst = ZonePrefix + "reason.homesNear.against";
        public const string ReasonTrafficAgainst = ZonePrefix + "reason.traffic.against";
        public const string ZoneServiceElementary = ZonePrefix + "service.elementary";   // 2.6.0 C: the name of the service in the phrase, in its case
        public const string ZoneServiceHospital = ZonePrefix + "service.hospital";

        /// <summary>Every key of the list and of "Ver dónde" (the Loc files must have them; LocalizationFilesTests checks it).</summary>
        public static readonly string[] Keys =
        {
            TitleEmpty, TitleUp, TitleGrow, ZoneFloors, MaxHeight, Access, Utilities, Demand, LandMin, LandFit, Wait, WaitOk, Wealth, Allowed, AllowedAny, Half, LandZone,
            Ok, Held, HeldUnnamed, FixUtilities, FixDemand, FixDemandWait, FixSmaller, FixAllow, FixAllowAny, FixWait, FixFloors, FixRoad,
            FixFlood, FixLand, FixLandHome, FixLandCheap, FixLandDear, Energy, Water, Contract, ZoneShow, ZoneEmptyFirst, ZoneAreas,
            ZoneEmptyCause, CauseAccess, CauseUtilities, CauseDemand, CauseLand, CauseTurn,
            BlockReading, BlockPlace, BlockTitle, BlockOk, BlockWarn, BlockMissingLand, BlockMissingFree, BlockFailed, BlockNote,
            ReasonLand,
            ReasonCommuteFor,
            ReasonCommuteAgainst,
            ReasonAirFor,
            ReasonAirAgainst,
            ReasonSecurityFor,
            ReasonSecurityAgainst,
            ReasonNatureFor,
            ReasonNatureAgainst,
            ReasonServicesFor,
            ReasonServicesAgainst,
            ReasonResidentsFor,
            ReasonResidentsAgainst,
            ReasonUnemployedFor,
            ReasonHomesNearAgainst,
            ReasonTrafficAgainst,
            ZoneServiceElementary, ZoneServiceHospital,
        };

        /// <summary>
        /// The name key of a class. The game's names: LC, MC, UC for homes; BR, BO, BI, AR, AO, AI for businesses (the sector keys).
        /// Null for any other class.
        /// </summary>
        public static string ClassName(string estate)
        {
            switch (estate)
            {
                case "LC": return WealthKeys.HomeNameLow;
                case "MC": return WealthKeys.HomeNameMiddle;
                case "UC": return WealthKeys.HomeNameHigh;
                case "BR": return AlertKeys.Sector(0);
                case "BO": return AlertKeys.Sector(1);
                case "BI": return AlertKeys.Sector(2);
                case "AR": return AlertKeys.Sector(3);
                case "AO": return AlertKeys.Sector(4);
                case "AI": return AlertKeys.Sector(5);
                default: return null;
            }
        }
    }
}
