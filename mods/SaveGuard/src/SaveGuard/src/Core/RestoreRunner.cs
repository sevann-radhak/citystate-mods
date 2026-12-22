using System;
using System.Collections.Generic;
using System.IO;

namespace SaveGuard.Core
{
    internal sealed class RestoreRequest
    {
        public string Id, City, Folder, Name;
        public long Ticks, Size;
        public byte[] SaveInfo;
        public List<FileEntry> Files;
        public bool HasData;
    }

    // Worker: copies a backup to a new folder in Saves. Nothing in Saves is changed except the new folder.
    internal sealed class RestoreRunner
    {
        private readonly BackupStore _store;
        private readonly CoreOptions _options;
        private readonly string _saves;

        public RestoreRunner(BackupStore store, CoreOptions options, string saves)
        {
            _store = store;
            _options = options;
            _saves = saves;
        }

        public void Run(RestoreRequest r)
        {
            string staging = Path.Combine(_store.Staging, "restore-" + Layout.Id8(r.Id));
            string cityDir = Path.Combine(_saves, r.City);
            bool cityMade = false, published = false, stagingMade = false;
            string madeTarget = null;
            try
            {
                if (_options.FreeSpace(_store.Root) < Layout.ReserveBytes + r.Size) throw new InsufficientSpace();
                stagingMade = true;
                _store.DeleteDir(staging);
                Directory.CreateDirectory(staging);
                CopyFiles(r, staging);
                // The date is made here, after a save that ran during the copy: the game selects the newest save in its list.
                _store.Checkpoint();
                long ticks = Math.Max(r.Ticks, _options.UtcNow().Ticks);
                byte[] saveInfo = _options.Codec.Rewrite(r.SaveInfo, r.Name, ticks);
                using (var stream = new FileStream(Path.Combine(staging, "saveInfo.csm"), FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    stream.Write(saveInfo, 0, saveInfo.Length);
                    stream.Flush(true);
                }
                // A backup without data file has no list to compare with: at least the game must accept it as complete.
                if (!Layout.SlotComplete(staging)) throw new DamagedBackup();
                if (!Directory.Exists(cityDir))
                {
                    Directory.CreateDirectory(cityDir);
                    cityMade = true;
                }
                string target = Layout.FreshFolder(cityDir, Layout.SlotName(r.Name, _options.UtcNow()));
                if (TryMove(staging, target))
                {
                    published = true;
                }
                else
                {
                    if (Directory.Exists(target)) throw new IOException("The move failed and the target folder exists: " + target);
                    Directory.CreateDirectory(target);
                    madeTarget = target;
                    CopyToOtherDrive(staging, target);
                    published = true;
                    _store.DeleteDir(staging);
                }
                _store.MutateById(r.Id, b => b.RestoredTicks.Add(ticks));
                _store.MarkReplaced(r.City, r.Id);
                _store.Finish(new GuardEvent { Type = GuardEventType.RestoreDone, City = r.City, Detail = Path.GetFileName(target) });
            }
            catch (StopRequested)
            {
                Undo(published, stagingMade, staging, cityMade, cityDir, madeTarget);
                _store.Finish(new GuardEvent { Type = GuardEventType.RestoreFailed, City = r.City, Detail = "error" });
                throw;
            }
            catch (InsufficientSpace)
            {
                _store.Finish(new GuardEvent { Type = GuardEventType.RestoreFailed, City = r.City, Detail = "space" });
            }
            catch (DamagedBackup)
            {
                Undo(published, stagingMade, staging, cityMade, cityDir, madeTarget);
                _store.Finish(new GuardEvent { Type = GuardEventType.RestoreFailed, City = r.City, Detail = "damaged" });
            }
            catch (Exception ex)
            {
                _store.Log("Restore failed: " + ex);
                Undo(published, stagingMade, staging, cityMade, cityDir, madeTarget);
                _store.Finish(new GuardEvent { Type = GuardEventType.RestoreFailed, City = r.City, Detail = "error" });
            }
        }

        private static bool TryMove(string from, string to)
        {
            try
            {
                Layout.Retry(() => Directory.Move(from, to));
                return true;
            }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
        }

        private void CopyFiles(RestoreRequest r, string staging)
        {
            if (r.HasData)
            {
                foreach (var entry in r.Files)
                {
                    if (entry.Path == "saveInfo.csm" || entry.Path == BackupFile.FileName) continue;
                    _store.Checkpoint();
                    string source = Path.Combine(r.Folder, Layout.Native(entry.Path));
                    if (!File.Exists(source)) throw new DamagedBackup();
                    string dest = Path.Combine(staging, Layout.Native(entry.Path));
                    Directory.CreateDirectory(Path.GetDirectoryName(dest));
                    if (FileOps.CopyAndHash(source, dest) != entry.Hash) throw new DamagedBackup();
                }
                return;
            }
            foreach (var source in Directory.GetFiles(r.Folder, "*", SearchOption.AllDirectories))
            {
                string rel = Layout.Rel(r.Folder, source);
                if (rel == BackupFile.FileName || rel == "saveInfo.csm") continue;
                _store.Checkpoint();
                string dest = Path.Combine(staging, Layout.Native(rel));
                Directory.CreateDirectory(Path.GetDirectoryName(dest));
                FileOps.CopyAndHash(source, dest);
            }
        }

        private void CopyToOtherDrive(string staging, string target)
        {
            foreach (var source in Directory.GetFiles(staging, "*", SearchOption.AllDirectories))
            {
                string rel = Layout.Rel(staging, source);
                if (rel == "saveInfo.csm") continue;
                _store.Checkpoint();
                string dest = Path.Combine(target, Layout.Native(rel));
                Directory.CreateDirectory(Path.GetDirectoryName(dest));
                File.Copy(source, dest, false);
            }
            File.Copy(Path.Combine(staging, "saveInfo.csm"), Path.Combine(target, "saveInfo.csm"), false);
        }

        // Removes only what this restore made. A folder moved into Saves is never removed here.
        private void Undo(bool published, bool stagingMade, string staging, bool cityMade, string cityDir, string madeTarget)
        {
            if (published) return;
            if (stagingMade) _store.DeleteDir(staging);
            if (madeTarget != null) _store.DeleteDir(madeTarget);
            if (cityMade)
            {
                try
                {
                    if (Directory.Exists(cityDir)) Directory.Delete(cityDir, false);
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }
    }
}
