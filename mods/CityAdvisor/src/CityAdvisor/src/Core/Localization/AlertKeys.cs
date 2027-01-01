using System.Collections.Generic;

namespace CityAdvisor.src.Core.Localization
{
    /// <summary>
    /// Keys of the cards of the game's alerts (unemployment, workers, land value, parking, access, flood).
    /// Each topic has a title (with a ".one" form), a cause, one or more fixes and sometimes a note.
    /// </summary>
    public static class AlertKeys
    {
        private const string Prefix = "cityadvisor.alert.";

        public const string JobsTitle = Prefix + "jobs.title";
        public const string JobsCause = Prefix + "jobs.cause";
        public const string JobsFixZone = Prefix + "jobs.fixZone";
        public const string JobsFixTax = Prefix + "jobs.fixTax";
        /// <summary>The same without the jobs: the investment rule of the game is not the base one (design 2.3).</summary>
        public const string JobsFixTaxOnly = Prefix + "jobs.fixTaxOnly";
        public const string JobsFixRoute = Prefix + "jobs.fixRoute";
        public const string JobsSector = Prefix + "jobs.sector";
        /// <summary>The card of the game's growth without its alert (1.3.0, C5): watch level, then the warning level. Full keys, not under the alert prefix.</summary>
        public const string JobsGrowthTitle = "cityadvisor.jobs.growth.title";
        public const string JobsStopTitle = "cityadvisor.jobs.stop.title";
        /// <summary>The note of a small city, where the game softens the shown unemployment (1.3.0, C5).</summary>
        public const string JobsNoteSmall = "cityadvisor.jobs.note.small";
        public const string JobsGrowthFixZone = "cityadvisor.jobs.growth.fixZone";
        public const string JobsGrowthFixRoute = "cityadvisor.jobs.growth.fixRoute";

        public const string WorkersTitle = Prefix + "workers.title";
        public const string WorkersCause = Prefix + "workers.cause";
        public const string WorkersFix = Prefix + "workers.fix";
        public const string WorkersJobless = Prefix + "workers.jobless";
        /// <summary>1.3.2 F5: every worker is hired (the game's alert goes away later).</summary>
        public const string WorkersCauseHired = Prefix + "workers.causeHired";
        public const string WorkersFixWait = Prefix + "workers.fixWait";
        public const string WorkersFixRoute = Prefix + "workers.fixRoute";
        public const string WorkersFixNew = Prefix + "workers.fixNew";

        public const string LandTitle = Prefix + "land.title";
        public const string LandCause = Prefix + "land.cause";
        public const string LandFixSecurity = Prefix + "land.fixSecurity";
        public const string LandFixAir = Prefix + "land.fixAir";
        public const string LandFixRoad = Prefix + "land.fixRoad";
        public const string LandNote = Prefix + "land.note";
        public const string LandOtherMod = Prefix + "land.otherMod";   // 1.7.2: another mod also lowers the land value: {5} the mods

        public const string ParkingTitle = Prefix + "parking.title";
        public const string ParkingCause = Prefix + "parking.cause";
        public const string ParkingFix = Prefix + "parking.fix";
        /// <summary>2.7.0 H: the parking can be drawn: edit the building first, then the two buttons (GameTextRef).</summary>
        public const string ParkingFixDraw = Prefix + "parking.fixDraw";

        public const string AccessTitle = Prefix + "access.title";
        public const string AccessCause = Prefix + "access.cause";
        public const string AccessFix = Prefix + "access.fix";

        public const string FloodTitle = Prefix + "flood.title";
        public const string FloodCause = Prefix + "flood.cause";
        public const string FloodFix = Prefix + "flood.fix";

        public const string PartSecurity = Prefix + "part.security";
        public const string PartAir = Prefix + "part.air";
        public const string PartRoad = Prefix + "part.road";

        private static readonly string[] SectorKeys =
        {
            Prefix + "sector.br", Prefix + "sector.bo", Prefix + "sector.bi", Prefix + "sector.ar", Prefix + "sector.ao", Prefix + "sector.ai",
        };

        /// <summary>The name of a business sector (0 to 5).</summary>
        public static string Sector(int sector) => SectorKeys[sector];

        /// <summary>The keys of the titles that have a ".one" form.</summary>
        public static readonly string[] Titles = { JobsTitle, WorkersTitle, LandTitle, ParkingTitle, AccessTitle, FloodTitle };

        /// <summary>Every key of this class, for the localization tests.</summary>
        public static IEnumerable<string> Keys
        {
            get
            {
                List<string> keys = new()
                {
                    JobsCause, JobsFixZone, JobsFixTax, JobsFixTaxOnly, JobsFixRoute, JobsSector, JobsGrowthTitle, JobsStopTitle, JobsNoteSmall,
                    JobsGrowthFixZone, JobsGrowthFixRoute,
                    WorkersCause, WorkersFix, WorkersJobless, WorkersCauseHired, WorkersFixWait, WorkersFixRoute, WorkersFixNew,
                    LandCause, LandFixSecurity, LandFixAir, LandFixRoad, LandNote, LandOtherMod, ParkingCause, ParkingFix, ParkingFixDraw, AccessCause, AccessFix,
                    FloodCause, FloodFix, PartSecurity, PartAir, PartRoad,
                };
                foreach (string title in Titles)
                {
                    keys.Add(title);
                    keys.Add(HealthKeys.Counted(title, 1));
                }
                keys.AddRange(SectorKeys);
                return keys;
            }
        }
    }
}
