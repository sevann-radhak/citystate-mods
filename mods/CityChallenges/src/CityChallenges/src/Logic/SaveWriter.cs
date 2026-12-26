using System;
using System.IO;
using CityChallenges.Core;

namespace CityChallenges.Logic
{
    /// <summary>What the save step did with the medal file of the new save.</summary>
    public enum SaveOutcome
    {
        /// <summary>The new text was written.</summary>
        Written,

        /// <summary>The new text was not written, and the previous medal file was copied into the new folder.</summary>
        KeptPrevious,

        /// <summary>The new text was not written, and there was no previous medal file. The new folder has no medal file.</summary>
        NoPreviousFile,

        /// <summary>The new text was not written, and the previous medal file could not be copied. The new folder has no medal file.</summary>
        CopyFailed,

        /// <summary>Something else failed (for example a bad folder name). Nothing was written and the error was not thrown.</summary>
        Unexpected
    }

    /// <summary>The result of one save step. The error fields hold the type names of the errors, or null.</summary>
    public sealed class SaveResult
    {
        public SaveResult(SaveOutcome outcome, string writeError, string copyError, string partialError)
        {
            Outcome = outcome;
            WriteError = writeError;
            CopyError = copyError;
            PartialError = partialError;
        }

        public SaveOutcome Outcome { get; }

        /// <summary>The type name of the error when the new text could not be written. Null when it was written or not tried.</summary>
        public string WriteError { get; }

        /// <summary>The type name of the error when the previous file could not be copied. Null when it was not tried or worked.</summary>
        public string CopyError { get; }

        /// <summary>The type name of the error when a partial file could not be removed. Null when none was left or it was removed.</summary>
        public string PartialError { get; }
    }

    /// <summary>
    /// Writes the medal file into a new save folder. Pure code: it uses only System.IO and never throws.
    /// If the new text cannot be written, the previous medal file is copied instead.
    /// When the medal file of the loaded city could not be opened, that file is a second source: a save with no
    /// medal file must not end the chain for the rest of the session.
    /// </summary>
    public static class SaveWriter
    {
        /// <summary>
        /// Writes the medal file of the new save.
        /// </summary>
        /// <param name="folder">The folder of the new save for this mod.</param>
        /// <param name="textOrNull">The new text. Null when nothing may be written (then the previous file is copied).</param>
        /// <param name="previousFileOrNull">The previous medal file. Null when there is none.</param>
        /// <param name="writeFile">Writes a text to a path. The game uses File.WriteAllText.</param>
        public static SaveResult Save(string folder, string textOrNull, string previousFileOrNull, Action<string, string> writeFile)
        {
            return Save(folder, textOrNull, previousFileOrNull, null, writeFile);
        }

        /// <summary>
        /// The same, with a second source for the copy. The previous file is tried first, then the loaded file.
        /// A source that is missing or empty is not copied.
        /// </summary>
        /// <param name="loadedFileOrNull">The medal file of the loaded city, only when it could not be opened at load. Else null.</param>
        public static SaveResult Save(string folder, string textOrNull, string previousFileOrNull, string loadedFileOrNull,
            Action<string, string> writeFile)
        {
            return Save(folder, textOrNull, previousFileOrNull, loadedFileOrNull, CitySave.FileName, writeFile);
        }

        /// <summary>
        /// The same, for any file of the save: the medal file or the paths file. The name is the file's name in the folder.
        /// </summary>
        /// <param name="fileName">The file name in the save folder, for example city-rewards.json.</param>
        public static SaveResult Save(string folder, string textOrNull, string previousFileOrNull, string loadedFileOrNull,
            string fileName, Action<string, string> writeFile)
        {
            string path = null;
            string writeError = null;
            string copyError = null;
            string partialError = null;
            try
            {
                path = Path.Combine(folder, fileName);

                if (textOrNull != null)
                {
                    try
                    {
                        writeFile(path, textOrNull);
                        return new SaveResult(SaveOutcome.Written, null, null, null);
                    }
                    catch (Exception error)
                    {
                        writeError = error.GetType().Name;
                    }
                }

                foreach (string source in new[] { previousFileOrNull, loadedFileOrNull })
                {
                    if (source == null) continue;
                    try
                    {
                        var info = new FileInfo(source);
                        if (!info.Exists || info.Length == 0) continue;
                        File.Copy(source, path, true);
                        return new SaveResult(SaveOutcome.KeptPrevious, writeError, null, null);
                    }
                    catch (Exception error)
                    {
                        copyError = error.GetType().Name;
                    }
                }

                partialError = RemovePartial(path, previousFileOrNull ?? loadedFileOrNull);
                SaveOutcome outcome = copyError == null ? SaveOutcome.NoPreviousFile : SaveOutcome.CopyFailed;
                return new SaveResult(outcome, writeError, copyError, partialError);
            }
            catch (Exception error)
            {
                return new SaveResult(SaveOutcome.Unexpected, writeError ?? error.GetType().Name, copyError, partialError);
            }
        }

        /// <summary>
        /// Removes a file that was left behind by a failed write or copy, so the new save has no truncated file.
        /// Never removes the previous file itself. Returns the type name of an error, or null.
        /// </summary>
        private static string RemovePartial(string path, string previousFileOrNull)
        {
            try
            {
                if (path == null || !File.Exists(path)) return null;
                if (previousFileOrNull != null && string.Equals(
                        Path.GetFullPath(path), Path.GetFullPath(previousFileOrNull), StringComparison.OrdinalIgnoreCase))
                {
                    return null;
                }
                File.Delete(path);
                return null;
            }
            catch (Exception error)
            {
                return error.GetType().Name;
            }
        }
    }
}
