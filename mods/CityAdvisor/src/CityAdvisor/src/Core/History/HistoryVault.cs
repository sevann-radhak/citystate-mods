using System;
using System.Text;

namespace CityAdvisor.src.Core.History
{
    /// <summary>The files of the mod in one save of the city. The game layer gives the real folder; the tests give another one.</summary>
    public interface IHistoryFolder
    {
        bool Exists(string name);

        byte[] Read(string name);

        void Write(string name, byte[] data);

        void Delete(string name);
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
                backup = folder.Exists(BackupName) ? folder.Read(BackupName) : null;
            }
            catch (Exception)
            {
                backup = null;   // An old copy that cannot be read does not stop the history
            }

            byte[] data;
            try
            {
                if (!folder.Exists(FileName))
                {
                    return new HistoryReport(HistoryOutcome.None);
                }
                data = folder.Read(FileName);
            }
            catch (Exception e)
            {
                unread = folder;
                return new HistoryReport(HistoryOutcome.Unreadable, 0, e.Message);
            }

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

        /// <summary>Writes the history in the folder of a new save. Never throws.</summary>
        public HistoryReport Save(IHistoryFolder folder, CityHistory history)
        {
            if (unread != null && !ReadAgain())
            {
                return new HistoryReport(HistoryOutcome.Unreadable, 0, "the file is still in use");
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
        /// A second try for a file that was in use at the load. When it reads now, the session keeps it as it is: its months and the ones of
        /// this session cannot be joined. When the file is gone (the game replaced that save), there is nothing left to protect.
        /// </summary>
        private bool ReadAgain()
        {
            try
            {
                if (unread.Exists(FileName))
                {
                    newer = unread.Read(FileName);
                }
                unread = null;
                return true;
            }
            catch (Exception)
            {
                return false;
            }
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
