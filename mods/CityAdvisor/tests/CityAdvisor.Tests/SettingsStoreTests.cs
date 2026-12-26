using System;
using System.IO;
using CityAdvisor.src.Core.Fleet;
using CityAdvisor.src.Core.Settings;
using CityAdvisor.src.Game;
using Xunit;

namespace CityAdvisor.Tests
{
    /// <summary>1.6.0 fix: settings.json on the disk (first run, damaged file, failed write).</summary>
    public sealed class SettingsStoreTests : IDisposable
    {
        private readonly string root = Path.Combine(Path.GetTempPath(), "ca-settings-" + Guid.NewGuid().ToString("N"));

        private string Folder => Path.Combine(root, "ModSettings", "mod-id");
        private string FilePath => Path.Combine(Folder, "settings.json");

        public void Dispose()
        {
            if (Directory.Exists(root))
            {
                Directory.Delete(root, true);
            }
        }

        [Fact]
        public void FirstRunHasNoFolderAndTheFirstSaveMakesIt()
        {
            CityAdvisorSettings settings = new();
            Assert.Equal(SettingsStore.LoadResult.Missing, SettingsStore.Load(Folder, settings));

            settings.schema = 7;
            FleetLayerSettings.For(settings.fleetLayers, FleetKind.Bus).showVehicles = false;
            SettingsStore.Save(Folder, settings);

            CityAdvisorSettings read = new();
            Assert.Equal(SettingsStore.LoadResult.Loaded, SettingsStore.Load(Folder, read));
            Assert.False(FleetLayerSettings.For(read.fleetLayers, FleetKind.Bus).showVehicles);
            Assert.Equal(new[] { FilePath }, Directory.GetFiles(Folder));   // No temporary file stays
        }

        [Fact]
        public void OnlyANewPlayerStartsInTheDarkTheme()
        {
            // No file: a new player.
            CityAdvisorSettings settings = new();
            Assert.Equal(1, SettingsStore.StartTheme(SettingsStore.Load(Folder, settings), settings.theme));

            // A file without the field, and a file that cannot be read: an older player, who had light.
            Directory.CreateDirectory(Folder);
            foreach (string text in new[] { "{\"schema\": 7}", "{broken" })
            {
                File.WriteAllText(FilePath, text);
                settings = new CityAdvisorSettings();
                Assert.Equal(0, SettingsStore.StartTheme(SettingsStore.Load(Folder, settings), settings.theme));
            }

            // The choice in the file stays. A number out of range is cut.
            foreach ((int saved, int start) in new[] { (0, 0), (1, 1), (7, 1), (-2, 0) })
            {
                SettingsStore.Save(Folder, new CityAdvisorSettings { theme = saved });
                settings = new CityAdvisorSettings();
                Assert.Equal(start, SettingsStore.StartTheme(SettingsStore.Load(Folder, settings), settings.theme));
            }
        }

        [Fact]
        public void ASecondSaveReplacesTheFile()
        {
            SettingsStore.Save(Folder, new CityAdvisorSettings { theme = 0 });
            SettingsStore.Save(Folder, new CityAdvisorSettings { theme = 1 });

            CityAdvisorSettings read = new();
            Assert.Equal(SettingsStore.LoadResult.Loaded, SettingsStore.Load(Folder, read));
            Assert.Equal(1, read.theme);
            Assert.Equal(new[] { FilePath }, Directory.GetFiles(Folder));
        }

        [Fact]
        public void ADamagedFileIsKeptAsBakBeforeItIsReplaced()
        {
            Directory.CreateDirectory(Folder);
            File.WriteAllText(FilePath, "{\"theme\": 1, broken");

            CityAdvisorSettings settings = new();
            Assert.Equal(SettingsStore.LoadResult.Damaged, SettingsStore.Load(Folder, settings));
            Assert.Equal(0, settings.theme);

            SettingsStore.Save(Folder, settings, keepDamaged: true);

            Assert.Equal("{\"theme\": 1, broken", File.ReadAllText(FilePath + ".bak"));
            Assert.Equal(SettingsStore.LoadResult.Loaded, SettingsStore.Load(Folder, new CityAdvisorSettings()));
        }

        [Fact]
        public void AFailedSaveThrowsAndTheOldFileStays()
        {
            SettingsStore.Save(Folder, new CityAdvisorSettings { theme = 1 });
            Directory.CreateDirectory(FilePath + ".tmp");   // The temporary file cannot be written

            Assert.ThrowsAny<Exception>(() => SettingsStore.Save(Folder, new CityAdvisorSettings()));

            CityAdvisorSettings read = new();
            Assert.Equal(SettingsStore.LoadResult.Loaded, SettingsStore.Load(Folder, read));
            Assert.Equal(1, read.theme);
        }
    }
}
