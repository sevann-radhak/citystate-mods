using FireDepartment.Core;
using FireDepartment.Game;

namespace FireDepartment.UI
{
    /// <summary>The options of the mod. A change is saved at once.</summary>
    internal static class OptionsPage
    {
        internal static void Build(SGModSettingsUI ui, SGCodeMod mod)
        {
            Settings settings = Settings.Current;
            ui.AddDropdown(Texts.Get("fd_opt_fires"),
                new[] { Texts.Get("fd_opt_fires_off"), Texts.Get("fd_opt_fires_low"), Texts.Get("fd_opt_fires_normal"), Texts.Get("fd_opt_fires_high"), Texts.Get("fd_opt_fires_dynamic") },
                (int)settings.fires,
                choice =>
                {
                    settings.fires = (FireFrequency)choice;
                    Settings.Save();
                });
            ui.AddToggle(Texts.Get("fd_opt_burn"), settings.buildingsBurnDown, on =>
            {
                settings.buildingsBurnDown = on;
                Settings.Save();
            });
            ui.AddToggle(Texts.Get("fd_opt_spread"), settings.spread, on =>
            {
                settings.spread = on;
                Settings.Save();
            });
            ui.AddToggle(Texts.Get("fd_opt_value"), settings.landValue, on =>
            {
                settings.landValue = on;
                Settings.Save();
            });
            ui.AddToggle(Texts.Get("fd_opt_trucks"), settings.trucks, on =>
            {
                settings.trucks = on;
                Settings.Save();
            });
            ui.AddToggle(Texts.Get("fd_opt_give_way"), settings.giveWay, on =>
            {
                settings.giveWay = on;
                Settings.Save();
            });
            ui.AddToggle(Texts.Get("fd_opt_siren"), settings.siren, on =>
            {
                settings.siren = on;
                Settings.Save();
            });
            ui.AddToggle(Texts.Get("fd_opt_fire_sounds"), settings.fireSounds, on =>
            {
                settings.fireSounds = on;
                Settings.Save();
            });
            ui.AddToggle(Texts.Get("fd_opt_radio"), settings.radio, on =>
            {
                settings.radio = on;
                Settings.Save();
            });
            ui.AddDropdown(Texts.Get("fd_opt_radio_volume"), new[] { "25 %", "50 %", "75 %", "100 %" }, settings.radioVolume, choice =>
            {
                settings.radioVolume = choice;
                Settings.Save();
            });
            ui.AddDropdown(Texts.Get("fd_opt_radio_calls"),
                new[] { Texts.Get("fd_opt_radio_calls_all"), Texts.Get("fd_opt_radio_calls_alarm"), Texts.Get("fd_opt_radio_calls_large") },
                (int)settings.radioCalls,
                choice =>
                {
                    settings.radioCalls = (RadioCalls)choice;
                    Settings.Save();
                });
            ui.AddToggle(Texts.Get("fd_opt_station"), settings.brickStation, on =>
            {
                settings.brickStation = on;
                Settings.Save();
            });
            ui.AddToggle(Texts.Get("fd_opt_parked"), settings.parkedTrucks, on =>
            {
                settings.parkedTrucks = on;
                Settings.Save();
            });
            ui.AddToggle(Texts.Get("fd_opt_public"), settings.publicBuildings, on =>
            {
                settings.publicBuildings = on;
                Settings.Save();
            });
            // Only when another mod protects landmarks: a landmark is never lost, and this decides whether fires start there.
            if (City.LandmarkOffers)
            {
                ui.AddToggle(Texts.Get("fd_opt_landmarks"), settings.landmarkFires, on =>
                {
                    settings.landmarkFires = on;
                    Settings.Save();
                });
            }
            // Only with fires of the game: on, the random fires of the mod run beside them.
            if (FireGuard.Found != GameFires.None)
            {
                ui.AddToggle(Texts.Get(FireGuard.GameStations ? "fd_guard_option" : "fd_guard_fires_option"), FireGuard.Answer == GuardChoice.UseModFires,
                    on => FireGuard.Choose(on ? GuardChoice.UseModFires : GuardChoice.KeepPaused));
            }
            ui.AddDropdown(Texts.Get("fd_opt_messages"),
                new[] { Texts.Get("fd_opt_messages_all"), Texts.Get("fd_opt_messages_losses"), Texts.Get("fd_opt_messages_none") },
                (int)settings.messages,
                choice =>
                {
                    settings.messages = (MessageMode)choice;
                    Settings.Save();
                });
            ui.AddToggle(Texts.Get("fd_opt_report"), settings.fireReport, on =>
            {
                settings.fireReport = on;
                Settings.Save();
            });
            ui.AddDropdown(Texts.Get("fd_opt_quality"),
                new[] { Texts.Get("fd_opt_quality_low"), Texts.Get("fd_opt_quality_normal"), Texts.Get("fd_opt_quality_high") },
                (int)settings.effectsQuality,
                choice =>
                {
                    settings.effectsQuality = (EffectsQuality)choice;
                    Settings.Save();
                });
            ui.AddToggle(Texts.Get("fd_opt_explosions"), settings.explosions, on =>
            {
                settings.explosions = on;
                Settings.Save();
            });
            ui.AddButton(Texts.Get("fd_opt_guide"), () => ModLog.Try("Guide", () => GuideWindow.Open(mod, GuideWindow.Kind.Guide)));
        }
    }
}
