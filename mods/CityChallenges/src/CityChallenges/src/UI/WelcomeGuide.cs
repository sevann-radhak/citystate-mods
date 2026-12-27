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
    /// The welcome guide: three cards, one text each, with Next and Close. It opens once by itself, 4 seconds after the
    /// city is on screen and when no other mod window is open. The options open it again at any time.
    /// The texts and the timing rules are in Logic (GuideCards, GuideTiming).
    /// </summary>
    internal static class WelcomeGuide
    {
        private const float ContentWidth = 1000f;
        private const float ContentHeight = 420f;
        private const float FrameWidth = 96f;  // the kit's window frame, both sides
        private const float FrameHeight = 168f; // the kit's window frame, title and bottom
        private const float TextHeight = 300f;
        private const float ButtonTop = 330f;
        private const float ButtonWidth = 320f;
        private const float ButtonHeight = 72f;

        private static readonly GuideTiming Timing = new GuideTiming();
        private static RectTransform window;
        private static TextMeshProUGUI text;
        private static TextMeshProUGUI counter;
        private static TextMeshProUGUI next;
        private static int card;
        private static bool broken;

        /// <summary>True while the guide is on screen.</summary>
        internal static bool IsOpen
        {
            get { return window != null; }
        }

        /// <summary>Each frame: opens the guide once it is due. Stops for the session after an error.</summary>
        internal static void Tick(float now)
        {
            if (broken || IsOpen || ChallengeRunner.Current == null) return;
            ModSettings settings = CityChallengesMod.Settings;
            if (settings == null || settings.guideSeen) return;

            try
            {
                if (!Timing.Step(now, CityOnScreen())) return;

                Timing.Reset();
                settings.guideSeen = true;
                // A new player never sees "What's new".
                settings.seenVersion = WhatsNewRule.CardVersion;
                OptionsFile.Save();
                Open();
            }
            catch (Exception error)
            {
                broken = true;
                ModLog.Error("Welcome guide", error);
            }
        }

        /// <summary>The guide opens now: from the options, or once by itself. Does nothing when it is already open.</summary>
        internal static void Open()
        {
            if (IsOpen) return;

            SGModUIResources kit = SGModUIResources._;
            card = 0;
            window = kit.CreateWindow(ModTexts.Get(TextKeys.ModName), ContentWidth + FrameWidth, ContentHeight + FrameHeight,
                out RectTransform content, OnClosed);

            WindowFront.Attach(window);
            text = kit.CreateLabel(content, "", 0f, 0f, ContentWidth, TextHeight, 44f, TextAlignmentOptions.TopLeft, true);
            Fit.MainText(text);
            counter = kit.CreateLabel(content, "", 0f, ButtonTop, 200f, ButtonHeight, 32f);
            Fit.SmallText(counter);

            Button button = kit.CreateButton(content, "", ContentWidth - ButtonWidth, ButtonTop, ButtonWidth, ButtonHeight,
                () => ModLog.Try("Welcome guide", Next), 32f);
            next = button.GetComponentInChildren<TextMeshProUGUI>(true);
            Fit.Label(button);
            Show();
        }

        /// <summary>Closes the guide when it is open. True only when this call closed it (for Escape).</summary>
        internal static bool CloseIfOpen()
        {
            if (!IsOpen) return false;
            Close();
            return true;
        }

        /// <summary>The scene unloads: close the guide, and let the next city wait again.</summary>
        internal static void Forget()
        {
            if (IsOpen) Close();
            OnClosed();
            Timing.Reset();
            broken = false;
        }

        /// <summary>The city is on screen and no window of the game or of a mod is open.</summary>
        internal static bool CityOnScreen()
        {
            DataUI data = DataUI._;
            if (data == null || !data.cityApproved) return false;
            if (MainInterface.loadingTime >= 0f) return false;
            return !AnyModWindow();
        }

        /// <summary>A window of the kit is open. Without the kit, treat it as open: nothing can be shown.</summary>
        private static bool AnyModWindow()
        {
            SGModUIResources kit = SGModUIResources._;
            if (kit == null || kit.parent == null) return true;
            foreach (Transform child in kit.parent)
            {
                if (child.gameObject.activeInHierarchy && child.name.StartsWith("Window ", StringComparison.Ordinal)) return true;
            }
            return false;
        }

        private static void Show()
        {
            text.text = ModTexts.Get(GuideCards.Keys[card]);
            counter.text = (card + 1) + "/" + GuideCards.Count;
            next.text = ModTexts.Get(GuideCards.ButtonKey(card));
        }

        private static void Next()
        {
            if (!IsOpen) return;
            card++;
            if (card < GuideCards.Count) Show();
            else Close();
        }

        private static void Close()
        {
            SGModUIResources.CloseWindow(window.gameObject, OnClosed);
        }

        /// <summary>Called by the close button, by Close, or when the scene unloads.</summary>
        private static void OnClosed()
        {
            window = null;
            text = null;
            counter = null;
            next = null;
        }
    }
}
