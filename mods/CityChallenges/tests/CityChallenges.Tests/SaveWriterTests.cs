using System;
using System.IO;
using CityChallenges.Core;
using CityChallenges.Logic;
using Xunit;

namespace CityChallenges.Tests
{
    /// <summary>The save step of the medal file: write it, or keep the previous file. Uses temp folders.</summary>
    public class SaveWriterTests : IDisposable
    {
        private readonly string root;

        public SaveWriterTests()
        {
            root = Path.Combine(Path.GetTempPath(), "city-challenges-save-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
        }

        public void Dispose()
        {
            try
            {
                Directory.Delete(root, true);
            }
            catch (IOException)
            {
                // A test may leave a file open for a moment. The temp folder is cleaned by the system later.
            }
        }

        /// <summary>A new empty folder for the new save.</summary>
        private string Fresh()
        {
            string folder = Path.Combine(root, "new-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            return folder;
        }

        /// <summary>A previous medal file with this text, in its own folder.</summary>
        private string Previous(string text)
        {
            string folder = Path.Combine(root, "old-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            string path = Path.Combine(folder, CitySave.FileName);
            File.WriteAllText(path, text);
            return path;
        }

        private static string MedalFile(string folder)
        {
            return Path.Combine(folder, CitySave.FileName);
        }

        [Fact]
        public void WriteWorks_TheNewTextIsWritten()
        {
            string folder = Fresh();
            SaveResult result = SaveWriter.Save(folder, "new", Previous("old"), File.WriteAllText);

            Assert.Equal(SaveOutcome.Written, result.Outcome);
            Assert.Null(result.WriteError);
            Assert.Equal("new", File.ReadAllText(MedalFile(folder)));
        }

        [Fact]
        public void WriteThrows_PreviousFileIsCopied()
        {
            string folder = Fresh();
            SaveResult result = SaveWriter.Save(folder, "new", Previous("old"),
                (path, text) => throw new IOException("disk full"));

            Assert.Equal(SaveOutcome.KeptPrevious, result.Outcome);
            Assert.Equal("IOException", result.WriteError);
            Assert.Null(result.CopyError);
            Assert.Equal("old", File.ReadAllText(MedalFile(folder)));
        }

        [Fact]
        public void WriteLeavesPartialFileThenThrows_PartialIsReplacedByPrevious()
        {
            string folder = Fresh();
            SaveResult result = SaveWriter.Save(folder, "new", Previous("old"), (path, text) =>
            {
                File.WriteAllText(path, "{\"tru");
                throw new IOException("cut off");
            });

            Assert.Equal(SaveOutcome.KeptPrevious, result.Outcome);
            Assert.Equal("old", File.ReadAllText(MedalFile(folder)));
        }

        [Fact]
        public void MayNotWrite_PreviousFileIsCopied_AndNothingIsWritten()
        {
            string folder = Fresh();
            bool writeCalled = false;
            SaveResult result = SaveWriter.Save(folder, null, Previous("old"), (path, text) => writeCalled = true);

            Assert.False(writeCalled);
            Assert.Equal(SaveOutcome.KeptPrevious, result.Outcome);
            Assert.Null(result.WriteError);
            Assert.Equal("old", File.ReadAllText(MedalFile(folder)));
        }

        [Fact]
        public void NoPreviousFile_NoFileAndNoThrow()
        {
            string folder = Fresh();
            SaveResult result = SaveWriter.Save(folder, null, null, File.WriteAllText);

            Assert.Equal(SaveOutcome.NoPreviousFile, result.Outcome);
            Assert.False(File.Exists(MedalFile(folder)));
        }

        [Fact]
        public void WriteThrowsAndNoPreviousFile_PartialFileIsRemoved()
        {
            string folder = Fresh();
            SaveResult result = SaveWriter.Save(folder, "new", null, (path, text) =>
            {
                File.WriteAllText(path, "{\"tru");
                throw new IOException("cut off");
            });

            Assert.Equal(SaveOutcome.NoPreviousFile, result.Outcome);
            Assert.Equal("IOException", result.WriteError);
            Assert.False(File.Exists(MedalFile(folder)));
        }

        [Fact]
        public void PreviousFileLocked_NoThrowAndNoFile()
        {
            string previous = Previous("old");
            using (new FileStream(previous, FileMode.Open, FileAccess.Read, FileShare.None))
            {
                string folder = Fresh();
                SaveResult result = SaveWriter.Save(folder, null, previous, File.WriteAllText);

                Assert.Equal(SaveOutcome.CopyFailed, result.Outcome);
                Assert.NotNull(result.CopyError);
                Assert.False(File.Exists(MedalFile(folder)));
            }
        }

        [Fact]
        public void PreviousFileLockedAndWriteLeavesPartial_NoThrowAndNoPartialFile()
        {
            string previous = Previous("old");
            using (new FileStream(previous, FileMode.Open, FileAccess.Read, FileShare.None))
            {
                string folder = Fresh();
                SaveResult result = SaveWriter.Save(folder, "new", previous, (path, text) =>
                {
                    File.WriteAllText(path, "{\"tru");
                    throw new IOException("cut off");
                });

                Assert.Equal(SaveOutcome.CopyFailed, result.Outcome);
                Assert.Equal("IOException", result.WriteError);
                Assert.NotNull(result.CopyError);
                Assert.False(File.Exists(MedalFile(folder)));
            }
        }

        /// <summary>
        /// The medal file is locked at load and at the first save, so that save has no file.
        /// The next save copies the file of the loaded city, which is free again.
        /// </summary>
        private static FileStream OpenExclusive(string path)
        {
            // A scanner or another process can hold a new file for a moment: retry for up to about 2 seconds.
            for (int attempt = 0; ; attempt++)
            {
                try
                {
                    return new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None);
                }
                catch (IOException) when (attempt < 40)
                {
                    System.Threading.Thread.Sleep(50);
                }
            }
        }

        [Fact]
        public void LoadFailed_SaveAfterASaveWithNoFile_CopiesTheLoadedFile()
        {
            string loaded = Previous("medals");
            string first = Fresh();
            using (FileStream held = OpenExclusive(loaded))
            {
                SaveResult locked = SaveWriter.Save(first, null, loaded, loaded, File.WriteAllText);
                Assert.Equal(SaveOutcome.CopyFailed, locked.Outcome);
            }
            Assert.False(File.Exists(MedalFile(first)));

            // The game now copies from the first new save, which has no medal file: the previous file is null.
            string second = Fresh();
            SaveResult result = SaveWriter.Save(second, null, null, loaded, File.WriteAllText);

            Assert.Equal(SaveOutcome.KeptPrevious, result.Outcome);
            Assert.Equal("medals", File.ReadAllText(MedalFile(second)));
        }

        [Fact]
        public void PreviousFileWinsOverTheLoadedFile()
        {
            string folder = Fresh();
            SaveWriter.Save(folder, null, Previous("newer"), Previous("older"), File.WriteAllText);

            Assert.Equal("newer", File.ReadAllText(MedalFile(folder)));
        }

        [Fact]
        public void EmptyPreviousFile_IsNotCopied_TheLoadedFileIs()
        {
            string folder = Fresh();
            SaveResult result = SaveWriter.Save(folder, null, Previous(""), Previous("medals"), File.WriteAllText);

            Assert.Equal(SaveOutcome.KeptPrevious, result.Outcome);
            Assert.Equal("medals", File.ReadAllText(MedalFile(folder)));
        }

        [Fact]
        public void OnlyEmptyOrMissingSources_NoFile()
        {
            string folder = Fresh();
            SaveResult result = SaveWriter.Save(folder, null, Previous(""), Path.Combine(root, "gone.json"), File.WriteAllText);

            Assert.Equal(SaveOutcome.NoPreviousFile, result.Outcome);
            Assert.False(File.Exists(MedalFile(folder)));
        }

        [Fact]
        public void NullFolder_NoThrow()
        {
            SaveResult result = SaveWriter.Save(null, "new", null, File.WriteAllText);

            Assert.Equal(SaveOutcome.Unexpected, result.Outcome);
        }
    }
}
