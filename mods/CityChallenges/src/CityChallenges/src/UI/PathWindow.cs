using System;
using CityChallenges.Core;
using CityChallenges.Game;
using CityChallenges.Logic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CityChallenges.UI
{
    /// <summary>
    /// The path window: five rows, one for each path, and the footer with the rules and the last month's amounts.
    /// The rules are in PathsView and PathsRules (Core and Logic); this class only draws the rows it gives.
    /// The first click on "Choose" asks for "Confirm"; the second click chooses the path.
    /// </summary>
    internal static class PathWindow
    {
        private const float WindowWidth = 1200f;
        private const float WindowHeight = 1150f;
        private const float BodyWidth = 1104f;
        private const float BodyHeight = 1000f;
        private const float RowTop = 20f;
        private const float RowHeight = 124f;
        private const float FooterGap = 50f;

        private static RectTransform root;
        private static RectTransform body;

        /// <summary>The path whose first click was made. Its button says "Confirm". Null when none.</summary>
        private static string pending;

        /// <summary>True while the window is on screen.</summary>
        internal static bool IsOpen
        {
            get { return root != null; }
        }

        /// <summary>The "Paths" button: open when closed, close when open.</summary>
        internal static void Toggle()
        {
            if (IsOpen) Close();
            else Open();
        }

        /// <summary>Escape: closes the window when it is open. True only when this call closed it.</summary>
        internal static bool CloseIfOpen()
        {
            if (!IsOpen) return false;
            Close();
            return true;
        }

        /// <summary>Called when the paths change and when the language changes. Rebuilds the window only when it is open.</summary>
        internal static void Refresh()
        {
            if (IsOpen) Rebuild();
        }

        /// <summary>The scene unloads: close the window and drop its objects.</summary>
        internal static void Forget()
        {
            if (IsOpen) Close();
            root = null;
            body = null;
            pending = null;
        }

        private static void Open()
        {
            ChallengeRunner runner = ChallengeRunner.Current;
            if (runner == null || runner.PathState == null) return;

            root = SGModUIResources._.CreateWindow(ModTexts.Get(TextKeys.PathTitle), WindowWidth, WindowHeight,
                out RectTransform content, OnClosed);
            body = SGModUIResources.CreateContainer(content, "Paths", 0f, 0f, BodyWidth, BodyHeight);
            WindowFront.Attach(root);
            pending = null;
            Rebuild();
        }

        private static void Close()
        {
            SGModUIResources.CloseWindow(root.gameObject, OnClosed);
        }

        /// <summary>Called by the game's close button, by Escape, or by our own Close.</summary>
        private static void OnClosed()
        {
            root = null;
            body = null;
            pending = null;
        }

        private static void Rebuild()
        {
            if (!IsOpen) return;
            ChallengeRunner runner = ChallengeRunner.Current;
            if (runner == null || runner.PathState == null)
            {
                Close();
                return;
            }

            ClearChildren(body);
            ModSettings settings = CityChallengesMod.Settings ?? new ModSettings();
            int months = Math.Max(0, PathGame.TotalMonths());
            PathWindowView view = PathsView.Window(runner.PathState, runner.MedalLevel(), months, runner.FitPath(), pending,
                settings.benefits, ModTexts.Table, runner.LandmarkPoint(months));

            SGModUIResources kit = SGModUIResources._;
            if (view.Locked != null)
            {
                Fit.MainText(kit.CreateLabel(body, view.Locked, 0f, RowTop, BodyWidth, 60f, 32f, TextAlignmentOptions.MidlineLeft, true));
                Fit.Readable(root);
                return;
            }

            float y = RowTop;
            foreach (PathRowView row in view.Rows)
            {
                AddRow(kit, row, y);
                y += RowHeight;
            }
            foreach (string line in view.Footer)
            {
                Fit.SmallText(kit.CreateLabel(body, line, 0f, y, BodyWidth, 44f, 26f, TextAlignmentOptions.MidlineLeft, true));
                y += FooterGap;
            }
            Fit.Readable(root);
        }

        private static void AddRow(SGModUIResources kit, PathRowView row, float y)
        {
            string id = row.Id;
            Fit.MainText(kit.CreateLabel(body, row.Name, 30f, y, 560f, 48f, 36f));
            Fit.SmallText(kit.CreateLabel(body, row.Effect, 30f, y + 52f, 760f, 40f, 26f, TextAlignmentOptions.MidlineLeft, true));

            if (row.Mark != null) Fit.MainText(kit.CreateLabel(body, row.Mark, 620f, y, 260f, 44f, 28f));

            if (row.Button != null)
            {
                Button button = Fit.Label(kit.CreateButton(body, row.Button, 900f, y + 6f, 180f, 56f, () => OnChoose(id), 28f));
                button.interactable = row.ButtonEnabled;
            }

            if (row.WaitText != null)
                Fit.SmallText(kit.CreateLabel(body, row.WaitText, 30f, y + 92f, 760f, 32f, 24f));
        }

        /// <summary>The first click asks for confirmation; the second click chooses the path.</summary>
        private static void OnChoose(string id)
        {
            ChallengeRunner runner = ChallengeRunner.Current;
            if (runner == null) return;

            if (pending == id)
            {
                pending = null;
                ModLog.Try("Choose path", () => runner.ChoosePath(id));
                return;
            }
            pending = id;
            Rebuild();
        }

        private static void ClearChildren(RectTransform parent)
        {
            for (int i = parent.childCount - 1; i >= 0; i--)
            {
                GameObject child = parent.GetChild(i).gameObject;
                child.SetActive(false);
                UnityEngine.Object.Destroy(child);
            }
        }
    }
}
