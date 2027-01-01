using System;
using System.Collections.Generic;
using System.Globalization;

namespace CityChallenges.Core
{
    /// <summary>The mod name. One constant: window, notices, and the "What's new" tutorial title use it.</summary>
    public static class ModInfo
    {
        public const string Name = "City Challenges";

        /// <summary>The version of the mod, as in mod.json and the project file (a unit test keeps them equal).</summary>
        public const string Version = "1.8.0";

        /// <summary>English title of the update tutorial. Always carries the mod name and the version.</summary>
        public static string WhatsNewTitle
        {
            get { return "What's new in " + Name + " " + Version; }
        }
    }

    /// <summary>Keys of the text file (Loc/English.json). Challenge and chapter keys are built per id.</summary>
    public static class TextKeys
    {
        public const string ModName = "mod.name";
        public const string WindowHeader = "window.header";
        public const string WindowMedals = "window.medals";
        public const string MedalGold = "medal.gold";
        public const string MedalSilver = "medal.silver";
        public const string MedalBronze = "medal.bronze";
        public const string MedalWithHelp = "medal.withHelp";
        public const string MedalWonIn = "medal.wonIn";
        public const string TierWon = "tier.won";
        public const string TierInProgress = "tier.inProgress";
        public const string TierYearPassed = "tier.yearPassed";
        public const string ProgressMonths = "progress.months";
        public const string StatusNoData = "status.noData";
        public const string ComebackNone = "comeback.none";
        public const string ComebackMonth = "comeback.month";
        public const string ComebackRecovering = "comeback.recovering";
        public const string ComebackAgain = "comeback.again";
        public const string ChronicleOpen = "chronicle.open";
        public const string TierAnyTime = "tier.anyTime";
        public const string TierTooLate = "tier.tooLate";
        public const string ChronicleTitle = "chronicle.title";
        public const string ChronicleEmpty = "chronicle.empty";
        public const string ChronicleBefore = "chronicle.before";
        public const string ChronicleMonth = "chronicle.month";
        public const string ChronicleMedal = "chronicle.medal";
        public const string ChronicleHistory = "chronicle.history";
        public const string ChronicleLevel = "chronicle.level";
        public const string ChroniclePath = "chronicle.path";
        public const string ChronicleStarted = "chronicle.started";
        public const string ChronicleDone = "chronicle.done";
        public const string ChronicleCrisis = "chronicle.crisis";
        public const string ChronicleComeback = "chronicle.comeback";
        public const string YearPath = "year.path";
        public const string YearMonuments = "year.monuments";
        public const string YearMedals = "year.medals";
        public const string StatusGold = "status.gold";
        public const string StatusYearPassed = "status.yearPassed";
        public const string StatusInProgress = "status.inProgress";
        public const string StatusMedalYearPassed = "status.medalYearPassed";
        public const string StatusNeedsPopulation = "status.needsPopulation";
        public const string FollowAdd = "follow.add";
        public const string FollowRemove = "follow.remove";
        public const string PanelTitle = "panel.title";
        public const string ChapterCount = "chapter.count";
        public const string ChaptersLater = "chapters.later";
        public const string NoticeMedal = "notice.medal";
        public const string NoticeMedalWithHelp = "notice.medalWithHelp";
        public const string NoticeChapterGold = "notice.chapterGold";
        public const string NoticeHistory = "notice.history";
        public const string NoticePrize = "notice.prize";
        public const string ChapterClosed = "chapter.closed";
        public const string OptionPanel = "option.panel";
        public const string OptionNotices = "option.notices";
        public const string OptionPrize = "option.prize";
        public const string WindowNow = "window.now";
        public const string ValuePercent = "value.percent";
        public const string TierEach = "tier.each";
        public const string WindowWaiting = "window.waiting";
        public const string WindowUnreadable = "window.unreadable";
        public const string NoticeFileNotOpened = "notice.fileNotOpened";
        public const string TierAnyYear = "tier.anyYear";
        public const string TierWithin = "tier.within";
        public const string TierBefore = "tier.before";
        public const string TierMonths = "tier.months";
        public const string KeyWindow = "key.window";
        public const string OptionGuide = "option.guide";
        public const string Guide1 = "guide.1";
        public const string Guide2 = "guide.2";
        public const string Guide3 = "guide.3";
        public const string Guide4 = "guide.4";
        public const string NewsLevel = "news.level";
        public const string NewsComplete = "news.complete";
        public const string NewsCompleteOnly = "news.completeOnly";
        public const string NewsPath = "news.path";
        public const string NewsMedals = "news.medals";

