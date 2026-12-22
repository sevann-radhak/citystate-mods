using System;
using System.Text;

namespace CityAdvisor.src.Core.History
{
    /// <summary>The files of the mod in one save of the city. The game layer gives the real folder; the tests give another one.</summary>
    public interface IHistoryFolder
    {
        bool Exists(string name);

        /// <summary>
        /// Reads a file. <paramref name="wait"/>: true tries again after a short wait when the file is in use (the load); false reads
        /// once and does not wait (a retry, R5: it runs in a frame of the game).
        /// </summary>
        byte[] Read(string name, bool wait);

        void Write(string name, byte[] data);

        void Delete(string name);

        /// <summary>
        /// 1.7.0 A1: where the file of this save was kept before the game rotated the saves (autosave_previous). Null when there is none.
        /// It is read only after the folder itself does not have the file.
        /// </summary>
        IHistoryFolder Fallback { get; }
    }

    public enum HistoryOutcome
    {
        /// <summary>There was no history file (load).</summary>
        None,

        /// <summary>Loaded, or saved.</summary>
        Ok,

        /// <summary>Load: the file is damaged. The next save keeps it as history.json.bak.</summary>
        Damaged,

        /// <summary>The file is of a newer mod version: every save writes it back as it was.</summary>
        Newer,

        /// <summary>The file could not be read (in use by another program). The save writes no new history over the unknown one.</summary>
        Unreadable,

        /// <summary>Save: the new history could not be written. The last good one was written back when possible.</summary>
        Failed,
    }

    /// <summary>What a load or a save did, for the log.</summary>
    public sealed record HistoryReport(HistoryOutcome Outcome, int Bytes = 0, string Error = null);

    /// <summary>
    /// Keeps the player's history safe between a load and the saves of that city. The game writes every save in a new, empty folder
    /// (core.tmp) and then replaces the old one: a file the mod does not write is gone. So the text that was loaded stays in memory.
    /// <see cref="Save"/> never throws. After an exception the game deletes the mod's folder and copies the one of the previous save, and
    /// it does both outside its own try: an error there cancels the save of the whole city. Pure logic.
    /// </summary>
    public sealed class HistoryVault
    {
        public const string FileName = "history.json";

        /// <summary>The one copy kept of a damaged file. A new copy replaces it.</summary>
        public const string BackupName = "history.json.bak";

        private byte[] good;               // The last history known to be whole: written back when a new one cannot be written
        private byte[] newer;              // A file of a newer version, as it was
        private byte[] backup;             // The content of history.json.bak
        private bool backupIsNew;          // The backup is the damaged file of this load: without it nothing new is written
        private IHistoryFolder unread;     // The folder whose file could not be read

        /// <summary>True when the mod must not record the history: the file belongs to a newer version, or it was not read.</summary>
        public bool Locked => newer != null || unread != null;

        /// <summary>True while the file of the load is still unread (in use). <see cref="Retry"/> tries again.</summary>
        public bool Reading => unread != null;

        /// <summary>The city closed.</summary>
        public void Clear()
        {
            good = newer = backup = null;
            backupIsNew = false;
            unread = null;
        }

        /// <summary>Reads the history of a city that loads. Never throws.</summary>
        public HistoryReport Load(IHistoryFolder folder, CityHistory history)
        {
            Clear();
            history.Clear();
            try
            {
                backup = folder.Exists(BackupName) ? folder.Read(BackupName, true) : null;
            }
            catch (Exception)
            {
                backup = null;   // An old copy that cannot be read does not stop the history
            }

            byte[] data;
            try
            {
                // R4: the load reads its own save only. autosave_previous may hold the file of another city.
                if (!folder.Exists(FileName))
                {
                    return new HistoryReport(HistoryOutcome.None);
                }
                data = folder.Read(FileName, true);
            }
            catch (Exception e)
            {
                unread = folder;
                return new HistoryReport(HistoryOutcome.Unreadable, 0, e.Message);
            }
            return Use(data, history);
        }

