using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CityChallenges.Core;
using CityChallenges.Logic;
using CityChallenges.UI;
using UnityEngine;

namespace CityChallenges.Game
{
    /// <summary>
    /// Runs the challenges for the current city: the load, the monthly check, the save and the unload.
    /// The rules are in the pure classes (CityRun, CityLoad, NoticePlanner). This class only talks to the game.
    /// </summary>
    internal sealed class ChallengeRunner : MonoBehaviour
    {
        /// <summary>The runner of the current scene. Null before the scene is ready and after it unloads.</summary>
        internal static ChallengeRunner Current { get; set; }

        private CityState state;
        private bool mayWrite;
        private CityRun run;
        private ChallengeCatalog catalog;
        /// <summary>The path state of the city (city-rewards.json). Null before the city is ready and after it unloads.</summary>
        private RewardsState rewards;
        /// <summary>A display-only read of the city, taken when the window or the panel needs a sample before the first month change. Never given to the engine.</summary>
        private MonthReading displayRead;

        /// <summary>The reading of the last counted month. Its metrics that do not exist yet are left out of the display copy.</summary>
        private MonthReading lastRead;

        /// <summary>True from city ready until the first frame in which the city is no longer warming up: then the window and the panel are drawn once more.</summary>
        private bool warmupRefreshDue;

        /// <summary>True when the medal file could not be opened: the player is told once, when the city is on screen.</summary>
        private bool fileNoticeDue;

        private readonly NoticeQueue notices = new NoticeQueue();
        private SGModKey windowKey;

        /// <summary>The fireworks stars of the month so far. One show is launched at the end of the month, with the largest number.</summary>
        private int fireworksStars;

        /// <summary>True in the month whose medal check was the first check of the city's history: its new mayor levels get no month.</summary>
        private bool undatedLevels;

        /// <summary>The rules of the current city. Null when there is no city that counts medals.</summary>
        internal CityRun Run
        {
            get { return run; }
        }

        /// <summary>The path state of the current city. Null when there is no city.</summary>
        internal RewardsState PathState
        {
            get { return rewards; }
        }

        /// <summary>
        /// The sample the window and the follow panel show, without the metrics that do not exist yet (they show "-").
        /// After a month change it is the last counted month. Before that it is a display-only read (never given to the engine).
        /// While the city is still warming up there is no read: then the sample has no values and the game's month
        /// (World._.totalMonths), so the year is right. Null when there is no city that counts medals, or no game world.
        /// </summary>
        internal CitySample ViewSample()
        {
            if (run == null) return null;
            if (lastRead != null && run.LastSample != null) return lastRead.ForDisplay();

            if (displayRead == null)
            {
                ModLog.Try("Window sample", () => displayRead = CityReader.ReadMonth(run.LowriseHasGold, log: false));
            }
            if (displayRead != null) return displayRead.ForDisplay();

            World world = World._;
            return world == null ? null : DisplaySample.Placeholder(world.totalMonths);
        }

        /// <summary>Drops the display read, so the next window build reads the city again.</summary>
        internal void ForgetDisplaySample()
        {
            displayRead = null;
        }

        /// <summary>Creates the runner object, the medal button and the window key. Called when the scene is ready.</summary>
        internal static void Create(SGCodeMod mod)
        {
            ModTexts.Reload();
            Pictures.Load(mod.Folder);
            Current = new GameObject("City Challenges").AddComponent<ChallengeRunner>();
            Current.windowKey = SGModAPI.RegisterKey(mod, "window", ModTexts.Get(TextKeys.KeyWindow), KeyCode.None);
            ModLog.Try("Medal button", MedalButton.Add);
        }

        /// <summary>Drops the state of the city and the runner. Called when the scene unloads.</summary>
        internal static void Drop()
        {
            ChallengeWindow.Forget();
            FollowPanel.Forget();
            UnlockCard.Forget();
            WelcomeGuide.Forget();
            WhatsNew.Forget();
            PathWindow.Forget();
            WonderWindow.Forget();
            ChronicleWindow.Forget();
            if (Current != null) Current.Unload();
            Current = null;
        }

