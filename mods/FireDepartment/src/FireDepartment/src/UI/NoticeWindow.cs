using System;
using FireDepartment.Core;
using FireDepartment.Game;
using TMPro;
using UnityEngine;

namespace FireDepartment.UI
{
    /// <summary>
    /// A window with one text and one or two buttons, and no picture: the note on another source of fire stations, and the
    /// request for a vote on Steam. It opens when the city is on screen and no other window is open, and it closes when the
    /// player does something else in the game, as the guide does.
    /// </summary>
    internal sealed class NoticeWindow
    {
        private const float TextWidth = 1120f;
        private const float TextHeight = 260f;
        private const float ButtonGap = 16f;
        private const float ButtonWidth = 320f;
        private const float TwoButtonWidth = 440f;
        private const float ButtonHeight = 72f;
        private const float FrameWidth = 96f; // of a window of the game, both sides
        private const float FrameHeight = 168f;
        private const ulong WorkshopItem = 3861396708UL;

        private static NoticeWindow current;
        private static bool otherSourceShown; // once in each session of the game
        private static bool gameStationsShown; // once in each session, until a button is pressed

        private readonly RectTransform window;
        private readonly GameScreen openedWith = GameScreen.Now();

        private NoticeWindow(string title, string text, string first, Action firstClick, string second, Action secondClick)
        {
            SGModUIResources kit = SGModUIResources._;
            float buttonTop = TextHeight + ButtonGap;
            window = kit.CreateWindow(title, TextWidth + FrameWidth, buttonTop + ButtonHeight + FrameHeight, out RectTransform content,
                Done);
            Texts.FitTitle(window);

            Texts.Fit(kit.CreateLabel(content, text, 0f, 0f, TextWidth, TextHeight, 44f, TextAlignmentOptions.TopLeft, true));
            if (second == null)
            {
                Texts.Fit(kit.CreateButton(content, first, TextWidth - ButtonWidth, buttonTop, ButtonWidth, ButtonHeight,
                    () => ModLog.Try("Notice", () => Press(firstClick)), 32f));
                return;
            }
            Texts.Fit(kit.CreateButton(content, first, TextWidth - 2 * TwoButtonWidth - ButtonGap, buttonTop, TwoButtonWidth, ButtonHeight,
                () => ModLog.Try("Notice", () => Press(firstClick)), 32f));
            Texts.Fit(kit.CreateButton(content, second, TextWidth - TwoButtonWidth, buttonTop, TwoButtonWidth, ButtonHeight,
                () => ModLog.Try("Notice", () => Press(secondClick)), 32f));
        }

        /// <summary>True while a notice window is open.</summary>
        internal static bool IsOpen => current != null && current.window != null; // null window: its city is closed

        /// <summary>The note on another source has been shown in this session.</summary>
        internal static bool OtherSourceShown => otherSourceShown;

        /// <summary>The note has been shown in this session.</summary>
        internal static bool GameStationsShown => gameStationsShown;

        /// <summary>
        /// The question about the fire stations of the game. The buttons store the answer; a close stores nothing, so the random fires stay paused.
        /// </summary>
        internal static void OpenGameStations()
        {
            if (IsOpen) return;
            gameStationsShown = true; // it counts as shown from now on, even when the player closes it
            current = new NoticeWindow(Texts.Get("fd_guard_title"), Texts.Get("fd_guard_text"),
                Texts.Get("fd_guard_keep"), () => FireGuard.Choose(GuardChoice.KeepPaused),
                Texts.Get("fd_guard_use"), () => FireGuard.Choose(GuardChoice.UseModFires));
        }

        /// <summary>The note on another source of fire stations: this mod does not protect them in the save.</summary>
        internal static void OpenOtherSource()
        {
            if (IsOpen) return;
            otherSourceShown = true; // it counts as shown from now on, even when the player does something else
            current = new NoticeWindow(Texts.Get("fd_other_title"), Texts.Get("fd_other_text"), Texts.Get("fd_guide_close"), null, null, null);
        }

        /// <summary>Stations of the save stay police stations, because the mod could not start them.</summary>
        internal static void OpenLostStations(int count)
        {
            if (IsOpen) return;
            current = new NoticeWindow(Texts.Get("fd_lost_title"), count == 1 ? Texts.Get("fd_lost_text_one") : Texts.Get("fd_lost_text", count), Texts.Get("fd_guide_close"), null, null, null);
        }

        /// <summary>The request for a vote on Steam. It is asked only once: opening the window sets the setting.</summary>
        internal static void OpenVote()
        {
            if (IsOpen) return;
            Settings.Current.voteAsked = true;
            Settings.Save();
            current = new NoticeWindow(Texts.Get("fd_vote_title"), Texts.Get("fd_vote_text"),
                Texts.Get("fd_vote_open"), () => SGWorkshop.OpenItemPage(WorkshopItem),
                Texts.Get("fd_vote_no"), null);
        }

        /// <summary>Each frame: the window closes when the player does something else in the game.</summary>
        internal static void Tick()
        {
            if (IsOpen && !GameScreen.Now().Equals(current.openedWith)) current.Close();
        }

        private static void Press(Action action)
        {
            action?.Invoke();
            if (IsOpen) current.Close();
        }

        private void Done()
        {
            if (current == this) current = null;
        }

        private void Close() => SGModUIResources.CloseWindow(window.gameObject, Done);
    }
}
