using System;
using System.IO;
using CityAdvisor.src.Core.Migration;
using Xunit;

namespace CityAdvisor.Tests
{
    /// <summary>Migration from the mod's old name, on temporary folders.</summary>
    public sealed class LegacyDataTests : IDisposable
    {
        private const string Ours = "{\"levelKey\":1,\"ringOpacity\":2,\"subTypes\":\"\"}";

        private readonly string root = Path.Combine(Path.GetTempPath(), "CityAdvisorTests-" + Guid.NewGuid().ToString("N"));

        private string Mods => Path.Combine(root, "Mods");

        private string Own => Path.Combine(root, "ModSettings", "newid");

        public LegacyDataTests()
        {
            Directory.CreateDirectory(Mods);
            Directory.CreateDirectory(Own);
        }

        public void Dispose() => Directory.Delete(root, true);

        private void Write(string text, params string[] path)
        {
            string file = Path.Combine(root, Path.Combine(path));
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            File.WriteAllText(file, text);
        }

        [Fact]
        public void OldFolderIsFound()
        {
            Assert.False(LegacyData.OldModInstalled(Mods));
            Directory.CreateDirectory(Path.Combine(Mods, LegacyData.OldFolderName));
            Assert.True(LegacyData.OldModInstalled(Mods));
        }

        [Fact]
        public void OldIdComesFromTheManifest()
        {
            Write("{ \"name\": \"x\", \"id\": \"oldid\" }", "Mods", LegacyData.OldFolderName, "mod.json");
            Assert.Equal("oldid", LegacyData.FindOldId(Mods, Own));
        }

        [Fact]
        public void OldIdComesFromTheSettingsWhenTheOldModIsDeleted()
        {
            Write("{\"other\":1}", "ModSettings", "another", "settings.json");
            Assert.Null(LegacyData.FindOldId(Mods, Own));

            Write(Ours, "ModSettings", "newid", "settings.json");
            Assert.Null(LegacyData.FindOldId(Mods, Own));   // Its own settings do not count

            Write(Ours, "ModSettings", "oldid", "settings.json");
            Assert.Equal("oldid", LegacyData.FindOldId(Mods, Own));
            Assert.Equal("oldid", LegacyData.FindOldId(Mods, Own + Path.DirectorySeparatorChar));
        }

        [Fact]
        public void SettingsAreCopiedOnlyOnce()
        {
            Write(Ours, "ModSettings", "oldid", "settings.json");
            string target = Path.Combine(Own, "settings.json");

            Assert.True(LegacyData.CopySettings(Own + Path.DirectorySeparatorChar, "oldid"));
            Assert.Equal(Ours, File.ReadAllText(target));
            Assert.True(File.Exists(Path.Combine(root, "ModSettings", "oldid", "settings.json")));

            File.WriteAllText(target, "changed");
            Assert.False(LegacyData.CopySettings(Own, "oldid"));
            Assert.Equal("changed", File.ReadAllText(target));
        }

        [Fact]
        public void NothingIsCopiedWithoutOldSettings()
        {
            Assert.False(LegacyData.CopySettings(Own, null));
            Assert.False(LegacyData.CopySettings(Own, "missing"));
        }

        [Fact]
        public void OldHistoryIsReadOnlyWhenTheNewOneIsMissing()
        {
            string save = Path.Combine(root, "city");
            string ownId = LegacyData.IdOf(Own + Path.DirectorySeparatorChar);
            Assert.Equal("newid", ownId);
            Assert.Null(LegacyData.OldCityFolder(save, ownId, "oldid", "history.json"));

            Write("[]", "city", "core", "mods", "oldid", "history.json");
            Assert.Equal(Path.Combine(save, "core", "mods", "oldid"), LegacyData.OldCityFolder(save, ownId, "oldid", "history.json"));

            Write("[]", "city", "core", "mods", "newid", "history.json");
            Assert.Null(LegacyData.OldCityFolder(save, ownId, "oldid", "history.json"));
        }
    }
}
