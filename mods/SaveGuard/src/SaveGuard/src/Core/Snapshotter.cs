using System;
using System.Collections.Generic;
using System.IO;

namespace SaveGuard.Core
{
    // Main thread: the only code that touches Saves for a backup.
    internal sealed class Snapshotter
    {
        private readonly CoreOptions _options;
        private readonly string _root, _staging;

        public Snapshotter(CoreOptions options, string root, string staging)
        {
            _options = options;
            _root = root;
            _staging = staging;
        }

        // Fills job.Files and writes .staging\<id8>\snapshot.txt. On any error the staging folder is removed.
        public void Stage(BackupInfo job, string slot)
        {
            List<SlotFile> files = Layout.EnumerateSlot(slot);
            long size = 0;
            foreach (var file in files) size += file.Size;
            if (_options.FreeSpace(_root) < Layout.ReserveBytes + size) throw new InsufficientSpace { Needed = size };

            string staging = Path.Combine(_staging, Layout.Id8(job.Id));
            try
            {
                string target = Path.Combine(staging, "slot");
                Directory.CreateDirectory(target);
                var entries = new List<FileEntry>(files.Count);
                foreach (var file in files)
                {
                    string dest = Path.Combine(target, Layout.Native(file.Rel));
                    Directory.CreateDirectory(Path.GetDirectoryName(dest));
                    if (!FileOps.HardLink(dest, file.Full))
                    {
                        File.Copy(file.Full, dest, false);
                        File.SetAttributes(dest, FileAttributes.Normal);
                        File.SetLastWriteTimeUtc(dest, new DateTime(file.Time, DateTimeKind.Utc));
                    }
                    var info = new FileInfo(dest);
                    entries.Add(new FileEntry { Path = file.Rel, Hash = "", Size = info.Length, Time = info.LastWriteTimeUtc.Ticks });
                }
                job.Files = entries;
                BackupFile.Write(Path.Combine(staging, "snapshot.txt"), job);
            }
            catch (Exception)
            {
                try
                {
                    if (Directory.Exists(staging)) Layout.Retry(() => Directory.Delete(staging, true));
                }
                catch (Exception) { }
                throw;
            }
        }

        // Newest SaveTicks of every save in Saves, or 0. Reads saveInfo.csm files only.
        public static long NewestSaveTicks(string saves, Func<string, SaveHead> headOf)
        {
            long newest = 0;
            if (!Directory.Exists(saves)) return 0;
            foreach (var city in Directory.GetDirectories(saves))
            {
                foreach (var slot in Directory.GetDirectories(city))
                {
                    var head = headOf(Path.Combine(slot, "saveInfo.csm"));
                    if (head != null && head.Ticks > newest) newest = head.Ticks;
                }
            }
            return newest;
        }
    }
}
