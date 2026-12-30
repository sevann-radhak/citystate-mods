using System.Collections.Generic;
using CityChallenges.Core;
using CityChallenges.Game;
using TMPro;
using UnityEngine;

namespace CityChallenges.UI
{
    /// <summary>
    /// The mayor's chronicle (1.7): one list of the facts of the city, newest year first, with a heading for each year and
    /// one group "Before the chronicle" for the undated facts. The list is built when the window opens, not each month.
    /// Escape closes only this window. The rules are in <see cref="ChronicleRules"/>.
    /// </summary>
    internal static class ChronicleWindow
    {
        private const float WindowWidth = 1200f;
        private const float WindowHeight = 1000f;
        private const float BodyWidth = 1104f;
        private const float BodyHeight = 832f;
        private const float RowHeight = 40f;
        private const float MonthWidth = 220f;

        private static RectTransform root;
        private static RectTransform body;

        /// <summary>True while the window is on screen.</summary>
        internal static bool IsOpen
        {
            get { return root != null; }
        }

        /// <summary>The "Chronicle" button: open when closed, close when open.</summary>
        internal static void Toggle()
        {
            if (IsOpen) Close();
            else Open();
        }

        /// <summary>Escape: closes this window when it is open. True only when this call closed it.</summary>
        internal static bool CloseIfOpen()
        {
            if (!IsOpen) return false;
            Close();
            return true;
        }

        /// <summary>The scene unloads: close the window and drop its objects.</summary>
        internal static void Forget()
        {
            if (IsOpen) Close();
            root = null;
            body = null;
        }

        private static void Open()
        {
            ChallengeRunner runner = ChallengeRunner.Current;
            if (runner == null || runner.PathState == null) return;

            root = SGModUIResources._.CreateWindow(ModTexts.Get(TextKeys.ChronicleTitle), WindowWidth, WindowHeight,
                out RectTransform content, OnClosed);
            body = SGModUIResources.CreateContainer(content, "Chronicle", 0f, 0f, BodyWidth, BodyHeight);
            WindowFront.Attach(root);
            Build(runner.ChronicleNow());
        }

        private static void Build(IList<ChronicleEntry> entries)
        {
            SGModUIResources kit = SGModUIResources._;
            if (entries.Count == 0)
            {
                Fit.SmallText(kit.CreateLabel(body, ModTexts.Get(TextKeys.ChronicleEmpty), 0f, 0f, BodyWidth, 40f, 28f));
                Fit.Readable(root);
                return;
            }

            kit.CreateScrollList(body, 0f, 0f, BodyWidth, BodyHeight, out RectTransform list);
            int? year = null;
            bool beforeHeading = false;
            foreach (ChronicleEntry entry in entries)
            {
                if (entry.Month < 0)
                {
                    if (!beforeHeading)
                    {
                        beforeHeading = true;
                        Heading(list, ModTexts.Get(TextKeys.ChronicleBefore));
                    }
                }
                else if (year != entry.Month / 12)
                {
                    year = entry.Month / 12;
                    Heading(list, ModTexts.Get(TextKeys.WindowHeader, year.Value));
                }
                Line(list, entry);
            }
            Fit.Readable(root);
        }

        private static void Heading(RectTransform list, string text)
        {
            RectTransform slot = SGModUIResources.AddRow(list, RowHeight);
            Fit.MainText(SGModUIResources._.CreateLabel(slot, text, 0f, 0f, BodyWidth, RowHeight, 30f));
        }

        private static void Line(RectTransform list, ChronicleEntry entry)
        {
            RectTransform slot = SGModUIResources.AddRow(list, RowHeight);
            SGModUIResources kit = SGModUIResources._;
            if (entry.Month >= 0)
            {
                TMP_Text month = kit.CreateLabel(slot, ModTexts.Get(TextKeys.ChronicleMonth, entry.Month % 12 + 1), 0f, 0f, MonthWidth, RowHeight, 26f);
                Fit.SmallText(month);
            }
            string text = entry.FromHistory ? entry.Text + " (" + ModTexts.Get(TextKeys.ChronicleHistory) + ")" : entry.Text;
            Fit.SmallText(kit.CreateLabel(slot, text, MonthWidth, 0f, BodyWidth - MonthWidth, RowHeight, 26f,
                TextAlignmentOptions.MidlineLeft, true));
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
        }
    }
}
