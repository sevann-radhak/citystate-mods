using System.IO;
using CityChallenges.Core;
using CityChallenges.Game;
using CityChallenges.Logic;
using CityChallenges.UI;

namespace CityChallenges
{
    /// <summary>
    /// Entry point. The game calls these methods and catches their errors.
    /// The mod loads the pack, reads the save of the city and counts the challenges at each month change.
    /// </summary>
    public sealed class CityChallengesMod : SGCodeMod
    {
        /// <summary>The challenge pack read at load. Null when the pack could not be read.</summary>
        internal static CityChallenges.Core.ChallengeCatalog Catalog { get; private set; }

        /// <summary>The mayor levels read at load. Null when levels.json could not be read: then there are no levels.</summary>
        internal static CityChallenges.Core.LevelTable Levels { get; private set; }

        /// <summary>The wonders read at load. Null when wonders.json could not be read: then there is no wonder line.</summary>
        internal static CityChallenges.Core.WonderCatalog Wonders { get; private set; }

        /// <summary>The save read by OnLoadData. Taken by the city ready step. Null when there is no save for this mod.</summary>
        private static LoadResult loaded;

        /// <summary>The paths file read by OnLoadData. Taken by the city ready step. Null when there is no save for this mod.</summary>
        private static RewardsState loadedRewards;

        /// <summary>The options of the mod. Loaded once, with the mod.</summary>
        internal static ModSettings Settings { get; private set; }

        /// <summary>True from city ready until the scene unloads.</summary>
        private bool cityReady;

        public override void OnLoad()
        {
            ModLog.Begin(this);
            ModLog.Try("Settings", () => Settings = SGModSettings.Load<ModSettings>(this));
            if (Settings == null) Settings = new ModSettings();
            OptionsFile.Begin(this);
            ModLog.Try("Texts", () => ModTexts.Load(Folder));
            ModLog.Try("Challenge pack", LoadPack);
            ModLog.Try("Levels", LoadLevels);
            ModLog.Try("Wonders", LoadWonders);
            ModLog.Try("Landmark protection", KeptLandmarks.Publish);
            ModLog.Try("City news", CityNews.Publish);
            ModLog.Try("City status", CityStatus.Publish);
            // Subscribed once: the game keeps the mod for the whole run.
            ModLog.Try("Month check subscription", () => SGModAPI.MonthStarted += OnMonthStarted);
            ModLog.Try("Language subscription", () => Loc.OnLanguageChanged += OnLanguageChanged);
            // Escape: the window closes first. Returns true only when it was open, so the game menu does not open too.
            ModLog.Try("Escape subscription", () => SGModAPI.EscapeHandlers.Add(CloseOwnWindow));
        }

        public override void OnSceneReady()
        {
            ModLog.Try("Challenge runner", () => ChallengeRunner.Create(this));
            ModLog.Try("Wonder slabs", () => WonderSlabs.Register(Folder));
        }

        public override void OnLoadData(string folder)
        {
            // Can come before OnSceneReady, so it only keeps the result.
            ModLog.Try("Saved city", () => loaded = ChallengeRunner.ReadSave(folder));
            ModLog.Try("Saved paths", () => loadedRewards = ChallengeRunner.ReadRewards(folder));
            ModLog.Try("Saved city folder", () => PreviousSave.Remember(folder, loaded != null && !loaded.CanCount,
                loadedRewards != null && loadedRewards.NotOpened));
        }

        public override void OnCityReady(bool loadedFromSave)
        {
            cityReady = true;
            ModLog.Try("City ready", CityReader.StartCity);
            ModLog.Try("Challenge runner start", () =>
            {
                LoadResult result = TakeLoaded();
                ChallengeRunner.Current?.CityReady(Catalog, result, TakeLoadedRewards());
            });
            ModLog.Try("Wonder objects", WonderSlabs.CityReady);
        }

