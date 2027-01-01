using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace SaveGuard.Core
{
    // Worker: turns a staged snapshot into a published backup.
    internal sealed class JobRunner
    {
        private const int MaxFailures = 3;

        // The wait before each new try. An antivirus can hold a new file for a moment.
        private static readonly int[] Waits = { 0, 700, 2500 };
        private readonly BackupStore _store;
        private readonly Worker _worker;
        private readonly HashSet<string> _verified = new HashSet<string>();
        private readonly HashSet<string> _bad = new HashSet<string>();

        public JobRunner(BackupStore store, Worker worker)
        {
            _store = store;
            _worker = worker;
        }

        public void Enqueue(string id, bool first)
        {
            _worker.Enqueue(new WorkItem { IsJob = true, Work = () => Run(id) }, first);
        }

        private void Run(string id)
        {
            BackupInfo job = _store.JobCopy(id);
            if (job == null) return;
            bool sweep = job.Sweep;
            string staging = Path.Combine(_store.Staging, Layout.Id8(id));
            try
            {
                Build(job, staging);
            }
            catch (StopRequested)
            {
                throw;
            }
            catch (JobDropped ex)
            {
                _store.Log("Backup " + id + " dropped: " + ex.Message);
                _store.RemoveJob(id);
                _store.DeleteDir(staging);
                // A later save of the city replaces this one. Without it, the player must know that there is no backup.
                if (!_store.HasLater(job.City, job.SaveTicks)) _store.Emit(GuardEventType.BackupFailed, job.City, ex.Message);
                _store.PublishCounters();
                return;
            }
            catch (Exception ex)
            {
                int failures = _store.CountFailure(id);
                if (failures < MaxFailures)
                {
                    _store.Log("Backup " + id + " failed, retrying: " + ex.Message);
                    _store.Wait(Waits[failures]);
                    Enqueue(id, true);
                }
                else
                {
                    _store.Log("Backup " + id + " failed 3 times: " + ex);
                    _store.RemoveJob(id);
                    _store.DeleteDir(staging);
                    _store.Emit(GuardEventType.BackupFailed, job.City, ex.Message);
                }
                _store.PublishCounters();
                return;
            }

            _store.Publish(job);
            foreach (var entry in job.Files) _verified.Add(job.Id + "|" + entry.Path);
            _store.DeleteDir(staging);
            _store.Emit(GuardEventType.BackupDone, job.City, Path.GetFileName(job.Folder));
            // A safety copy after a game update removes no backup: no thinning and no disk limit for it, also when it resumes after a crash.
            if (!sweep)
            {
                Guard.Run(() => _store.Thin(job.City), _store.Log);
                Guard.Run(() => _store.EnforceLimit(job.Files.Sum(f => f.Size)), _store.Log);
            }
            _store.PublishView();
        }

        private void Build(BackupInfo job, string staging)
        {
            string slot = Path.Combine(staging, "slot");
            string copy = Path.Combine(staging, "copy");
            if (Directory.Exists(copy)) Layout.Retry(() => Directory.Delete(copy, true));

            var sources = _store.Sources(job.City);
            var newest = sources.Count > 0 ? sources[0] : null;
            var copiedHashes = new Dictionary<string, string>();
            var files = new List<FileEntry>(job.Files.Count);
            foreach (var entry in job.Files)
            {
                _store.Checkpoint();
                string staged = Path.Combine(slot, Layout.Native(entry.Path));
                CheckStaged(staged, entry);

                string hash = ReusedHash(newest, entry) ?? FileOps.Hash(staged);
                string dest = Path.Combine(copy, Layout.Native(entry.Path));
                Directory.CreateDirectory(Path.GetDirectoryName(dest));
                bool linked = LinkFromCopies(copiedHashes, hash, dest) || LinkFromBackups(sources, hash, dest);
                if (!linked)
                {
                    string copied = FileOps.CopyAndHash(staged, dest);
                    if (copied != hash) throw new InvalidOperationException("Copy differs from its hash: " + entry.Path);
                }
                if (!copiedHashes.ContainsKey(hash)) copiedHashes[hash] = dest;
                files.Add(new FileEntry { Path = entry.Path, Hash = hash, Size = entry.Size, Time = entry.Time });
            }
            foreach (var entry in job.Files)
            {
                CheckStaged(Path.Combine(slot, Layout.Native(entry.Path)), entry);
            }

            job.Files = files;
            job.Seq = _store.NextSeq(job.City);
            // The flag is for the job only: the published backup needs no mark of the sweep in its data file.
            job.Sweep = false;
            string cityDir = Path.Combine(_store.Root, job.City);
            Directory.CreateDirectory(cityDir);
            BackupFile.Write(Path.Combine(copy, BackupFile.FileName), job);
            string target = Layout.FreshFolder(cityDir, Layout.FolderName(_store.ToLocal(job.SaveTicks), job.Kind));
            Layout.Retry(() => Directory.Move(copy, target));
            job.Folder = target;
        }

        private static void CheckStaged(string path, FileEntry entry)
        {
            var info = new FileInfo(path);
            if (!info.Exists || info.Length != entry.Size || info.LastWriteTimeUtc.Ticks != entry.Time)
            {
                throw new JobDropped("staged file changed: " + entry.Path);
            }
        }

        // The newest backup has the same path, size and write time: its hash is taken without reading the file.
        private static string ReusedHash(BackupInfo newest, FileEntry entry)
        {
            if (newest == null) return null;
            var same = newest.Files.FirstOrDefault(e => e.Path == entry.Path && e.Size == entry.Size && e.Time == entry.Time);
            return same == null || same.Hash.Length == 0 ? null : same.Hash;
        }

        private static bool LinkFromCopies(Dictionary<string, string> copiedHashes, string hash, string dest)
        {
            string existing;
            return copiedHashes.TryGetValue(hash, out existing) && FileOps.HardLink(dest, existing);
        }

        private bool LinkFromBackups(List<BackupInfo> sources, string hash, string dest)
        {
            foreach (var backup in sources)
            {
                foreach (var entry in backup.Files)
                {
                    if (entry.Hash != hash) continue;
                    string key = backup.Id + "|" + entry.Path;
                    if (_bad.Contains(key)) continue;
                    string source = Path.Combine(backup.Folder, Layout.Native(entry.Path));
                    if (!_verified.Contains(key))
                    {
                        if (!Verify(source, entry))
                        {
                            _bad.Add(key);
                            _store.Log("Damaged backup file, not used again: " + source);
                            continue;
                        }
                        _verified.Add(key);
                    }
                    if (FileOps.HardLink(dest, source)) return true;
                }
            }
            return false;
        }

        private static bool Verify(string path, FileEntry entry)
        {
            try
            {
                var info = new FileInfo(path);
                return info.Exists && info.Length == entry.Size && FileOps.Hash(path) == entry.Hash;
            }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
        }
    }
}