        /// <summary>
        /// Reads the save file of a city. Never throws: a file that cannot be opened gives a result with CanCount false.
        /// Called from OnLoadData, which can come before the scene is ready.
        /// </summary>
        internal static LoadResult ReadSave(string folder)
        {
            try
            {
                string path = Path.Combine(folder, CitySave.FileName);
                string text = File.Exists(path) ? File.ReadAllText(path) : null;
                return CityLoad.Read(text, null);
            }
            catch (Exception error)
            {
                return CityLoad.Read(null, error.GetType().Name + ": " + error.Message);
            }
        }

        /// <summary>
        /// Reads the paths file of a city. Never throws: a file that cannot be opened gives a state that is not usable
        /// and is not written. A file that cannot be read or is newer is kept as it is.
        /// </summary>
        internal static RewardsState ReadRewards(string folder)
        {
            try
            {
                string path = Path.Combine(folder, RewardsSave.FileName);
                if (!File.Exists(path)) return new RewardsState();

                RewardsState state;
                string error;
                if (RewardsSave.TryRead(File.ReadAllText(path), out state, out error)) return state;
                ModLog.Warning("City Challenges: the paths file could not be read (" + error + "). No path benefits in this city; the file is kept.");
                return state;
            }
            catch (Exception error)
            {
                ModLog.Warning("City Challenges: the paths file could not be opened (" + error.GetType().Name + "). No path benefits in this city; nothing is written.");
                return new RewardsState { NotOpened = true };
            }
        }

        /// <summary>The city is ready: build the run from the save that was read (or a new city).</summary>
        internal void CityReady(ChallengeCatalog pack, LoadResult loaded, RewardsState pathState)
        {
            state = loaded.State;
            mayWrite = loaded.CanCount;
            run = null;
            catalog = pack;
            rewards = pathState ?? new RewardsState();
            displayRead = null;
            lastRead = null;
            warmupRefreshDue = true;
            fileNoticeDue = !loaded.CanCount;

            if (!loaded.CanCount)
            {
                ModLog.Warning("City Challenges: the save of this city could not be opened. No medals are counted and nothing is written.");
                return;
            }
            if (loaded.Problem != null)
            {
                ModLog.Warning("City Challenges: the save could not be read (" + loaded.Problem + "). No medals are counted in this city.");
            }
            if (state != null && state.Dropped.Count > 0)
            {
                ModLog.Warning("City Challenges: the crisis data of " + string.Join(", ", state.Dropped.ToArray()) + " could not be read and starts again. All medals are kept.");
            }
            if (catalog == null)
            {
                ModLog.Warning("City Challenges: the challenge pack is missing. No medals are counted.");
                return;
            }

            run = new CityRun(catalog, state, ModLog.Info);

            // The mayor level the city already has at its first load gets no month (1.6).
            if (rewards.Usable) PathsRules.RaiseLevel(rewards, LevelNow(), -1);
            FollowPanel.Refresh();
        }

        /// <summary>One month change: the paths (after the medals, so the medal level is up to date), then the live medal check.</summary>
        internal void MonthStarted()
        {
            displayRead = null;
            fireworksStars = 0;
            ModLog.Try("Medals month", CountMedals);
            ModLog.Try("Paths month", PayPaths);
            ModLog.Try("Wonder month", WonderMonthStep);
            if (fireworksStars > 0) ModLog.Try("Fireworks", () => Rewards.Fireworks(fireworksStars));
            fireworksStars = 0;
        }

        /// <summary>
        /// The wonder step of one month: the records, the notices and the log lines. Its fireworks join the month's show.
        /// Nothing is changed for an unusable state or no catalog.
        /// </summary>
        private bool newWondersWarned;