        public override void OnSave(string folder)
        {
            ModLog.Try("Save", () => ChallengeRunner.SaveCity(folder, Mod.manifest.id));
        }

        public override void OnSceneUnloading()
        {
            cityReady = false;
            loaded = null;
            loadedRewards = null;
            ModLog.Try("Saved city folder", PreviousSave.Forget);
            ModLog.Try("Drop city", ChallengeRunner.Drop);
            ModLog.Try("Wonder slabs", WonderSlabs.Forget);
            CityReader.ForgetCity();
        }

        /// <summary>The game language changed: the texts are read again, then the follow panel and any open window are drawn again.</summary>
        private static void OnLanguageChanged()
        {
            ModLog.Try("Language texts", ModTexts.Reload);
            ModLog.Try("Language panel", FollowPanel.Refresh);
            ModLog.Try("Language window", ChallengeWindow.Refresh);
            ModLog.Try("Language paths", PathWindow.Refresh);
            ModLog.Try("Language wonders", WonderWindow.Refresh);
        }

        /// <summary>Escape: closes the guide or the window, whichever is open. Returns true only when one was closed.</summary>
        private static bool CloseOwnWindow()
        {
            return ChronicleWindow.CloseIfOpen() || WonderWindow.CloseIfOpen() || PathWindow.CloseIfOpen() || ChallengeWindow.CloseIfOpen()
                || WelcomeGuide.CloseIfOpen() || WhatsNew.CloseIfOpen() || InsideView.CloseIfOpen();
        }

        public override void OnSettingsUI(SGModSettingsUI ui)
        {
            ModLog.Try("Options page", () => OptionsPage.Build(ui));
        }

        private void OnMonthStarted()
        {
            ModLog.Try("Month check", ReadCityMonth);
        }

        private void ReadCityMonth()
        {
            if (!cityReady) return;
            ChallengeRunner.Current?.MonthStarted();
        }

        /// <summary>The save of this city, or a new city when there is none. Taken once per city.</summary>
        private static LoadResult TakeLoaded()
        {
            LoadResult result = loaded ?? CityLoad.Read(null, null);
            loaded = null;
            return result;
        }

        /// <summary>The paths of the city: the file read at load, or a new state for a city without a file. Taken once per city.</summary>
        private static RewardsState TakeLoadedRewards()
        {
            RewardsState result = loadedRewards ?? new RewardsState();
            loadedRewards = null;
            return result;
        }

        /// <summary>A missing or bad file gives one warning; medals work without levels.</summary>
        private void LoadLevels()
        {
            try
            {
                string path = Path.Combine(Folder, "Challenges", "levels.json");
                Levels = CityChallenges.Core.LevelTable.Parse(File.ReadAllText(path));
            }
            catch (System.Exception error)
            {
                Levels = null;
                ModLog.Warning("City Challenges: levels.json could not be read (" + error.Message + "). Mayor levels are off.");
            }
        }

        /// <summary>A missing or bad file gives one warning; the medals and paths work without wonders.</summary>
        private void LoadWonders()
        {
            try
            {
                string path = Path.Combine(Folder, "Challenges", "wonders.json");
                Wonders = CityChallenges.Core.WonderCatalog.Parse(File.ReadAllText(path));
            }
            catch (System.Exception error)
            {
                Wonders = null;
                ModLog.Warning("City Challenges: wonders.json could not be read (" + error.Message + "). No wonder line.");
            }
        }

        private void LoadPack()
        {
            string path = Path.Combine(Folder, "Challenges", "base.json");
            string json = File.ReadAllText(path);
            Catalog = CityChallenges.Core.ChallengeCatalog.Parse(json, CityChallenges.Core.Metric.Known);

            ModLog.Info("City Challenges: pack has " + Catalog.Challenges.Count + " challenges.");
            foreach (string problem in Catalog.Problems)
            {
                ModLog.Warning("City Challenges pack problem: " + problem);
            }
        }
    }
}
