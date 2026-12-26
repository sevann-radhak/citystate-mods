using System.Collections.Generic;

namespace CityAdvisor.src.Core.Localization
{
    /// <summary>
    /// The text keys of the home story ("La historia de un hogar", 2.2.0). Every key is a whole sentence; the code never joins
    /// two pieces. The income class names are the ones the wealth card already uses (WealthKeys.HomeName*).
    /// </summary>
    public static class StoryKeys
    {
        // View
        public const string TabWealth = "cityadvisor.story.tab.wealth";
        public const string TabStory = "cityadvisor.story.tab.story";
        public const string Title = "cityadvisor.story.title";
        public const string Previous = "cityadvisor.story.previous";
        public const string Next = "cityadvisor.story.next";
        public const string GoWork = "cityadvisor.story.goWork";
        public const string GoSchool = "cityadvisor.story.goSchool";
        public const string Blocker = "cityadvisor.story.blocker";
        public const string Future = "cityadvisor.story.future";
        public const string Now = "cityadvisor.story.now";

        // Work
        public const string WorkShop = "cityadvisor.story.work.shop";
        public const string WorkOffice = "cityadvisor.story.work.office";
        public const string WorkIndustry = "cityadvisor.story.work.industry";
        public const string WorkEducation = "cityadvisor.story.work.education";
        public const string WorkHospital = "cityadvisor.story.work.hospital";
        public const string WorkPolice = "cityadvisor.story.work.police";
        public const string WorkFire = "cityadvisor.story.work.fire";
        public const string WorkPublic = "cityadvisor.story.work.public";
        public const string WorkNone = "cityadvisor.story.work.none";
        public const string WorkNobody = "cityadvisor.story.work.nobody";

        // Trip
        public const string TripCar = "cityadvisor.story.trip.car";
        public const string TripCarJam = "cityadvisor.story.trip.carJam";
        public const string TripWalk = "cityadvisor.story.trip.walk";
        public const string TripBus = "cityadvisor.story.trip.bus";
        public const string TripRail = "cityadvisor.story.trip.rail";

        // School
        public const string SchoolBothOk = "cityadvisor.story.school.bothOk";
        public const string SchoolNoPrimary = "cityadvisor.story.school.noPrimary";
        public const string SchoolNoHigh = "cityadvisor.story.school.noHigh";
        public const string SchoolNone = "cityadvisor.story.school.none";
        public const string SchoolPrimaryFull = "cityadvisor.story.school.primaryFull";
        public const string SchoolHighFull = "cityadvisor.story.school.highFull";
        public const string SchoolBothFull = "cityadvisor.story.school.bothFull";

        // Blocker
        public const string BrakeNoJob = "cityadvisor.story.brake.noJob";
        public const string BrakeUnemployed = "cityadvisor.story.brake.unemployed";
        public const string BrakeWeakJobs = "cityadvisor.story.brake.weakJobs";
        public const string BrakeHealth = "cityadvisor.story.brake.health";
        public const string BrakeLand = "cityadvisor.story.brake.land";
        public const string BrakeBuilding = "cityadvisor.story.brake.building";
        public const string BrakeTaxes = "cityadvisor.story.brake.taxes";
        public const string BrakeCommute = "cityadvisor.story.brake.commute";
        public const string BrakeCommuteBuilding = "cityadvisor.story.brake.commuteBuilding";
        public const string BrakeNone = "cityadvisor.story.brake.none";
        public const string ReadyMiddle = "cityadvisor.story.ready.middle";
        public const string ReadyHigh = "cityadvisor.story.ready.high";

        /// <summary>Every key of this file, for the localization tests.</summary>
        public static IEnumerable<string> Keys => new[]
        {
            TabWealth, TabStory, Title, Previous, Next, GoWork, GoSchool, Blocker, Future, Now,
            WorkShop, WorkOffice, WorkIndustry, WorkEducation, WorkHospital, WorkPolice, WorkFire, WorkPublic, WorkNone, WorkNobody,
            TripCar, TripCarJam, TripWalk, TripBus, TripRail,
            SchoolBothOk, SchoolNoPrimary, SchoolNoHigh, SchoolNone, SchoolPrimaryFull, SchoolHighFull, SchoolBothFull,
            BrakeNoJob, BrakeUnemployed, BrakeWeakJobs, BrakeHealth, BrakeLand, BrakeBuilding, BrakeTaxes, BrakeCommute,
            BrakeCommuteBuilding, BrakeNone, ReadyMiddle, ReadyHigh,
        };
    }
}