        private void WonderMonthStep()
        {
            if (rewards == null || !rewards.Usable || CityChallengesMod.Wonders == null) return;
            if (!newWondersWarned && rewards.ReadWarning != null)
            {
                newWondersWarned = true;
                ModLog.Warning("City Challenges: " + rewards.ReadWarning);
            }

            ModSettings settings = CityChallengesMod.Settings ?? new ModSettings();
            WonderStep step = WonderMonth.Run(rewards, CityChallengesMod.Wonders, LevelNow(), PathGame.TotalMonths(),
                WonderGame.Presence, settings.showNotices, WonderGame.Open, undatedLevels);

            foreach (Notice notice in step.Notices)
            {
                Notice shown = notice;
                // 1.7: a ready wonder goes to the unlock card, not to a text notice.
                if (shown.Kind == NoticeKind.WonderReady)
                {
                    string wonder = shown.WonderId;
                    ModLog.Try("Unlock card queue", () => UnlockCard.Enqueue(wonder));
                    continue;
                }
                ModLog.Try("Wonder notice", () => notices.Add(NoticeText.Of(shown)));
            }
            foreach (string line in step.Log)
            {
                string text = line;
                ModLog.Try("Wonder log", () => ModLog.Info(text));
            }
            if (step.FireworksStars > 0) fireworksStars = Math.Max(fireworksStars, step.FireworksStars);
            // A log line means that a record changed: the wonder line of the medal window is drawn again.
            if (step.Log.Count > 0) ChallengeWindow.Refresh();
            ModLog.Try("Wonder models", WonderModel.Refresh);
            WonderWindow.Refresh();
            UnlockCard.Refresh();
        }

        /// <summary>The wonder cards of the current city, for the medal window's line and the wonder window. Empty when there is none.</summary>
        /// <summary>The card of one wonder, for the unlock card (price, benefit, build button). Null when there is none.</summary>
        internal WonderCard UnlockCardOf(string id)
        {
            foreach (WonderCard card in WonderCards())
            {
                if (card.Id == id) return card;
            }
            return null;
        }

        /// <summary>True while a wonder can still get its card: no record yet, and a landmark only on the active path.</summary>
        internal bool UnlockDue(string id)
        {
            if (rewards == null || !rewards.Usable || id == null) return false;
            if (WonderRules.Find(rewards, id) != null) return false;
            WonderDefinition def = CityChallengesMod.Wonders == null ? null : CityChallengesMod.Wonders.Find(id);
            if (def == null) return false;
            return !def.IsLandmark || rewards.Path == def.Path;
        }

        /// <summary>True while a wonder has a "New" mark: the Monuments button shows it.</summary>
        internal bool HasNewWonders
        {
            get { return rewards != null && rewards.NewWonders.Count > 0; }
        }

        /// <summary>A copy of the "New" marks now, before the Monuments window clears them.</summary>
        internal List<string> NewWondersNow()
        {
            return rewards == null ? new List<string>() : new List<string>(rewards.NewWonders);
        }

        /// <summary>The Monuments window was opened: the "New" marks go.</summary>
        internal void ClearNewWonders()
        {
            if (rewards != null) rewards.NewWonders.Clear();
        }

        internal List<WonderCard> WonderCards()
        {
            if (rewards == null || CityChallengesMod.Wonders == null) return new List<WonderCard>();
            return WondersView.Cards(rewards, CityChallengesMod.Wonders, LevelNow(), WonderGame.Facts, ModTexts.Table, WonderMoney.Text);
        }

