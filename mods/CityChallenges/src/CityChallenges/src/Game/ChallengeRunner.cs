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

        /// <summary>The rules of the current city. Null when there is no city that counts medals.</summary>
        internal CityRun Run
        {
            get { return run; }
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
            WelcomeGuide.Forget();
            WhatsNew.Forget();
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

        /// <summary>The city is ready: build the run from the save that was read (or a new city).</summary>
        internal void CityReady(ChallengeCatalog pack, LoadResult loaded)
        {
            state = loaded.State;
            mayWrite = loaded.CanCount;
            run = null;
            catalog = pack;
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
            if (catalog == null)
            {
                ModLog.Warning("City Challenges: the challenge pack is missing. No medals are counted.");
                return;
            }

            run = new CityRun(catalog, state, ModLog.Info);
            FollowPanel.Refresh();
        }

        /// <summary>One month change: the live check, and the history first when it is not checked yet.</summary>
        internal void MonthStarted()
        {
            displayRead = null;
            if (run == null || run.State.Unreadable != null) return;

            MonthReading live = CityReader.ReadMonth(run.LowriseHasGold);
            if (live == null) return;

            List<string> chaptersBefore = ChaptersAllGold();
            int levelBefore = LevelNow();
            MonthOutcome outcome = run.Month(live.Sample, () => HistoryReader.Read(live.Sample.TotalMonths, live.Sample.WithHelp));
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
        /// Writes the medal file into the new save folder. Works also when there is no runner or no state.
        /// When the medals cannot be written, the previous medal file is copied into the new folder.
        /// Never throws. Writes one log line when something went wrong.
        /// </summary>
        /// <param name="folder">The folder of the new save for this mod.</param>
        /// <param name="modId">The mod id, the name of the mod's folder in the save.</param>
        internal static void SaveCity(string folder, string modId)
        {
            string noText;
            string text = TextForSave(out noText);

            string previousProblem;
            string previous = PreviousSave.FindFile(modId, out previousProblem);

            string loadedFile = PreviousSave.LoadedFileAfterFailedLoad();
            SaveResult result = SaveWriter.Save(folder, text, previous, loadedFile, File.WriteAllText);
            string line = DescribeSaveProblem(noText, result, previousProblem);
            if (line != null) ModLog.Warning(line);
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
        private static string DescribeSaveProblem(string noText, SaveResult result, string previousProblem)
        {
            if (result.Outcome == SaveOutcome.Written && noText == null) return null;

            var parts = new List<string>();
            if (noText != null) parts.Add(noText);
            if (result.WriteError != null) parts.Add("the medal file could not be written (" + result.WriteError + ")");
            if (result.PartialError != null) parts.Add("a partial medal file could not be removed (" + result.PartialError + ")");
            if (previousProblem != null) parts.Add(previousProblem);

            string outcome;
            switch (result.Outcome)
            {
                case SaveOutcome.KeptPrevious:
                    outcome = "the previous medal file was kept";
                    break;
                case SaveOutcome.NoPreviousFile:
                    outcome = "there is no previous medal file, so the new save has none";
                    break;
                case SaveOutcome.CopyFailed:
                    outcome = "the previous medal file could not be copied (" + result.CopyError + "), so the new save has none";
                    break;
                case SaveOutcome.Unexpected:
                    outcome = "the new save has no medal file";
                    break;
                default:
                    outcome = "the medal file was written";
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

            if (plan.FireworksStars > 0)
                ModLog.Try("Fireworks", () => Rewards.Fireworks(plan.FireworksStars));
        }

        /// <summary>The mayor level of the city now. -1 when there are no levels or it could not be read.</summary>
        private int LevelNow()
        {
            int level = -1;
            LevelTable table = CityChallengesMod.Levels;
            if (table == null || catalog == null || run == null) return level;
            ModLog.Try("Level", () => level = Levels.StatusOf(table, catalog, run.State).Level);
            return level;
        }

        /// <summary>The chapters that are all gold now.</summary>
        private List<string> ChaptersAllGold()
        {
            var done = new List<string>();
            if (catalog == null || run == null) return done;
            foreach (string chapter in catalog.Challenges.Select(c => c.Chapter).Distinct())
            {
                if (run.Engine.IsChapterAllGold(chapter)) done.Add(chapter);
            }
            return done;
        }

        private void Unload()
        {
            run = null;
            state = null;
            mayWrite = false;
            catalog = null;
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
    }
}
