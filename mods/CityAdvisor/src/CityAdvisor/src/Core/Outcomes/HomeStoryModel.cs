using System;
using System.Collections.Generic;
using System.Globalization;
using CityAdvisor.src.Core.Localization;

namespace CityAdvisor.src.Core.Outcomes
{
    /// <summary>The texts of one household's story, ready to show. Its Key changes when a shown text or number changes.</summary>
    public sealed record HomeStoryModel
    {
        public string Title { get; init; }

        /// <summary>The income class name ("low income", ...).</summary>
        public string ClassName { get; init; }

        /// <summary>The work, trip and school sentences, separated by one space.</summary>
        public string Story { get; init; }

        /// <summary>The label before the outcome ("What holds it back:", "Its future:"). Null when there is no outcome.</summary>
        public string OutcomeLabel { get; init; }

        /// <summary>The blocker or future sentence. Null when there is none.</summary>
        public string Outcome { get; init; }

        /// <summary>The job lot, or -1.</summary>
        public int WorkLot { get; init; } = -1;

        /// <summary>The school lot for the button: the primary school, else the high school, else -1.</summary>
        public int SchoolLot { get; init; } = -1;

        public int Position { get; init; }
        public int Count { get; init; }

        /// <summary>
        /// The shown texts and numbers, joined with "|": title, class, story, label, outcome, position, count, job lot and
        /// school lot. A change in any of them changes the key, so the card redraws; the job lot is -1 unless the household works.
        /// </summary>
        public string Key { get; init; }
    }

    /// <summary>Builds the story sentences from the values of one household. Pure: no game calls.</summary>
    public static class HomeStoryBuilder
    {
        /// <summary>The own trip above this many seconds is read as the household's commute.</summary>
        private const float OwnCommuteSeconds = 400f;

        /// <summary>Returns the story of the household, or null when there is no input.</summary>
        public static HomeStoryModel Build(HomeStoryInput story, HomeWealthInput home, TextFormatter text)
        {
            if (story == null)
            {
                return null;
            }

            bool hasJob = story.WorkLot >= 0 && story.Place != null;
            StoryWork work = HomeStory.WorkOf(story.WorkingMembers, hasJob);

            var sentences = new List<string>();
            switch (work)
            {
                case StoryWork.NotCounted:
                case StoryWork.NoJob:
                    sentences.Add(text.Get(StoryKeys.WorkNone));
                    break;
                default:
                    sentences.Add(text.Get(WorkKey(story.Place.Value)));
                    AddTrip(sentences, story, text);
                    break;
            }

            AddSchool(sentences, story, text);

            string label = null;
            string outcome = null;
            AddOutcome(work, story, home, text, ref label, ref outcome);

            int schoolLot = story.PrimaryLot >= 0 ? story.PrimaryLot : story.HighSchoolLot >= 0 ? story.HighSchoolLot : -1;
            int workLot = work == StoryWork.Works ? story.WorkLot : -1;
            string title = text.Get(StoryKeys.Title, story.Name, story.Members);
            string className = text.Get(ClassNameKey(story.Class));
            string storyText = string.Join(" ", sentences);

            return new HomeStoryModel
            {
                Title = title,
                ClassName = className,
                Story = storyText,
                OutcomeLabel = label,
                Outcome = outcome,
                WorkLot = workLot,
                SchoolLot = schoolLot,
                Position = story.Position,
                Count = story.Count,
                Key = string.Join("|", title, className, storyText, label ?? "", outcome ?? "",
                    story.Position.ToString(CultureInfo.InvariantCulture), story.Count.ToString(CultureInfo.InvariantCulture),
                    workLot.ToString(CultureInfo.InvariantCulture), schoolLot.ToString(CultureInfo.InvariantCulture)),
            };
        }

        private static string ClassNameKey(HomeClass c)
        {
            switch (c)
            {
                case HomeClass.Middle: return WealthKeys.HomeNameMiddle;
                case HomeClass.High: return WealthKeys.HomeNameHigh;
                default: return WealthKeys.HomeNameLow;
            }
        }

        private static string WorkKey(StoryPlace place)
        {
            switch (place)
            {
                case StoryPlace.Shop: return StoryKeys.WorkShop;
                case StoryPlace.Office: return StoryKeys.WorkOffice;
                case StoryPlace.Industry: return StoryKeys.WorkIndustry;
                case StoryPlace.Education: return StoryKeys.WorkEducation;
                case StoryPlace.Hospital: return StoryKeys.WorkHospital;
                case StoryPlace.Police: return StoryKeys.WorkPolice;
                case StoryPlace.Fire: return StoryKeys.WorkFire;
                default: return StoryKeys.WorkPublic;
            }
        }

