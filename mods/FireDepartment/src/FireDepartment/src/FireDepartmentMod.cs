using FireDepartment.Game;
using FireDepartment.UI;

namespace FireDepartment
{
    /// <summary>Entry point. The game calls these methods and catches their errors. It keeps the old data of the city when OnSave fails.</summary>
    public sealed class FireDepartmentMod : SGCodeMod
    {
        public override void OnLoad()
        {
            ModLog.Begin(this);
            ModLog.Try("Settings", () => Settings.Load(this));
            Patches.Apply(Harmony);
            ModLog.Try("Lists for other mods", Offers.Begin);
            ModLog.Try("Events", () =>
            {
                SGModAPI.DayPassed += () => FireRunner.Current?.Day();
                SGModAPI.MonthStarted += () => FireRunner.Current?.MonthStarted();
                SGModAPI.LotRemoved += lot => FireRunner.Current?.LotRemoved(lot);
            });
        }

        public override void OnSceneReady()
        {
            ModLog.Try("Fires of the game", GameFireCode.Look);
            FireGuard.Reset();
            StationSaves.NotRestored = 0; // of an earlier city
            ModLog.Try("Stations", () => StationContent.SceneReady(Folder));
            ModLog.Try("Fires", FireRunner.Create);
            ModLog.Try("Screen parts", () => FireUi.Create(this));
        }

        public override void OnLoadData(string folder) => FireRunner.Current?.Load(folder);

        public override void OnCityReady(bool loadedFromSave)
        {
            ModLog.Try("Stations", StationContent.CityReady);
            ModLog.Try("Stations of the save", StationSaves.CountHidden);
            ModLog.Try("Models of the stations", StationCheck.Run);
            ModLog.Try("Trucks of the game", () => FireGuard.Look(true));
            FireRunner.Current?.CityReady();
        }

        public override void OnSave(string folder) => FireRunner.Current?.Save(folder);

        public override void OnSettingsUI(SGModSettingsUI ui) => OptionsPage.Build(ui, this);
    }
}
