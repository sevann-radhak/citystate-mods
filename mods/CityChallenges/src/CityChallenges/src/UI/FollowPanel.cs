using System;
using System.Collections.Generic;
using System.Globalization;
using CityChallenges.Core;
using CityChallenges.Game;
using CityChallenges.Logic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace CityChallenges.UI
{
    /// <summary>
    /// The follow panel: up to three followed challenges, on the game's own screen canvas, under its windows and bars.
    /// Each line has the name, the value now, and the progress or status. The player can drag the panel; the place is saved.
    /// Hidden when nothing is followed, when the option is off, and when the game's screen parts are hidden.
    /// The rules are in the view model and in Logic (FollowLines, PanelPlace). This class only draws them.
    /// </summary>
    internal static class FollowPanel
    {
        private const float PanelWidth = 420f;
        private const float Pad = 14f;
        private const float LineGap = 12f;

        // One followed challenge: name, value, then the detail. A long status needs two lines.
        private const float LineHeight = 136f;
        private const float ValueY = 40f;
        private const float DetailY = 70f;
        private const float DetailHeight = 66f;

        private static Canvas canvas;
        private static RectTransform root;
        private static RectTransform panel;
        private static bool broken;

        /// <summary>Rebuilds the panel from the current state. Called at city ready, at each month change, and after a follow click or an option change.</summary>
        internal static void Refresh()
        {
            if (broken) return;
            try
            {
                Build();
            }
            catch (Exception error)
            {
                // Not fatal: the next refresh tries again.
                ModLog.Error("Follow panel", error);
            }
        }

        /// <summary>Each frame: keeps the panel inside the screen. It hides with the game's screen parts, as it is a part of them.</summary>
        internal static void Tick()
        {
            if (broken || root == null || canvas == null) return;
            try
            {
                PlaceAtSavedSpot();
            }
            catch (Exception error)
            {
                Stop(error);
            }
        }

        /// <summary>The scene unloads: drop the panel and its holder.</summary>
        internal static void Forget()
        {
            ClearPanel();
            if (root != null) Object.Destroy(root.gameObject);
            canvas = null;
            root = null;
            broken = false;
        }

        private static void Build()
        {
            ModSettings settings = CityChallengesMod.Settings ?? new ModSettings();
            List<FollowLine> lines = LinesToShow(settings);
            if (lines.Count == 0)
            {
                ClearPanel();
                return;
            }

            EnsureCanvas();
            ClearPanel();

            float height = Pad * 2f + lines.Count * LineHeight + (lines.Count - 1) * LineGap;
            SGModUIResources kit = SGModUIResources._;
            panel = kit.CreatePanel(root, 0f, 0f, PanelWidth, height);
            PlaceAtSavedSpot();
            PanelDrag drag = panel.gameObject.AddComponent<PanelDrag>();
            drag.Target = panel;

            for (int i = 0; i < lines.Count; i++)
            {
                FollowLine line = lines[i];
                float top = Pad + i * (LineHeight + LineGap);
                float width = PanelWidth - 2f * Pad;

                Fit.MainText(kit.CreateLabel(panel, line.Title, Pad, top, width, 40f, 34f));
                if (!string.IsNullOrEmpty(line.Value))
                {
                    Fit.SmallText(kit.CreateLabel(panel, line.Value, Pad, top + ValueY, width, 30f, 28f));
                }
                Fit.SmallText(kit.CreateLabel(panel, line.Detail, Pad, top + DetailY, width, DetailHeight, 26f,
                    TextAlignmentOptions.TopLeft, true));
            }
        }

        /// <summary>The lines of the followed challenges, or none when the panel is off or the city has no rules.</summary>
        private static List<FollowLine> LinesToShow(ModSettings settings)
        {
            ChallengeRunner runner = ChallengeRunner.Current;
            if (!settings.showPanel || runner == null || runner.Run == null || CityChallengesMod.Catalog == null)
            {
                return new List<FollowLine>();
            }
            CityRun run = runner.Run;
            if (run.State.Followed.Count == 0) return new List<FollowLine>();

            WindowView view = ViewBuilder.Build(CityChallengesMod.Catalog, run.Engine, run.State, runner.ViewSample(), ModTexts.Table, TransitReader.Present(), LotReader.Present());
            return FollowLines.For(view, run.State.Followed, ModTexts.Table, CultureInfo.CurrentCulture);
        }

        /// <summary>
        /// A full screen holder on the game's screen canvas, just above the layer of the map icons (or first, when that
        /// layer is elsewhere): the icons do not hide the text, and the game's windows stay above the panel.
        /// </summary>
        private static void EnsureCanvas()
        {
            if (root != null) return;

            canvas = MainInterface._.uiCanvas;
            var holder = new GameObject("City Challenges follow panel", typeof(RectTransform));
            root = (RectTransform)holder.transform;
            root.SetParent(canvas.transform, false);
            root.anchorMin = Vector2.zero;
            root.anchorMax = Vector2.one;
            root.offsetMin = Vector2.zero;
            root.offsetMax = Vector2.zero;
            root.SetSiblingIndex(IndexAboveMapIcons(canvas.transform, MainInterface._.alertCanvas));
        }

        /// <summary>The child position right after the branch that holds the map icons; 0 when the icons are not on this canvas.</summary>
        internal static int IndexAboveMapIcons(Transform screen, Canvas icons)
        {
            Transform branch = icons != null ? icons.transform : null;
            while (branch != null && branch.parent != screen) branch = branch.parent;
            int index = branch != null ? branch.GetSiblingIndex() + 1 : 0;
            ModLog.Info("Follow panel layer: child " + index + " of the screen canvas");
            return index;
        }

        /// <summary>
        /// Puts the panel at the saved place, or at the default place when there is none. The place is kept inside the screen.
        /// Called each frame, so a screen that changes size, or a canvas that is not sized yet, is handled.
        /// </summary>
        private static void PlaceAtSavedSpot()
        {
            if (panel == null || root == null) return;
            ModSettings settings = CityChallengesMod.Settings ?? new ModSettings();
            Vector2 screen = ScreenSize();
            PanelSpot spot = PanelPlace.Resolve(settings.panelX, settings.panelY, panel.rect.width, panel.rect.height,
                screen.x, screen.y);
            Vector2 wanted = new Vector2(spot.X, -spot.Y);
            if (panel.anchoredPosition != wanted) panel.anchoredPosition = wanted;
        }

        /// <summary>
        /// The size of the screen in the units of the panel's canvas. Before the canvas is laid out, the screen size
        /// divided by the canvas scale is used.
        /// </summary>
        internal static Vector2 ScreenSize()
        {
            if (root.rect.width > 0f && root.rect.height > 0f) return root.rect.size;
            float scale = canvas.scaleFactor > 0f ? canvas.scaleFactor : 1f;
            return new Vector2(Screen.width / scale, Screen.height / scale);
        }

        private static void ClearPanel()
        {
            if (panel == null) return;
            panel.gameObject.SetActive(false);
            Object.Destroy(panel.gameObject);
            panel = null;
        }

        /// <summary>An error in the frame update: the panel is switched off for the session, and the error is logged once.</summary>
        private static void Stop(Exception error)
        {
            broken = true;
            ModLog.Error("Follow panel", error);
            ClearPanel();
        }

        /// <summary>
        /// Drags the panel. The place is the top left corner in screen units. The drag is divided by the canvas scale,
        /// and the place is saved when the drag ends.
        /// </summary>
        internal sealed class PanelDrag : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
        {
            internal RectTransform Target;

            public void OnBeginDrag(PointerEventData eventData)
            {
            }

            public void OnDrag(PointerEventData eventData)
            {
                if (Target == null) return;

                Canvas owner = Target.GetComponentInParent<Canvas>();
                float scale = owner != null && owner.scaleFactor > 0f ? owner.scaleFactor : 1f;
                Vector2 moved = Target.anchoredPosition + eventData.delta / scale;

                Vector2 screen = ScreenSize();
                PanelSpot spot = PanelPlace.Clamp(moved.x, -moved.y, Target.rect.width, Target.rect.height, screen.x, screen.y);
                Target.anchoredPosition = new Vector2(spot.X, -spot.Y);

                // The place is kept in the settings during the drag, so the frame update does not move it back.
                ModSettings settings = CityChallengesMod.Settings;
                if (settings != null)
                {
                    settings.panelX = spot.X;
                    settings.panelY = spot.Y;
                }
            }

            public void OnEndDrag(PointerEventData eventData)
            {
                OptionsFile.Save();
            }
        }
    }
}
