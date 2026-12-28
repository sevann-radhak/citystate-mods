using System;
using CityChallenges.Core;
using CityChallenges.Game;
using CityChallenges.Logic;
using UnityEngine;

namespace CityChallenges.UI
{
    /// <summary>
    /// The welcome guide: three cards, one text each, with Next and Close. It opens once by itself, 4 seconds after the
    /// city is on screen and when no other mod window is open. The options open it again at any time.
    /// The texts and the timing rules are in Logic (GuideCards, GuideTiming).
    /// </summary>
    internal static class WelcomeGuide
    {
        private static readonly GuideTiming Timing = new GuideTiming();
        private static bool broken;

        /// <summary>True while the guide is on screen.</summary>
        internal static bool IsOpen
        {
            get { return GuideWindow.IsOpen; }
        }

        /// <summary>Each frame: opens the guide once it is due. Stops for the session after an error.</summary>
        internal static void Tick(float now)
        {
            GuideWindow.Watch();
            if (broken || IsOpen || ChallengeRunner.Current == null) return;
            ModSettings settings = CityChallengesMod.Settings;
            if (settings == null || settings.guideSeen) return;

            try
            {
                if (!Timing.Step(now, CityOnScreen())) return;

                Timing.Reset();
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
            GuideWindow.Open(ModTexts.Get(TextKeys.GuideTitle), GuideCards.Keys, GuideCards.Pictures, MarkSeen);
        }

        /// <summary>Runs when the guide closes by the player. The guide and the version are seen: a new player never sees "What's new".</summary>
        private static void MarkSeen()
        {
            ModSettings settings = CityChallengesMod.Settings;
            if (settings == null) return;
            settings.guideSeen = true;
            settings.seenVersion = WhatsNewRule.CardVersion;
            OptionsFile.Save();
        }

        /// <summary>Closes the guide when it is open. True only when this call closed it (for Escape).</summary>
        internal static bool CloseIfOpen()
        {
            return GuideWindow.CloseIfOpen();
        }

        /// <summary>The scene unloads: close the guide, and let the next city wait again.</summary>
        internal static void Forget()
        {
            GuideWindow.Forget();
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
    }
}
