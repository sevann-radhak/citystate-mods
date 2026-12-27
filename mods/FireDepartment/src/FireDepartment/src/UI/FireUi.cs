using System;
using FireDepartment.Core;
using FireDepartment.Game;
using UnityEngine;

namespace FireDepartment.UI
{
    /// <summary>
    /// Drives the screen parts of the mod each frame. The game does not protect Update and LateUpdate, so each part has its own
    /// try/catch: an error turns off nothing but is written one time.
    /// </summary>
    internal sealed class FireUi : MonoBehaviour
    {
        // Seconds. City Advisor opens its start window after 3 s, on top of all other windows. A long frame after the load is no wait.
        private const float GuideDelay = 4f, LongestFrame = 0.1f;

        // A notice of the mod, in the order of the rules: the note on another source of fire stations, then the vote.
        // The game's own fire stations get the place of the note on another source.
        private enum Notice { None, LostStations, GameStations, OtherSource, Vote }

        private SGCodeMod mod;
        private FireRunner runner;
        private OverlayCanvas canvas;
        private FireIcons icons;
        private FireMessages messages;
        private FireReport report;
        private SafetyMap map;
        private float guideWait, noticeWait;
        private bool savedFiresShown;
        private bool voteDue; // a real fire was saved: the vote is asked when the window can open

        /// <summary>The scene is ready. The object belongs to the scene, so the next city makes a new one.</summary>
        internal static void Create(SGCodeMod mod)
        {
            if (FireRunner.Current == null) return; // its error is in the log
            Sprites.Load(mod.Folder);
            var ui = new GameObject("Fire Department UI").AddComponent<FireUi>();
            ui.mod = mod;
            ui.runner = FireRunner.Current;
            ui.canvas = new OverlayCanvas("Fire Department Overlay");
            ui.icons = new FireIcons(ui.canvas);
            ui.messages = new FireMessages(ui.canvas);
            ModLog.Try("Fire report", () => ui.report = new FireReport(ui.canvas));
            ui.runner.Ended += (fire, outcome) => ModLog.Try("Fire report", () => ui.report?.OnEnded(ui.runner, fire, outcome));
            ui.runner.Started += fire => ModLog.Try("Fire messages", () => ui.messages.OnStarted(fire));
            ui.runner.Ended += (fire, outcome) => ModLog.Try("Fire messages", () => ui.messages.OnEnded(fire, outcome));
            ui.runner.Ended += (fire, outcome) => ModLog.Try("Vote", () =>
            {
                Settings settings = Settings.Current;
                if (VoteRules.Asks(settings.voteAsked, GuideWindow.ShownThisSession, fire.Drill, fire.Level, outcome == FireOutcome.Saved,
                    settings.messages == MessageMode.All)) ui.voteDue = true;
            });
            ui.map = SafetyMap.Create(mod);
        }

        private void Update()
        {
            try
            {
                canvas.Follow();
                if (!savedFiresShown && runner.enabled) ShowSavedFires();
                messages.Tick(runner.State.Active);
            }
            catch (Exception ex)
            {
                ModLog.Error("Fire messages", ex);
            }

            try
            {
                report?.Tick();
            }
            catch (Exception ex)
            {
                ModLog.Error("Fire report", ex);
            }

            try
            {
                map?.Tick();
            }
            catch (Exception ex)
            {
                ModLog.Error("Fire safety map", ex);
            }

            try
            {
                GuideWindow.Tick();
                GuideWindow.Kind? due = GuideWindow.Due;
                guideWait = due != null && GuideWindow.CanOpen ? guideWait + Mathf.Min(Time.unscaledDeltaTime, LongestFrame) : 0f;
                if (guideWait >= GuideDelay && due != null) GuideWindow.Open(mod, due.Value);
            }
            catch (Exception ex)
            {
                ModLog.Error("Guide", ex);
            }

            try
            {
                NoticeWindow.Tick();
                Notice due = NextNotice();
                noticeWait = due != Notice.None && GuideWindow.CanOpen ? noticeWait + Mathf.Min(Time.unscaledDeltaTime, LongestFrame) : 0f;
                if (noticeWait >= GuideDelay && due != Notice.None) Open(due);
            }
            catch (Exception ex)
            {
                ModLog.Error("Notice", ex);
            }
        }

        // The notice that may open now. None while a guide or "What's new" card is due: the notice comes after it.
        private Notice NextNotice()
        {
            if (GuideWindow.Due != null || NoticeWindow.IsOpen) return Notice.None;
            if (StationSaves.NotRestored > 0) return Notice.LostStations;
            if (FireGuard.GameStations)
            {
                if (FireGuard.Choice == GuardChoice.NotAsked && !NoticeWindow.GameStationsShown) return Notice.GameStations;
            }
            else if (StationContent.Official && !NoticeWindow.OtherSourceShown)
            {
                return Notice.OtherSource;
            }
            bool vote = voteDue && !Settings.Current.voteAsked && !GuideWindow.ShownThisSession;
            return vote ? Notice.Vote : Notice.None;
        }

        private void Open(Notice notice)
        {
            if (notice == Notice.LostStations)
            {
                NoticeWindow.OpenLostStations(StationSaves.NotRestored);
                StationSaves.NotRestored = 0; // once for each load
                return;
            }
            if (notice == Notice.GameStations)
            {
                NoticeWindow.OpenGameStations();
                return;
            }
            if (notice == Notice.OtherSource)
            {
                NoticeWindow.OpenOtherSource();
                return;
            }
            voteDue = false;
            NoticeWindow.OpenVote();
        }

        // The city was saved while buildings burned: their messages come back.
        private void ShowSavedFires()
        {
            savedFiresShown = true;
            foreach (ActiveFire fire in runner.State.Active) messages.OnStarted(fire);
        }

        // After the camera has moved.
        private void LateUpdate()
        {
            try
            {
                icons.Update(runner.State.Active);
            }
            catch (Exception ex)
            {
                ModLog.Error("Fire icons", ex);
            }
        }
    }
}
