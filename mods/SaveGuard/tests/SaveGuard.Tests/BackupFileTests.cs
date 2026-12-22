using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using SaveGuard.Core;
using Xunit;

namespace SaveGuard.Tests
{
    public class BackupFileTests : IDisposable
    {
        private readonly string folder;

        public BackupFileTests()
        {
            folder = Path.Combine(Path.GetTempPath(), "SaveGuardTests", "file-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
        }

        public void Dispose()
        {
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
        }

        private string PathOf(string name = "one")
        {
            string dir = Path.Combine(folder, name);
            Directory.CreateDirectory(dir);
            return Path.Combine(dir, BackupFile.FileName);
        }

        private static BackupInfo FullInfo()
        {
            var info = new BackupInfo
            {
                Id = "0123456789abcdef0123456789abcdef",
                City = "Alpha city",
                CityName = "Alpha city",
                SaveName = "My save",
                Slot = "autosave",
                Game = "1.2",
                Replaced = "restore",
                BeforeGame = "1.3",
                Seq = 42,
                SaveTicks = 639000000000000001L,
                CreatedTicks = 639000000000000100L,
                LoadedTicks = 639000000000000200L,
                FailedTicks = 639000000000000050L,
                Kind = BackupKind.Manual,
                AutoSave = false,
                Keep = true,
                ModsKnown = true,
                Population = 58594,
                Months = 624,
                SaveVersion = 17,
                Warnings = 2,
                BeforeMods = new List<string> { "+ Beta 1.0", "- Alpha" },
                UnknownLines = new List<string>(),
                RestoredTicks = new List<long> { 639000000000000777L, 639000000000000888L },
                Mods = new List<ModEntry>
                {
                    new ModEntry { Id = "beta", Title = "Beta", Version = "1.0", Workshop = "3000001" },
                    new ModEntry { Id = "gamma", Title = "Gamma", Version = "2.4", Workshop = "" },
                },
                Files = new List<FileEntry>
                {
                    new FileEntry { Path = "core/misc.csm", Hash = new string('a', 64), Size = 12, Time = 5 },
                    new FileEntry { Path = "terrains/0_0.csm", Hash = new string('b', 64), Size = 3, Time = 6 },
                },
            };
            return info;
        }

        private static void AssertSameFields(BackupInfo expected, BackupInfo actual)
        {
            Assert.Equal(expected.Id, actual.Id);
            Assert.Equal(expected.City, actual.City);
            Assert.Equal(expected.CityName, actual.CityName);
            Assert.Equal(expected.SaveName, actual.SaveName);
            Assert.Equal(expected.Slot, actual.Slot);
            Assert.Equal(expected.Game, actual.Game);
            Assert.Equal(expected.Replaced, actual.Replaced);
            Assert.Equal(expected.BeforeGame, actual.BeforeGame);
            Assert.Equal(expected.Seq, actual.Seq);
            Assert.Equal(expected.SaveTicks, actual.SaveTicks);
            Assert.Equal(expected.CreatedTicks, actual.CreatedTicks);
            Assert.Equal(expected.LoadedTicks, actual.LoadedTicks);
            Assert.Equal(expected.FailedTicks, actual.FailedTicks);
            Assert.Equal(expected.Kind, actual.Kind);
            Assert.Equal(expected.AutoSave, actual.AutoSave);
            Assert.Equal(expected.Keep, actual.Keep);
            Assert.Equal(expected.ModsKnown, actual.ModsKnown);
            Assert.Equal(expected.Population, actual.Population);
            Assert.Equal(expected.Months, actual.Months);
            Assert.Equal(expected.SaveVersion, actual.SaveVersion);
            Assert.Equal(expected.Warnings, actual.Warnings);
            Assert.Equal(expected.BeforeMods, actual.BeforeMods);
            Assert.Equal(expected.RestoredTicks, actual.RestoredTicks);
            Assert.Equal(expected.Mods.Select(m => m.Id + "|" + m.Title + "|" + m.Version + "|" + m.Workshop),
                actual.Mods.Select(m => m.Id + "|" + m.Title + "|" + m.Version + "|" + m.Workshop));
            Assert.Equal(expected.Files.Select(f => f.Path + "|" + f.Hash + "|" + f.Size + "|" + f.Time),
                actual.Files.Select(f => f.Path + "|" + f.Hash + "|" + f.Size + "|" + f.Time));
        }

        [Fact]
        public void Data_file_round_trip_keeps_every_field()
        {
            string path = PathOf();
            var info = FullInfo();
            BackupFile.Write(path, info);
            BackupInfo read;
            Assert.True(BackupFile.TryRead(path, out read), "TryRead must read a file that Write made");
            AssertSameFields(info, read);
        }

        [Fact]
        public void Data_file_keeps_unknown_lines_when_written_again()
        {
            string path = PathOf();
            BackupFile.Write(path, FullInfo());
            File.AppendAllText(path, "future-key=kept value\n", new UTF8Encoding(false));
            BackupInfo read;
            Assert.True(BackupFile.TryRead(path, out read), "TryRead must read a file with an unknown line");
            Assert.Contains("future-key=kept value", read.UnknownLines);

            BackupFile.Write(path, read);
            string text = File.ReadAllText(path);
            Assert.Contains("future-key=kept value", text);
        }

        [Fact]
        public void Data_file_keeps_long_ticks_exactly()
        {
            string path = PathOf();
            var info = FullInfo();
            info.SaveTicks = DateTime.MaxValue.Ticks - 5;
            info.CreatedTicks = 3000000000L * 10000000L;
            BackupFile.Write(path, info);
            BackupInfo read;
            Assert.True(BackupFile.TryRead(path, out read), "TryRead must read the file");
            Assert.Equal(DateTime.MaxValue.Ticks - 5, read.SaveTicks);
            Assert.Equal(info.CreatedTicks, read.CreatedTicks);
        }

        [Fact]
        public void Data_file_replaces_tab_and_line_breaks_in_values_with_spaces()
        {
            string path = PathOf();
            var info = FullInfo();
            info.SaveName = "one\ttwo\nthree\rfour";
            info.Game = "1.2\n";
            BackupFile.Write(path, info);
            BackupInfo read;
            Assert.True(BackupFile.TryRead(path, out read), "TryRead must read the file");
            Assert.Equal("one two three four", read.SaveName);
            Assert.Equal("1.2 ", read.Game);
        }

        [Fact]
        public void Data_file_numbers_do_not_depend_on_the_culture()
        {
            var old = CultureInfo.CurrentCulture;
            try
            {
                CultureInfo.CurrentCulture = new CultureInfo("de-DE");
                string path = PathOf();
                var info = FullInfo();
                info.SaveTicks = 639000000000000001L;
                info.Population = 58594;
                BackupFile.Write(path, info);
                string text = File.ReadAllText(path);
                Assert.Contains("saveTicks=639000000000000001", text);
                Assert.Contains("population=58594", text);
                BackupInfo read;
                Assert.True(BackupFile.TryRead(path, out read), "TryRead must read the file");
                Assert.Equal(639000000000000001L, read.SaveTicks);
                Assert.Equal(58594, read.Population);
            }
            finally
            {
                CultureInfo.CurrentCulture = old;
            }
        }

        [Fact]
        public void Data_file_starts_with_header_and_has_no_bom_and_no_tmp_left()
        {
            string path = PathOf();
            BackupFile.Write(path, FullInfo());
            byte[] bytes = File.ReadAllBytes(path);
            Assert.False(bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF,
                "the data file must be UTF-8 without a byte order mark");
            string text = Encoding.UTF8.GetString(bytes);
            Assert.StartsWith("save-guard 1\n", text);
            Assert.False(text.Contains("\r"), "lines must end with \\n only");
            Assert.False(File.Exists(path + ".tmp"), "the .tmp file must be gone after Write");
        }

        [Fact]
        public void TryRead_returns_false_for_a_missing_file()
        {
            BackupInfo read;
            Assert.False(BackupFile.TryRead(PathOf("missing"), out read), "TryRead must return false when the file does not exist");
        }

        [Fact]
        public void File_name_is_save_guard_txt()
        {
            Assert.Equal("save-guard.txt", BackupFile.FileName);
        }
    }
}
