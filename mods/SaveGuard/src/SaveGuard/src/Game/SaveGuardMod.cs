using System.Runtime.CompilerServices;
using SaveGuard.Core;
using SaveGuard.UI;

namespace SaveGuard.Game
{
    public sealed class SaveGuardMod : SGCodeMod
    {
        private GuardRunner runner;

        public override void OnLoad() => Guard.Run(LoadStep, LogError);

        public override void OnSceneReady() => Guard.Run(SceneReadyStep, LogError);

        public override void OnCityReady(bool loadedFromSave) => Guard.Run(() => CityReadyStep(loadedFromSave), LogError);

        public override void OnSettingsUI(SGModSettingsUI ui) => Guard.Run(() => SettingsStep(ui), LogError);

        [MethodImpl(MethodImplOptions.NoInlining)]
        private void LoadStep() => runner = GuardRunner.Create(this);

        [MethodImpl(MethodImplOptions.NoInlining)]
        private void SceneReadyStep() => runner?.SceneReady();

        [MethodImpl(MethodImplOptions.NoInlining)]
        private void CityReadyStep(bool loadedFromSave) => runner?.CityReady(loadedFromSave);

        [MethodImpl(MethodImplOptions.NoInlining)]
        private void SettingsStep(SGModSettingsUI ui)
        {
            GuardView view = runner.Core.View;
            int backups = 0;
            foreach (CityView city in view.Cities) backups += city.Backups.Length;

            ui.AddText(Texts.Get("sg_opt_used", backups, Texts.Size(view.TotalSize), Texts.Size(runner.Core.LimitBytes)));
            ui.AddToggle(Texts.Get("sg_opt_enabled"), runner.Settings.enabled,
                v => Guard.Run(() => runner.SetEnabled(v), LogError));
            ui.AddSlider(Texts.Get("sg_opt_limit"), 2, 50, runner.Settings.limitGb,
                v => Guard.Run(() => runner.SetLimitGb((int)System.Math.Round(v)), LogError), true);
            ui.AddToggle(Texts.Get("sg_opt_max_on"), runner.Settings.maxOn,
                v => Guard.Run(() => runner.SetMaxOn(v), LogError));
            ui.AddSlider(Texts.Get("sg_opt_max"), LimitRules.SmallestCount, LimitRules.LargestCount, runner.Settings.maxBackups,
                v => Guard.Run(() => runner.SetMaxBackups((int)System.Math.Round(v)), LogError), true);
            ui.AddText(Texts.Get("sg_opt_max_note"));
            ui.AddToggle(Texts.Get("sg_opt_safe"), runner.Settings.safeStart,
                v => Guard.Run(() => runner.SetSafeStart(v), LogError));
            ui.AddToggle(Texts.Get("sg_opt_update"), runner.Settings.updateBackup,
                v => Guard.Run(() => runner.SetUpdateBackup(v), LogError));
            if (runner.Settings.enabled)
                ui.AddButton(Texts.Get("sg_opt_now"), () => Guard.Run(runner.BackupAllNow, LogError));
            ui.AddButton(Texts.Get("sg_opt_open"), () => Guard.Run(runner.OpenWindow, LogError));
            ui.AddButton(Texts.Get("sg_opt_folder"), () => Guard.Run(runner.OpenBackupFolder, LogError));
            ui.AddButton(Texts.Get("sg_opt_guide"), () => Guard.Run(runner.OpenGuide, LogError));
        }
    }
}