        /// <summary>
        /// The path step of one month (P2, P5 to P8, P11, P12): the notices, the payment and the festival demand.
        /// The game values are read only when a path is chosen and the benefits are on. Each part has its own try.
        /// </summary>
        private void PayPaths()
        {
            if (rewards == null || !rewards.Usable) return;

            ModSettings settings = CityChallengesMod.Settings ?? new ModSettings();

            // A city without a path is paid for its monuments too, so the month is read when there is a record of one.
            bool hasMonuments = rewards.Wonders.Count > 0;
            PathReading reading = (rewards.Path != null || hasMonuments) && settings.benefits ? PathGame.ReadMonth() : null;

            // Its own try: when the presence cannot be read, the monuments pay nothing and the path is still paid.
            double monumentPercent = 0;
            int landmarkPoint = 0;
            if (reading != null)
            {
                int month = reading.TotalMonths;
                ModLog.Try("Monument share", () => monumentPercent = MonumentIncome.Percent(rewards, CityChallengesMod.Wonders, month, WonderGame.Presence, WonderGame.Open));
                landmarkPoint = LandmarkPoint(month);
            }
            // A new mayor level gets this month, except in the first-check month (its levels come from the history).
            int levelMonth = undatedLevels ? -1 : PathGame.TotalMonths();
            PathsStep step = PathsMonth.Run(rewards, reading, LevelNow(), settings.benefits, settings.showNotices, monumentPercent, landmarkPoint, levelMonth, PathGame.TotalMonths());

            foreach (Notice notice in step.Notices)
            {
                Notice shown = notice;
                ModLog.Try("Path notice", () => notices.Add(NoticeText.Of(shown)));
            }

            if (reading != null) ModLog.Try("Path log", () => LogPaths(reading, step));
            if (step.PaymentTotal > 0) PathGame.Pay(step.PaymentTotal);
            if (step.FestivalDemand != null)
            {
                for (int i = 0; i < step.FestivalDemand.Length; i++) PathGame.AddDemand(i, step.FestivalDemand[i]);
            }
            ChallengeWindow.Refresh();
            PathWindow.Refresh();
        }

        /// <summary>One line for each month with a path or a monument payment: the game values and what the mod pays. Used to check the amounts.</summary>
        private void LogPaths(PathReading reading, PathsStep step)
        {
            // A month without a path and without a payment has no line.
            if (rewards.Path == null && !(step.PaymentTotal > 0)) return;

            var culture = System.Globalization.CultureInfo.InvariantCulture;
            string festival = step.FestivalDemand == null ? "none"
                : string.Join("/", step.FestivalDemand.Select(part => part.ToString("0", culture)));
            string room = string.Join("/", reading.Classes.Select(c => (c.MaxDemand - c.Demand).ToString("0", culture)));
            string path = rewards.Path ?? "none";
            double baseOf = rewards.Path == null ? 0 : PathsMonth.BaseOf(rewards.Path, reading);
            ModLog.Info(string.Format(culture,
                "City Challenges paths: month {0}, path {1}, base {2:0}, paid {3:0}, interest {4:0} of {5:0}, monuments {6:0}, tax income {7:0}, festival {8}, room {9}.",
                reading.TotalMonths, path, baseOf, step.PathPaid,
                step.InterestPaid, reading.DebtInterest, step.MonumentsPaid, reading.TotalTaxRevenue, festival, room));
        }

        /// <summary>The medal part of one month: the live check, and the history first when it is not checked yet.</summary>
        private void CountMedals()
        {
            undatedLevels = false;
            if (run == null || run.State.Unreadable != null) return;
            ModLog.Try("Rebuilt plots", AdvanceRebuilt);

            MonthReading live = CityReader.ReadMonth(run.LowriseHasGold);
            if (live == null) return;

            List<string> chaptersBefore = ChaptersAllGold();
            int levelBefore = LevelNow();
            MonthOutcome outcome = run.Month(live.Sample, () => HistoryReader.Read(live.Sample.TotalMonths, live.Sample.WithHelp));
            undatedLevels = outcome.FirstCheck;
            if (!outcome.Ran)
            {
                ModLog.Info("City Challenges: month " + live.Sample.TotalMonths + " not counted: " + outcome.Note + ".");
                ChallengeWindow.Refresh();
                FollowPanel.Refresh();
                return;
            }
            lastRead = live;

            if (outcome.FirstCheck)
                ModLog.Info("City Challenges: history checked, " + NoticePlanner.DistinctMedalCount(outcome.Awards) + " medal(s) in the first check.");
            foreach (MedalAward award in outcome.Awards) LogAward(award);

            Celebrate(outcome, chaptersBefore, levelBefore, live.Sample.TotalMonths);
            ChallengeWindow.Refresh();
            FollowPanel.Refresh();
        }

