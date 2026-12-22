using System;
using System.Collections.Generic;
using System.IO;
using SaveGuard.Core;
using Xunit;

namespace SaveGuard.Tests
{
    // The worker reads staged files, and a staged file is a hard link to a file of a live save.
    // These tests hold such a file open and do everything that the game does with its own save folder.
    public class LockTests : IDisposable
    {
        private readonly string root = Path.Combine(Path.GetTempPath(), "sg-lock-" + Guid.NewGuid().ToString("N"));
        private readonly string slot, core, file, staged;

        public LockTests()
        {
            slot = Path.Combine(root, "Saves", "City", "autosave");
            core = Path.Combine(slot, "core");
            file = Path.Combine(core, "misc.csm");
            staged = Path.Combine(root, "CityBackups", ".staging", "misc.csm");
            Directory.CreateDirectory(core);
            Directory.CreateDirectory(Path.GetDirectoryName(staged));
            File.WriteAllText(file, "one");
            Assert.True(FileOps.HardLink(staged, file));
        }

        public void Dispose() => Directory.Delete(root, true);

        private Dictionary<string, Action> GameActions() => new Dictionary<string, Action>
        {
            ["move the slot"] = () => Directory.Move(slot, slot + "_previous"),
            ["move core"] = () => Directory.Move(core, core + ".old"),
            ["delete the slot"] = () => Directory.Delete(slot, true),
            ["delete core"] = () => Directory.Delete(core, true),
            ["delete the file"] = () => File.Delete(file),
            ["move the file"] = () => File.Move(file, file + ".old"),
            ["replace the file"] = () =>
            {
                File.WriteAllText(file + ".tmp", "two");
                File.Replace(file + ".tmp", file, file + ".old");
            },
        };

        [Theory]
        [InlineData("move the slot")]
        [InlineData("move core")]
        [InlineData("delete the slot")]
        [InlineData("delete core")]
        [InlineData("delete the file")]
        [InlineData("move the file")]
        [InlineData("replace the file")]
        public void An_open_staged_file_does_not_block_the_game(string action)
        {
            using (FileOps.OpenShared(staged))
            {
                Exception error = Record.Exception(GameActions()[action]);
                Assert.True(error == null || !IsStillLocked(action), action + ": " + error);
            }
            Assert.Equal("one", File.ReadAllText(staged));
        }

        // An antivirus can hold the new file for a moment. The mod's handle stays open the whole time, so a second try tells them apart.
        private bool IsStillLocked(string action)
        {
            for (int i = 0; i < 40; i++)
            {
                System.Threading.Thread.Sleep(50);
                if (Record.Exception(GameActions()[action]) == null) return false;
            }
            return true;
        }

        [Fact]
        public void A_file_opened_inside_Saves_would_block_the_game()
        {
            using (FileOps.OpenShared(file))
            {
                Assert.ThrowsAny<IOException>(() => Directory.Move(slot, slot + "_previous"));
            }
        }
    }
}
