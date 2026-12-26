using CityChallenges.Core;
using CityChallenges.Game;

namespace CityChallenges.UI
{
    /// <summary>The options of the mod, on the game's settings page. Each change is saved at once.</summary>
    internal static class OptionsPage
    {
        internal static void Build(SGModSettingsUI ui)
        {
            ModSettings settings = CityChallengesMod.Settings ?? new ModSettings();

            ui.AddToggle(ModTexts.Get(TextKeys.OptionPanel), settings.showPanel, on =>
            {
                settings.showPanel = on;
                OptionsFile.Save();
                FollowPanel.Refresh();
            });
            ui.AddToggle(ModTexts.Get(TextKeys.OptionNotices), settings.showNotices, on =>
            {
                settings.showNotices = on;
                OptionsFile.Save();
            });
            ui.AddToggle(ModTexts.Get(TextKeys.OptionYearly), settings.yearlyFireworks, on =>
            {
                settings.yearlyFireworks = on;
                OptionsFile.Save();
            });
            ui.AddToggle(ModTexts.Get(TextKeys.OptionBenefits), settings.benefits, on =>
            {
                settings.benefits = on;
                OptionsFile.Save();
            });
            ui.AddToggle(ModTexts.Get(TextKeys.OptionPrize), settings.prize, on =>
            {
                settings.prize = on;
                OptionsFile.Save();
            });
            ui.AddButton(ModTexts.Get(TextKeys.OptionGuide), () => ModLog.Try("Welcome guide", WelcomeGuide.Open));
        }
    }
}