        public const string GuideTitle = "guide.title";
        public const string GuideNext = "guide.next";
        public const string GuideClose = "guide.close";

        public const string LevelNone = "level.none";
        public const string LevelLine = "level.line";
        public const string LevelLineWithHelp = "level.lineWithHelp";
        public const string LevelPoints = "level.points";
        public const string LevelPointsTop = "level.pointsTop";
        public const string LevelStart = "level.start";
        public const string LevelNextTitle = "level.nextTitle";
        public const string LevelNextFirstFireworks = "level.nextFirstFireworks";
        public const string LevelNextFireworks = "level.nextFireworks";
        public const string LevelTop = "level.top";
        public const string NoticeLevelUp = "notice.levelUp";
        public const string NoticeHistoryLevel = "notice.historyLevel";
        public const string NoticeYearly = "notice.yearly";
        public const string OptionYearly = "option.yearly";
        public const string WhatsNewTitle = "whatsnew.title";
        public const string WhatsNew1 = "whatsnew.1";
        public const string WhatsNewFrom17 = "whatsnew.from17";
        public const string WhatsNewFrom16 = "whatsnew.from16";
        public const string WhatsNewFrom15 = "whatsnew.from15";
        public const string WhatsNewFrom14 = "whatsnew.from14";
        public const string WhatsNewFrom13 = "whatsnew.from13";
        public const string WhatsNewFrom12 = "whatsnew.from12";

        public const string PathLocked = "path.locked";
        public const string PathNone = "path.none";
        public const string PathCurrent = "path.current";
        public const string PathOpen = "path.open";
        public const string PathTitle = "path.title";
        public const string PathFits = "path.fits";
        public const string PathActive = "path.active";
        public const string PathChoose = "path.choose";
        public const string PathConfirm = "path.confirm";
        public const string PathInterest = "path.interest";
        public const string PathFestival = "path.festival";
        public const string PathChangeRule = "path.changeRule";
        public const string PathChangeIn = "path.changeIn";
        public const string PathLimit = "path.limit";
        public const string PathOff = "path.off";
        public const string PathUnreadable = "path.unreadable";
        public const string PathLastInterest = "path.lastInterest";
        public const string NoticeChoosePath = "notice.choosePath";
        public const string NoticePathChosen = "notice.pathChosen";
        public const string NoticeFestival = "notice.festival";
        public const string OptionBenefits = "option.benefits";

        public const string WonderOpen = "wonder.open";
        public const string WonderLocked = "wonder.locked";
        public const string WonderNeedsPath = "wonder.needsPath";
        public const string WonderReady = "wonder.ready";
        public const string UnlockPath = "unlock.path";
        public const string UnlockBuild = "unlock.build";
        public const string UnlockLater = "unlock.later";
        public const string UnlockTitle = "unlock.title";
        public const string UnlockNew = "unlock.new";
        public const string NewsComeback = "news.comeback";
        public const string WonderBuilding = "wonder.building";
        public const string WonderComplete = "wonder.complete";
        public const string WonderPrice = "wonder.price";
        public const string WonderNoMoney = "wonder.noMoney";
        public const string WonderChoosePlace = "wonder.choosePlace";
        public const string WonderConfirm = "wonder.confirm";
        public const string WonderBlocked = "wonder.blocked";
        public const string WonderReadySite = "wonder.readySite";
        public const string WonderTooSteep = "wonder.tooSteep";
        public const string WonderWater = "wonder.water";
        public const string WonderOutside = "wonder.outside";
        public const string WonderCompleteInside = "wonder.completeInside";
        public const string WonderLookInside = "wonder.lookInside";
        public const string WonderInsideHint = "wonder.insideHint";
        public const string WonderShow = "wonder.show";
        public const string WonderMove = "wonder.move";
        public const string WonderEffect = "wonder.effect";
        public const string WonderIncome = "wonder.income";
        public const string WonderLastIncome = "wonder.lastIncome";
        public const string NoticeWonderDone = "notice.wonderDone";
        public const string NoticeWonderGone = "notice.wonderGone";
        public const string WhatsNewOlder = "whatsnew.older";
        public const string WonderTitle = "wonder.title";
        public const string WonderKind = "wonder.kind";
        public const string MonumentKind = "monument.kind";
        public const string MonumentComplete = "monument.complete";
        public const string MonumentEffect = "monument.effect";
        public const string LandmarkKind = "landmark.kind";
        public const string LandmarkEffect = "landmark.effect";
        public const string LandmarkEffectReal = "landmark.effectReal";
        public const string LandmarkSecond = "landmark.second";
        public const string LandmarkIncomeSecond = "landmark.incomeSecond";
        public const string LandmarkNeedsBuilding = "landmark.needsBuilding";
        public const string LandmarkChoose = "landmark.choose";
        public const string LandmarkConfirm = "landmark.confirm";
        public const string LandmarkWrongKind = "landmark.wrongKind";
        public const string LandmarkTooSmall = "landmark.tooSmall";
        public const string LandmarkNotOpen = "landmark.notOpen";
        public const string LandmarkComplete = "landmark.complete";
        public const string LandmarkClosed = "landmark.closed";
        public const string LandmarkAsleep = "landmark.asleep";
        public const string LandmarkBack = "landmark.back";
        public const string LandmarkBackConfirm = "landmark.backConfirm";
        public const string NoticeLandmarkDone = "notice.landmarkDone";
        public const string NoticeLandmarkClosed = "notice.landmarkClosed";

