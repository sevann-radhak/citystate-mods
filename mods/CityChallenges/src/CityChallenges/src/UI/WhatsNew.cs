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
    /// The "What's new" card: one text and a Close button. It opens once by itself for players who had an older version,
    /// with the same wait as the welcome guide. The rule is in Logic (WhatsNewRule).
    /// </summary>
    internal static class WhatsNew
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
        private static bool broken;

        /// <summary>True while the card is on screen.</summary>
        internal static bool IsOpen
        {
            get { return window != null; }
        }

        /// <summary>Each frame: opens the card once it is due. Stops for the session after an error.</summary>
        internal static void Tick(float now)
        {
            if (broken || IsOpen || ChallengeRunner.Current == null) return;
            ModSettings settings = CityChallengesMod.Settings;
            if (settings == null || !WhatsNewRule.Due(settings.guideSeen, settings.seenVersion)) return;

            try
            {
                if (!Timing.Step(now, WelcomeGuide.CityOnScreen())) return;

                Timing.Reset();
                settings.seenVersion = WhatsNewRule.CardVersion;
                OptionsFile.Save();
                Open();
            }
            catch (Exception error)
            {
                broken = true;
                ModLog.Error("What's new", error);
            }
        }

        /// <summary>Closes the card when it is open. True only when this call closed it (for Escape).</summary>
        internal static bool CloseIfOpen()
        {
            if (!IsOpen) return false;
            Close();
            return true;
        }

        /// <summary>The scene unloads: close the card, and let the next city wait again.</summary>
        internal static void Forget()
        {
            if (IsOpen) Close();
            OnClosed();
            Timing.Reset();
            broken = false;
        }

        private static void Open()
        {
            SGModUIResources kit = SGModUIResources._;
            window = kit.CreateWindow(ModTexts.Get(TextKeys.WhatsNewTitle, ModInfo.Version), ContentWidth + FrameWidth, ContentHeight + FrameHeight,
                out RectTransform content, OnClosed);

            Fit.MainText(kit.CreateLabel(content, ModTexts.Get(TextKeys.WhatsNew1), 0f, 0f, ContentWidth, TextHeight, 44f,
                TextAlignmentOptions.TopLeft, true));
            Fit.Label(kit.CreateButton(content, ModTexts.Get(TextKeys.GuideClose), ContentWidth - ButtonWidth, ButtonTop,
                ButtonWidth, ButtonHeight, () => ModLog.Try("What's new", () => CloseIfOpen()), 32f));
        }

        private static void Close()
        {
            SGModUIResources.CloseWindow(window.gameObject, OnClosed);
        }

        /// <summary>Called by the close button, by Close, or when the scene unloads.</summary>
        private static void OnClosed()
        {
            window = null;
        }
    }
}