        /// <summary>
        /// The player confirmed a path. Checked again here (level, change rule, the game month). True when it was chosen.
        /// The city keeps the path from now on; the file is written at the next save.
        /// </summary>
        internal bool ChoosePath(string path)
        {
            if (rewards == null || !rewards.Usable) return false;

            int total = PathGame.TotalMonths();
            if (total < 0) return false;
            PathsRules.RaiseLevel(rewards, PathsRules.EffectiveLevel(rewards, LevelNow()), total);

            int monthsLeft;
            if (PathsRules.Check(rewards, rewards.HighestLevel, total, path, out monthsLeft) != ChoiceBlock.None) return false;

            PathsRules.Choose(rewards, path, total);
            ModSettings settings = CityChallengesMod.Settings ?? new ModSettings();
            if (settings.showNotices)
            {
                string name = path;
                ModLog.Try("Path chosen notice", () => notices.Add(ModTexts.Get(TextKeys.NoticePathChosen, ModTexts.Get(TextKeys.PathName(name)))));
            }
            ChallengeWindow.Refresh();
            PathWindow.Refresh();
            WonderWindow.Refresh();
            return true;
        }

        /// <summary>The path that fits the city now: the most medal points in its challenges. Null for none or a tie.</summary>
        internal string FitPath()
        {
            if (run == null) return null;
            return PathsRules.BestFit(id => PathsRules.PointsOf(run.State, id));
        }

        /// <summary>The mayor level from the medals now. -1 when there are no levels or no city.</summary>
        internal int MedalLevel()
        {
            return LevelNow();
        }

        /// <summary>
        /// Writes the medal file and the paths file into the new save folder. Works also when there is no runner or no state.
        /// When a file cannot be written, the previous file is copied into the new folder.
        /// Never throws. Writes one log line for each file that had a problem.
        /// </summary>
        /// <param name="folder">The folder of the new save for this mod.</param>
        /// <param name="modId">The mod id, the name of the mod's folder in the save.</param>
        internal static void SaveCity(string folder, string modId)
        {
            string noText;
            string text = TextForSave(out noText);
            SaveOne(folder, modId, CitySave.FileName, text, noText, "medal");

            string noRewards;
            string rewardsText = RewardsTextForSave(out noRewards);
            SaveOne(folder, modId, RewardsSave.FileName, rewardsText, noRewards, "paths");
        }

        /// <summary>Writes one file of the save, with its previous copy, and logs one line when something went wrong.</summary>
        private static void SaveOne(string folder, string modId, string fileName, string text, string noText, string label)
        {
            string previousProblem;
            string previous = PreviousSave.FindFile(modId, fileName, out previousProblem);
            string loadedFile = PreviousSave.LoadedFileAfterFailedLoad(fileName);
            SaveResult result = SaveWriter.Save(folder, text, previous, loadedFile, fileName, File.WriteAllText);
            string line = DescribeSaveProblem(noText, result, previousProblem, label);
            if (line != null) ModLog.Warning(line);
        }

        /// <summary>The text of the paths file, or null when there is none to write. The reason is set when it is null.</summary>
        private static string RewardsTextForSave(out string reason)
        {
            reason = null;
            try
            {
                ChallengeRunner runner = Current;
                if (runner == null)
                {
                    reason = "the mod has no city to save";
                    return null;
                }
                if (runner.rewards == null)
                {
                    reason = "the city has no path state";
                    return null;
                }
                string text = RewardsSave.Write(runner.rewards);
                if (text == null) reason = "the paths of this city may not be written by the mod";
                return text;
            }
            catch (Exception error)
            {
                reason = "the paths could not be prepared (" + error.GetType().Name + ")";
                return null;
            }
        }

        /// <summary>The text of the medal file, or null when there is none to write. The reason is set when it is null.</summary>
        private static string TextForSave(out string reason)
        {
            reason = null;
            try
            {
                ChallengeRunner runner = Current;
                if (runner == null)
                {
                    reason = "the mod has no city to save";
                    return null;
                }
                if (runner.state == null)
                {
                    reason = "the city has no medal state";
                    return null;
                }
                string text = CityLoad.Text(runner.state, runner.mayWrite);
                if (text == null) reason = "the save of this city may not be written by the mod";
                return text;
            }
            catch (Exception error)
            {
                reason = "the medals could not be prepared (" + error.GetType().Name + ")";
                return null;
            }
        }