        private static void AddTrip(List<string> sentences, HomeStoryInput story, TextFormatter text)
        {
            int? minutes = HomeStory.Minutes(story.TripSeconds);
            if (minutes == null || story.Trip == StoryTrip.Unknown)
            {
                return;
            }

            switch (story.Trip)
            {
                case StoryTrip.Car:
                    int? jam = HomeStory.JamMinutes(StoryTrip.Car, story.TripSeconds, story.FreeSeconds);
                    sentences.Add(jam == null
                        ? text.Get(StoryKeys.TripCar, minutes.Value)
                        : text.Get(StoryKeys.TripCarJam, minutes.Value, jam.Value));
                    break;
                case StoryTrip.Walk:
                    sentences.Add(text.Get(StoryKeys.TripWalk, minutes.Value));
                    break;
                case StoryTrip.Bus:
                    sentences.Add(text.Get(StoryKeys.TripBus, minutes.Value));
                    break;
                case StoryTrip.Ferry:
                    sentences.Add(text.Get(CityAdvisor.src.Core.Transit.FerryKeys.Story, minutes.Value));
                    break;
                case StoryTrip.CableCar:
                    sentences.Add(text.Get(CityAdvisor.src.Core.Transit.CableKeys.Story, minutes.Value));
                    break;
                case StoryTrip.FerryOrCable:
                    sentences.Add(text.Get(CityAdvisor.src.Core.Transit.FerryKeys.StoryEither, minutes.Value));
                    break;
                case StoryTrip.OtherLine:
                    sentences.Add(text.Get(CityAdvisor.src.Core.Transit.OtherLineKeys.Story, minutes.Value));
                    break;
                case StoryTrip.Rail:
                    sentences.Add(text.Get(StoryKeys.TripRail, minutes.Value));
                    break;
            }
        }

        private static void AddSchool(List<string> sentences, HomeStoryInput story, TextFormatter text)
        {
            StorySchool primary = HomeStory.SchoolOf(story.PrimaryLot, story.PrimaryUsage);
            StorySchool high = HomeStory.SchoolOf(story.HighSchoolLot, story.HighSchoolUsage);

            if (primary == StorySchool.None && high == StorySchool.None)
            {
                sentences.Add(text.Get(StoryKeys.SchoolNone));
                return;
            }
            if (primary == StorySchool.None)
            {
                sentences.Add(text.Get(StoryKeys.SchoolNoPrimary));
                return;
            }
            if (high == StorySchool.None)
            {
                sentences.Add(text.Get(StoryKeys.SchoolNoHigh));
                return;
            }

            // An unknown use: nothing is said about the schools.
            if (primary == StorySchool.Unknown || high == StorySchool.Unknown)
            {
                return;
            }

            bool primaryFull = primary == StorySchool.Full;
            bool highFull = high == StorySchool.Full;
            if (primaryFull && highFull)
            {
                sentences.Add(text.Get(StoryKeys.SchoolBothFull));
            }
            else if (primaryFull)
            {
                sentences.Add(text.Get(StoryKeys.SchoolPrimaryFull));
            }
            else if (highFull)
            {
                sentences.Add(text.Get(StoryKeys.SchoolHighFull));
            }
            else
            {
                sentences.Add(text.Get(StoryKeys.SchoolBothOk));
            }
        }

        private static void AddOutcome(StoryWork work, HomeStoryInput story, HomeWealthInput home, TextFormatter text,
            ref string label, ref string outcome)
        {
            StoryBrake brake = HomeStory.BrakeOf(work, home);
            switch (brake)
            {
                case StoryBrake.NoJob:
                    // Labelled as a blocker: the sentence starts in lower case, so it needs its label.
                    label = text.Get(StoryKeys.Blocker);
                    outcome = text.Get(StoryKeys.BrakeNoJob);
                    return;

                case StoryBrake.Ready:
                    // A low home can move to middle, a middle home to high. A high home has no next class.
                    string readyKey = home.Class == HomeClass.Low ? StoryKeys.ReadyMiddle
                        : home.Class == HomeClass.Middle ? StoryKeys.ReadyHigh : null;
                    if (readyKey != null)
                    {
                        label = text.Get(StoryKeys.Future);
                        outcome = text.Get(readyKey);
                    }
                    return;

                case StoryBrake.Jobs:
                    WealthCauses causes = HomeWealth.Causes(home);
                    if (causes.Jobs == JobsCause.NoWorkers)
                    {
                        return;   // No certain text for this case.
                    }
                    label = text.Get(StoryKeys.Blocker);
                    outcome = text.Get(causes.Jobs == JobsCause.LowJobProductivity ? StoryKeys.BrakeWeakJobs : StoryKeys.BrakeUnemployed);
                    return;

                case StoryBrake.Health:
                    label = text.Get(StoryKeys.Blocker);
                    outcome = text.Get(StoryKeys.BrakeHealth);
                    return;

                case StoryBrake.Taxes:
                    label = text.Get(StoryKeys.Blocker);
                    outcome = text.Get(StoryKeys.BrakeTaxes);
                    return;

                case StoryBrake.Housing:
                    label = text.Get(StoryKeys.Blocker);
                    outcome = text.Get(HomeWealth.Causes(home).Housing == HousingCause.Land ? StoryKeys.BrakeLand : StoryKeys.BrakeBuilding);
                    return;

                case StoryBrake.Commute:
                    // Only a household that works and has a readable trip has its own trip. The game's 10 000 s (no buses) is not read.
                    bool own = work == StoryWork.Works
                        && story.WorkingMembers > 0
                        && story.Trip != StoryTrip.Unknown
                        && HomeStory.Minutes(story.TripSeconds) != null
                        && story.TripSeconds.Value > OwnCommuteSeconds;
                    label = text.Get(StoryKeys.Blocker);
                    outcome = text.Get(own ? StoryKeys.BrakeCommute : StoryKeys.BrakeCommuteBuilding);
                    return;

                case StoryBrake.None:
                    if (home != null)
                    {
                        outcome = text.Get(StoryKeys.BrakeNone);
                    }
                    return;
            }
        }
    }
}
