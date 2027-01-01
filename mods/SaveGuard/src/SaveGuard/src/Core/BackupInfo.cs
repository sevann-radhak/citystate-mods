using System.Collections.Generic;

namespace SaveGuard.Core
{
    public sealed class BackupInfo
    {
        public string Id = "", City = "", CityName = "", SaveName = "", Slot = "", Game = "", Replaced = "", BeforeGame = "";
        public long Seq, SaveTicks, CreatedTicks, LoadedTicks, FailedTicks;
        public BackupKind Kind;
        public bool AutoSave, Keep, ModsKnown;
        // A copy made by the safety copy after a game update: its jobs run no thinning and no disk limit.
        public bool Sweep;
        public int Population, Months, SaveVersion, Warnings;
        public List<string> BeforeMods = new List<string>(), UnknownLines = new List<string>();
        public List<long> RestoredTicks = new List<long>();
        public List<ModEntry> Mods = new List<ModEntry>();
        public List<FileEntry> Files = new List<FileEntry>();
        public string Folder;
        public bool HasData = true;
        public long SizeWithoutList;

        // Lists are copied; Mods and Files are shared, so they are replaced and never edited in place.
        public BackupInfo Clone()
        {
            var copy = (BackupInfo)MemberwiseClone();
            copy.BeforeMods = new List<string>(BeforeMods);
            copy.UnknownLines = new List<string>(UnknownLines);
            copy.RestoredTicks = new List<long>(RestoredTicks);
            return copy;
        }
    }
}