        /// <summary>The one log line for a save that had a problem, or null when the save went well.</summary>
        private static string DescribeSaveProblem(string noText, SaveResult result, string previousProblem, string label)
        {
            if (result.Outcome == SaveOutcome.Written && noText == null) return null;

            var parts = new List<string>();
            if (noText != null) parts.Add(noText);
            if (result.WriteError != null) parts.Add("the " + label + " file could not be written (" + result.WriteError + ")");
            if (result.PartialError != null) parts.Add("a partial " + label + " file could not be removed (" + result.PartialError + ")");
            if (previousProblem != null) parts.Add(previousProblem);

            string outcome;
            switch (result.Outcome)
            {
                case SaveOutcome.KeptPrevious:
                    outcome = "the previous " + label + " file was kept";
                    break;
                case SaveOutcome.NoPreviousFile:
                    outcome = "there is no previous " + label + " file, so the new save has none";
                    break;
                case SaveOutcome.CopyFailed:
                    outcome = "the previous " + label + " file could not be copied (" + result.CopyError + "), so the new save has none";
                    break;
                case SaveOutcome.Unexpected:
                    outcome = "the new save has no " + label + " file";
                    break;
                default:
                    outcome = "the " + label + " file was written";
                    break;
            }
            return "City Challenges: " + string.Join("; ", parts) + "; " + outcome + ".";
        }

        /// <summary>Each frame: shows the next queued notice, and opens the window on its key.</summary>
        private void Update()
        {
            if (fileNoticeDue) ModLog.Try("File notice", ShowFileNotice);
            notices.Tick(Time.unscaledTime);
            if (windowKey != null && windowKey.Down) ChallengeWindow.Toggle();
            FollowPanel.Tick();
            UnlockCard.Tick();
            WelcomeGuide.Tick(Time.unscaledTime);
            WhatsNew.Tick(Time.unscaledTime);
            if (warmupRefreshDue) ModLog.Try("Warm-up refresh", AfterWarmup);
        }

        /// <summary>Waits until the loading screen is gone, so the notice is not shown behind it. Not tied to the notices option.</summary>
        private void ShowFileNotice()
        {
            if (!WelcomeGuide.CityOnScreen()) return;
            fileNoticeDue = false;
            notices.Add(ModTexts.Get(TextKeys.NoticeFileNotOpened));
        }

        /// <summary>
        /// The first frame in which the city is no longer warming up: the window and the panel are drawn once more,
        /// so the year and the values come from the city and not from the empty start.
        /// </summary>
        private void AfterWarmup()
        {
            World world = World._;
            if (world == null || World.cityWarmingUp) return;

            warmupRefreshDue = false;
            displayRead = null;
            FollowPanel.Refresh();
            ChallengeWindow.Refresh();
        }

        /// <summary>
        /// Notices, fireworks and the prize of one month. Each step has its own try: a missing game member
        /// in one step does not stop the others.
        /// </summary>
        private void Celebrate(MonthOutcome outcome, List<string> chaptersBefore, int levelBefore, int totalMonths)
        {
            ModSettings settings = CityChallengesMod.Settings ?? new ModSettings();

            double loan = 0;
            if (settings.prize) ModLog.Try("Automatic loan", () => loan = Rewards.AutoLoan());

            NoticePlan plan = NoticePlanner.Plan(catalog, outcome.Awards, outcome.FirstCheck, chaptersBefore,
                ChaptersAllGold(), settings.showNotices, settings.prize, loan);

            int levelAfter = LevelNow();
            if (levelBefore >= 0 && levelAfter >= 0)
            {
                ModLog.Try("Level plan", () => plan = LevelPlanner.Plan(plan, CityChallengesMod.Levels, levelBefore, levelAfter,
                    outcome.FirstCheck, totalMonths, settings.showNotices, settings.yearlyFireworks));
            }

            bool paid = plan.PrizeTotal <= 0 || ModLog.Try("Prize", () => Rewards.Pay(plan.PrizeTotal));
            foreach (Notice notice in plan.Notices)
            {
                if (notice.Kind == NoticeKind.Prize && !paid) continue;
                Notice shown = notice;
                ModLog.Try("Notice", () => notices.Add(NoticeText.Of(shown)));
            }

            // The show is launched once at the end of the month (MonthStarted), with the largest number of stars.
            if (plan.FireworksStars > 0) fireworksStars = Math.Max(fireworksStars, plan.FireworksStars);
        }

