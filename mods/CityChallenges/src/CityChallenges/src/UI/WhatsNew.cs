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
        private static readonly GuideTiming Timing = new GuideTiming();
        private static bool broken;

        /// <summary>True while the card is on screen.</summary>
        internal static bool IsOpen
        {
            get { return GuideWindow.IsOpen; }
        }

        /// <summary>Each frame: opens the card once it is due. Stops for the session after an error.</summary>
        internal static void Tick(float now)
        {
            GuideWindow.Watch();
            if (broken || IsOpen || ChallengeRunner.Current == null) return;
            ModSettings settings = CityChallengesMod.Settings;
            if (settings == null || !WhatsNewRule.Due(settings.guideSeen, settings.seenVersion)) return;

            try
            {
                if (!Timing.Step(now, WelcomeGuide.CityOnScreen())) return;

                // The texts depend on the version seen before this one. The version is counted as seen when the card closes.
                string[] keys = WhatsNewRule.KeysFor(settings.seenVersion);
                Timing.Reset();
                Open(keys, settings.seenVersion);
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
            return GuideWindow.CloseIfOpen();
        }

        /// <summary>The scene unloads: close the card, and let the next city wait again.</summary>
        internal static void Forget()
        {
            GuideWindow.Forget();
            Timing.Reset();
            broken = false;
        }

        /// <summary>Opens the card: one window with a card for each key (the text and its picture), as the guide.</summary>
        private static void Open(string[] keys, string seenVersion)
        {
            GuideWindow.Open(ModTexts.Get(TextKeys.WhatsNewTitle, ModInfo.Version), keys, WhatsNewRule.PicturesFor(seenVersion), MarkSeen);
        }

        /// <summary>Runs when the card closes by the player: this version is seen.</summary>
        private static void MarkSeen()
        {
            ModSettings settings = CityChallengesMod.Settings;
            if (settings == null) return;
            settings.seenVersion = WhatsNewRule.CardVersion;
            OptionsFile.Save();
        }
    }
}