        /// <summary>Every fixed key. A test checks that the English file has each one.</summary>
        public static readonly string[] Fixed =
        {
            ModName, WindowHeader, WindowMedals, MedalGold, MedalSilver, MedalBronze, MedalWithHelp, MedalWonIn,
            TierWon, TierInProgress, TierYearPassed, ProgressMonths, StatusNoData, ComebackNone, ComebackMonth, ComebackRecovering, ComebackAgain, ChronicleOpen, TierAnyTime, TierTooLate, ChronicleTitle, ChronicleEmpty, ChronicleBefore, ChronicleMonth, ChronicleMedal, ChronicleHistory, ChronicleLevel, ChroniclePath, ChronicleStarted, ChronicleDone, ChronicleCrisis, ChronicleComeback, YearPath, YearMonuments, YearMedals, StatusGold, StatusYearPassed,
            StatusInProgress, StatusMedalYearPassed, StatusNeedsPopulation, FollowAdd, FollowRemove, PanelTitle, ChapterCount, ChaptersLater, NoticeMedal,
            NoticeMedalWithHelp, NoticeChapterGold, NoticeHistory, NoticePrize, ChapterClosed, OptionPanel,
            OptionNotices, OptionPrize,
            WindowNow, ValuePercent, TierEach, WindowWaiting, WindowUnreadable, NoticeFileNotOpened, TierAnyYear, TierWithin, TierBefore, TierMonths,
            KeyWindow, OptionGuide, Guide1, Guide2, Guide3, Guide4, GuideTitle, GuideNext, GuideClose,
            LevelNone, LevelLine, LevelLineWithHelp, LevelPoints, LevelPointsTop, LevelStart, LevelNextTitle,
            LevelNextFirstFireworks, LevelNextFireworks, LevelTop, NoticeLevelUp, NoticeHistoryLevel, NoticeYearly,
            OptionYearly, WhatsNewTitle, WhatsNew1,
            PathLocked, PathNone, PathCurrent, PathOpen, PathTitle, PathFits, PathActive, PathChoose, PathConfirm,
            PathInterest, PathFestival, PathChangeRule, PathChangeIn, PathLimit, PathOff, PathUnreadable, PathLastInterest,
            NoticeChoosePath, NoticePathChosen, NoticeFestival, OptionBenefits,
            WonderOpen, WonderLocked, WonderNeedsPath, WonderReady, WonderBuilding, WonderComplete, WonderPrice, WonderNoMoney,
            WonderChoosePlace, WonderConfirm, WonderBlocked, WonderReadySite, WonderTooSteep, WonderWater, WonderOutside,
            WonderCompleteInside, WonderLookInside, WonderInsideHint,
            WonderShow, WonderMove, WonderEffect, WonderIncome, WonderLastIncome,
            NoticeWonderDone, NoticeWonderGone, UnlockPath, UnlockBuild, UnlockLater, UnlockTitle, UnlockNew, NewsComeback, WhatsNewOlder, WhatsNewFrom17, WhatsNewFrom16, WhatsNewFrom15, WhatsNewFrom14, WhatsNewFrom13, WhatsNewFrom12,
            WonderTitle, WonderKind, MonumentKind, MonumentComplete, MonumentEffect,
            LandmarkKind, LandmarkEffect, LandmarkEffectReal, LandmarkSecond, LandmarkIncomeSecond, LandmarkNeedsBuilding,
            LandmarkChoose, LandmarkConfirm, LandmarkWrongKind, LandmarkTooSmall, LandmarkNotOpen, LandmarkComplete,
            LandmarkClosed, LandmarkAsleep, LandmarkBack, LandmarkBackConfirm, NoticeLandmarkDone,
            NoticeLandmarkClosed, NewsLevel, NewsComplete, NewsCompleteOnly, NewsPath, NewsMedals
        };