        /// <summary>
        /// 1.7.0 A1: one more try for a file that was in use at the load. One read per call, no wait. When both places answer and
        /// neither has the file, the history starts new. Never throws.
        /// </summary>
        public HistoryReport Retry(CityHistory history)
        {
            if (unread == null)
            {
                return new HistoryReport(HistoryOutcome.None);
            }

            IHistoryFolder source = unread;
            byte[] data;
            try
            {
                if (!Find(source, out data))
                {
                    unread = null;
                    return new HistoryReport(HistoryOutcome.None, 0, "no file in the save: a new history starts");
                }
            }
            catch (Exception e)
            {
                return new HistoryReport(HistoryOutcome.Unreadable, 0, e.Message);
            }
            unread = null;
            return Use(data, history);
        }

        /// <summary>Writes the history in the folder of a new save. Never throws.</summary>
        public HistoryReport Save(IHistoryFolder folder, CityHistory history)
        {
            if (unread != null)
            {
                _ = Retry(history);   // 1.7.0 A1: a file that reads now is kept as it is, not as a newer one
                if (unread != null)
                {
                    return new HistoryReport(HistoryOutcome.Unreadable, 0, "the file is still in use");
                }
            }

            if (backup != null)
            {
                string error = TryWrite(folder, BackupName, backup);
                if (error != null && backupIsNew)
                {
                    // Decision 5: no copy, no new file. The damaged text goes back under its own name, so it is not lost.
                    return WriteBack(folder, backup, "backup: " + error);
                }
            }

            if (newer != null)
            {
                string error = TryWrite(folder, FileName, newer);
                return error == null ? new HistoryReport(HistoryOutcome.Newer, newer.Length) : WriteBack(folder, newer, error);
            }

            byte[] data;
            try
            {
                data = Encoding.UTF8.GetBytes(HistoryJson.Write(history.ToFile()));
            }
            catch (Exception e)
            {
                return WriteBack(folder, good, e.Message);
            }

            string failed = TryWrite(folder, FileName, data);
            if (failed != null)
            {
                return WriteBack(folder, good, failed);
            }
            good = data;
            return new HistoryReport(HistoryOutcome.Ok, data.Length);
        }

        /// <summary>
        /// The file of a save that was in use at the load: its own folder first, then the fallback. Only <see cref="Retry"/> uses it,
        /// so each read is one try without a wait (R5). Throws when a check or a read fails.
        /// </summary>
        private static bool Find(IHistoryFolder folder, out byte[] data)
        {
            if (folder.Exists(FileName))
            {
                data = folder.Read(FileName, false);
                return true;
            }
            IHistoryFolder fallback = folder.Fallback;
            if (fallback != null && fallback.Exists(FileName))
            {
                data = fallback.Read(FileName, false);
                return true;
            }
            data = null;
            return false;
        }

        /// <summary>Takes the text of a history file: restores it, or keeps it as damaged or as a newer version.</summary>
        private HistoryReport Use(byte[] data, CityHistory history)
        {
            HistoryFile file = Parse(data);
            if (data.Length == 0)
            {
                return new HistoryReport(HistoryOutcome.None);
            }
            if (file == null)
            {
                backup = data;
                backupIsNew = true;
                return new HistoryReport(HistoryOutcome.Damaged, data.Length);
            }
            if (file.version > HistoryFile.CurrentVersion)
            {
                newer = data;
                return new HistoryReport(HistoryOutcome.Newer, data.Length);
            }

            history.Restore(file);
            good = data;
            return new HistoryReport(HistoryOutcome.Ok, data.Length);
        }

        private static HistoryReport WriteBack(IHistoryFolder folder, byte[] data, string error)
        {
            if (data == null || TryWrite(folder, FileName, data) != null)
            {
                try
                {
                    folder.Delete(FileName);   // Half a file is worse than none
                }
                catch (Exception)
                {
                    // Nothing more to do: the error of the write is in the report
                }
            }
            return new HistoryReport(HistoryOutcome.Failed, 0, error);
        }

        private static string TryWrite(IHistoryFolder folder, string name, byte[] data)
        {
            try
            {
                folder.Write(name, data);
                return null;
            }
            catch (Exception e)
            {
                return e.Message;
            }
        }

        private static HistoryFile Parse(byte[] data) => HistoryJson.Read(Encoding.UTF8.GetString(data));
    }
}