        /// <summary>The point of the active path from its landmark this month. Its own try: zero when the read fails.</summary>
        internal int LandmarkPoint(int month)
        {
            int point = 0;
            if (rewards == null || !rewards.Usable || CityChallengesMod.Wonders == null) return 0;
            ModLog.Try("Landmark point", () => point = LandmarkRules.Point(rewards, CityChallengesMod.Wonders, month, WonderGame.Presence, WonderGame.Open));
            return point;
        }

        /// <summary>The mayor level of the city now. -1 when there are no levels or it could not be read.</summary>
        internal int LevelNow()
        {
            int level = -1;
            LevelTable table = CityChallengesMod.Levels;
            if (table == null || catalog == null || run == null) return level;
            ModLog.Try("Level", () => level = Levels.StatusOf(table, catalog, run.State).Level);
            return level;
        }

        /// <summary>The chapters that are all gold now.</summary>
        /// <summary>1.7: "rebuilt" is shown only with Fire Department (its lot slot is present).</summary>
        private static bool ShownNow(ChallengeDefinition def)
        {
            return def.Metric != Metric.RebuiltLots || LotReader.Present();
        }

        private List<string> ChaptersAllGold()
        {
            var done = new List<string>();
            if (catalog == null || run == null) return done;
            foreach (string chapter in catalog.Challenges.Select(c => c.Chapter).Distinct())
            {
                if (run.Engine.IsChapterAllGold(chapter, ShownNow)) done.Add(chapter);
            }
            return done;
        }

        private void Unload()
        {
            run = null;
            state = null;
            mayWrite = false;
            catalog = null;
            rewards = null;
            displayRead = null;
            lastRead = null;
            warmupRefreshDue = false;
            fileNoticeDue = false;
            notices.Clear();
        }

        private static void LogAward(MedalAward award)
        {
            ModLog.Info("City Challenges medal: " + award.ChallengeId + " " + award.Level + " in month " + award.Month
                + (award.FromHistory ? ", from history" : "") + (award.WithHelp ? ", with help" : "") + ".");
        }

        /// <summary>1.7: the rebuilt count of the city for the sample. Null when no fire service has its lot slot.</summary>
        internal static int? RebuiltCountNow()
        {
            ChallengeRunner runner = Current;
            if (runner == null || runner.run == null || !LotReader.Present()) return null;
            return runner.run.State.Rebuilt.Count;
        }

        /// <summary>1.7: the rebuilt plots move once a month, before the sample is read. Nothing moves without the lot slot.</summary>
        private void AdvanceRebuilt()
        {
            World world = World._;
            if (world == null || run == null || !LotReader.Present()) return;
            RebuiltState rebuilt = run.State.Rebuilt;
            if (rebuilt.Month == world.totalMonths) return;
            RebuiltRules.Advance(rebuilt, LotReader.PlotStateOf, LotReader.HeldPlots());
            rebuilt.Month = world.totalMonths;
        }

        /// <summary>1.7: the path percent of the city now, with the landmark point, as the path window shows it. 0 with no path.</summary>
        internal int PathPercentNow()
        {
            if (PathState == null || PathState.Path == null) return 0;
            int step = Math.Max(1, PathsRules.StepOf(Math.Max(PathState.HighestLevel, LevelNow())));
            int percent = PathsRules.PathPercent(PathState.Path, step);
            if (percent <= 0) return 0;
            return percent + Math.Max(0, LandmarkPoint(PathGame.TotalMonths()));
        }

        /// <summary>1.7: the chronicle of the city now, newest first. Empty when there is no city.</summary>
        internal IList<ChronicleEntry> ChronicleNow()
        {
            if (run == null || PathState == null) return new List<ChronicleEntry>();
            return ChronicleRules.Build(PathState, run.State, CityChallengesMod.Wonders, CityChallengesMod.Levels, ModTexts.Table, PathGame.TotalMonths());
        }
    }
}