        public static string ChallengeName(string id) { return "challenge." + id + ".name"; }
        public static string ChallengeDescription(string id) { return "challenge." + id + ".description"; }
        public static string ChapterName(string id) { return "chapter." + id + ".name"; }
        public static string LevelTitle(string id) { return "level." + id + ".title"; }
        public static string PathName(string id) { return "path." + id + ".name"; }
        public static string PathEffect(string id) { return "path." + id + ".effect"; }
        public static string WonderName(string id) { return "wonder." + id + ".name"; }
        public static string LandmarkBuilding(string kind) { return "landmark.building." + kind; }
    }

    /// <summary>
    /// Text by key, with {0}, {1} ... placeholders. A missing key gives "[key]" so the gap is visible.
    /// </summary>
    public sealed class TextTable
    {
        private readonly Dictionary<string, string> _values;

        public TextTable(IDictionary<string, string> values)
        {
            if (values == null) throw new ArgumentNullException("values");
            _values = new Dictionary<string, string>(values);
        }

        /// <summary>Prefix of every key in a language file. Core keys have no prefix: Parse removes it.</summary>
        public const string KeyPrefix = "cc_";

        /// <summary>
        /// Reads a language file in the Fire Department form: {"entries":[{"key":"cc_...","text":"..."}]}.
        /// The prefix is removed from each key. Throws FormatException on bad content, a key without the
        /// prefix, a missing text, or a key given twice.
        /// </summary>
        public static TextTable Parse(string json)
        {
            var root = Json.Parse(json) as Dictionary<string, object>;
            if (root == null) throw new FormatException("Texts must be one JSON object.");

            var list = root.ContainsKey("entries") ? root["entries"] as List<object> : null;
            if (list == null) throw new FormatException("Texts must have an 'entries' array.");

            var values = new Dictionary<string, string>();
            foreach (object item in list)
            {
                var entry = item as Dictionary<string, object>;
                if (entry == null) throw new FormatException("Each entry must be an object.");

                var key = entry.ContainsKey("key") ? entry["key"] as string : null;
                var text = entry.ContainsKey("text") ? entry["text"] as string : null;
                if (string.IsNullOrEmpty(key)) throw new FormatException("Entry has no key.");
                if (!key.StartsWith(KeyPrefix, StringComparison.Ordinal) || key.Length == KeyPrefix.Length)
                    throw new FormatException("Key '" + key + "' has no '" + KeyPrefix + "' prefix.");
                string bare = key.Substring(KeyPrefix.Length);
                if (text == null) throw new FormatException("Text '" + key + "' is not a string.");
                if (values.ContainsKey(bare)) throw new FormatException("Key '" + key + "' is given twice.");
                values[bare] = text;
            }
            return new TextTable(values);
        }

        public IEnumerable<string> Keys
        {
            get { return _values.Keys; }
        }

        public bool Has(string key)
        {
            return _values.ContainsKey(key);
        }

        public string Get(string key, params object[] args)
        {
            string template;
            if (!_values.TryGetValue(key, out template)) return "[" + key + "]";
            if (args == null || args.Length == 0) return template;
            return string.Format(CultureInfo.InvariantCulture, template, args);
        }
    }
}
