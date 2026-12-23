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

        private SGCodeMod mod;
        private FireRunner runner;
        private OverlayCanvas canvas;
        private FireIcons icons;
        private FireMessages messages;
        private SafetyMap map;
        private float guideWait;
        private bool savedFiresShown;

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
            ui.runner.Started += fire => ModLog.Try("Fire messages", () => ui.messages.OnStarted(fire));
            ui.runner.Ended += (fire, outcome) => ModLog.Try("Fire messages", () => ui.messages.OnEnded(fire, outcome));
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
