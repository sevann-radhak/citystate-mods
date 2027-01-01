using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;

namespace SaveGuard.Core
{
    // Index and disk work of CityBackups. Worker thread, except Scan and ReadStaging (called from Start before the worker runs).
    internal sealed class BackupStore
    {
        private readonly CoreOptions _options;
        private readonly SharedState _state;
        private readonly Worker _worker;
        private readonly Func<long> _limit;
        private readonly Func<int> _maxPerCity;
        private readonly Action<string> _log;
        private readonly Dictionary<string, int> _failures = new Dictionary<string, int>();
        private bool _limitWarned;

        public BackupStore(CoreOptions options, SharedState state, Worker worker, Func<long> limit, Func<int> maxPerCity, string root, string staging)
        {
            _options = options;
            _state = state;
            _worker = worker;
            _limit = limit;
            _maxPerCity = maxPerCity;
            _log = options.Log;
            Root = root;
            Staging = staging;
        }

        public string Root { get; }
        public string Staging { get; }
        public Func<long, DateTime> ToLocal { get { return _options.ToLocal; } }

        public void Checkpoint()
        {
            _worker.Checkpoint();
        }

        // The end of the game stops the wait: the staged job goes on at the next start.
        public void Wait(int milliseconds)
        {
            for (int waited = 0; waited < milliseconds; waited += 50)
            {
                _worker.Checkpoint();
                Thread.Sleep(50);
            }
        }

        public void Log(string message)
        {
            try { _log(message); } catch (Exception) { }
        }

        public void Emit(GuardEventType type, string city, string detail)
        {
            _state.Emit(type, city, detail);
        }

        public void PublishView()
        {
            _state.PublishView();
        }

        public void PublishCounters()
        {
            _state.PublishCounters();
        }

        public List<BackupInfo> Scan(Func<string, SaveHead> headOf, List<BackupInfo> previous)
        {
            var result = new List<BackupInfo>();
            if (!Directory.Exists(Root)) return result;
            foreach (var cityDir in Directory.GetDirectories(Root))
            {
                string city = Path.GetFileName(cityDir);
                if (city == ".staging") continue;
                foreach (var dir in Directory.GetDirectories(cityDir))
                {
                    // A folder that is already in the list is not read again: only the player adds or removes folders behind our back.
                    var known = previous == null ? null : previous.FirstOrDefault(p => string.Equals(p.Folder, dir, StringComparison.OrdinalIgnoreCase));
                    if (known != null)
                    {
                        result.Add(known);
                        continue;
                    }

                    BackupInfo info;
                    if (BackupFile.TryRead(Path.Combine(dir, BackupFile.FileName), out info))
                    {
                        info.City = city;
                        info.Folder = dir;
                        // A folder that the player copied has the id of the first one, but each backup needs its own.
                        string id = info.Id;
                        if (result.Any(r => r.Id == id) || (previous != null && previous.Any(p => p.Id == id))) info.Id = Layout.NewId();
                        result.Add(info);
                        continue;
                    }

                    var head = headOf(Path.Combine(dir, "saveInfo.csm"));
                    if (head == null) continue;
                    result.Add(NoDataBackup(city, dir, head));
                }
            }
            return result;
        }

        // Main thread, in Start: the staged jobs that a previous session left behind. The worker deletes the other folders:
        // Windows can refuse for 2 seconds.
        public List<BackupInfo> ReadStaging()
        {
            var jobs = new List<BackupInfo>();
            if (!Directory.Exists(Staging)) return jobs;
            foreach (var dir in Directory.GetDirectories(Staging))
            {
                string name = Path.GetFileName(dir);
                BackupInfo info;
                bool isJob = !name.StartsWith("delete-", StringComparison.Ordinal) && !name.StartsWith("restore-", StringComparison.Ordinal);
                if (isJob && BackupFile.TryRead(Path.Combine(dir, "snapshot.txt"), out info)
                    && Layout.Id8(info.Id) == name && !Published(info.Id))
                {
                    info.Folder = null;
                    jobs.Add(info);
                }
                else
                {
                    _worker.Enqueue(new WorkItem { Work = () => DeleteDir(dir) });
                }
            }
            return jobs;
        }

        public void DeleteDir(string dir)
        {
            try
            {
                if (!Directory.Exists(dir)) return;
                // Windows does not delete read-only files. Only here: the files of a staged job can be the files of the save.
                if (Path.GetFileName(dir).StartsWith("delete-", StringComparison.Ordinal))
                {
                    foreach (var file in new DirectoryInfo(dir).GetFiles("*", SearchOption.AllDirectories))
                    {
                        if (file.IsReadOnly) file.IsReadOnly = false;
                    }
                }
                Layout.Retry(() => Directory.Delete(dir, true));
            }
            catch (Exception ex)
            {
                Log("Could not delete " + dir + ": " + ex.Message);
            }
        }

        public void AddJobs(IEnumerable<BackupInfo> jobs)
        {
            lock (_state.Lock)
            {
                _state.Jobs.AddRange(jobs);
            }
        }

        public void Load(List<BackupInfo> backups)
        {
            lock (_state.Lock)
            {
                foreach (var b in backups)
                {
                    // The player can press Keep while the worker reads the folders.
                    var now = _state.Backups.FirstOrDefault(x => x.Id == b.Id);
                    if (now != null) b.Keep = now.Keep;
                }
                _state.Backups.Clear();
                _state.Backups.AddRange(backups);
                _state.Ready = true;
            }
        }

        public bool Published(string id)
        {
            lock (_state.Lock)
            {
                return _state.Backups.Any(b => b.Id == id);
            }
        }

        // A backup, or a job, of a later save of the city.
        public bool HasLater(string city, long ticks)
        {
            lock (_state.Lock)
            {
                return _state.Backups.Concat(_state.Jobs).Any(b => Layout.SameCity(b.City, city) && b.SaveTicks > ticks);
            }
        }

        public BackupInfo JobCopy(string id)
        {
            lock (_state.Lock)
            {
                var job = _state.Jobs.FirstOrDefault(j => j.Id == id);
                return job == null ? null : job.Clone();
            }
        }

        public void RemoveJob(string id)
        {
            lock (_state.Lock)
            {
                _state.Jobs.RemoveAll(j => j.Id == id);
            }
        }

        public void Publish(BackupInfo job)
        {
            lock (_state.Lock)
            {
                _state.Jobs.RemoveAll(j => j.Id == job.Id);
                _state.Backups.Add(job);
            }
        }

        public long NextSeq(string city)
        {
            lock (_state.Lock)
            {
                long max = 0;
                foreach (var b in _state.Backups)
                {
                    if (Layout.SameCity(b.City, city) && b.Seq > max) max = b.Seq;
                }
                return max + 1;
            }
        }

        // Published backups of the city, newest first. The copies share Files, which are never edited.
        public List<BackupInfo> Sources(string city)
        {
            lock (_state.Lock)
            {
                return _state.Backups.Where(b => Layout.SameCity(b.City, city))
                    .OrderByDescending(b => b.SaveTicks)
                    .Select(b => b.Clone())
                    .ToList();
            }
        }

        public int CountFailure(string id)
        {
            int count;
            _failures.TryGetValue(id, out count);
            count++;
            _failures[id] = count;
            return count;
        }

        // A backup that still waits gets the change in its snapshot: the game can close before the backup is ready.
        public void MutateById(string id, Action<BackupInfo> apply)
        {
            BackupInfo copy;
            lock (_state.Lock)
            {
                var target = _state.Backups.Concat(_state.Jobs).FirstOrDefault(b => b.Id == id);
                if (target == null) return;
                apply(target);
                copy = target.Clone();
            }
            PublishView();
            if (!copy.HasData) return;
            string file = copy.Folder == null
                ? Path.Combine(Staging, Layout.Id8(id), "snapshot.txt")
                : Path.Combine(copy.Folder, BackupFile.FileName);
            try
            {
                Layout.Retry(() => BackupFile.Write(file, copy));
            }
            catch (Exception ex)
            {
                Log("Could not write the data of " + id + ": " + ex.Message);
            }
        }

        public void Finish(GuardEvent e)
        {
            lock (_state.Lock)
            {
                _state.Restoring = false;
                _state.RestoringId = null;
                _state.Events.Enqueue(e);
            }
            PublishView();
        }

        public void MutateSave(string city, long ticks, Action<BackupInfo> apply)
        {
            string id = null;
            lock (_state.Lock)
            {
                var all = _state.Backups.Concat(_state.Jobs).Where(b => Layout.SameCity(b.City, city)).ToList();
                var target = all.FirstOrDefault(b => b.SaveTicks == ticks) ?? all.FirstOrDefault(b => b.RestoredTicks.Contains(ticks));
                if (target != null) id = target.Id;
            }
            if (id != null) MutateById(id, apply);
        }

        // After a restore: the newest state of the city gets the mark, also when its backup still waits in the queue.
        public void MarkReplaced(string city, string restoredId)
        {
            BackupInfo newest;
            lock (_state.Lock)
            {
                newest = _state.Backups.Concat(_state.Jobs).Where(b => Layout.SameCity(b.City, city))
                    .OrderByDescending(b => b.SaveTicks).FirstOrDefault();
            }
            if (newest != null && newest.Id != restoredId) MutateById(newest.Id, b => b.Replaced = "restore");
        }

        // False: the backup stays, because the player keeps it, a restore needs it, or Windows refuses.
        public bool DeleteBackup(BackupInfo b)
        {
            string tomb = Path.Combine(Staging, "delete-" + Layout.Id8(b.Id));
            bool removed = false;
            try
            {
                Layout.Retry(() =>
                {
                    // In each try: the player can press Keep or Restore while another program uses the files.
                    lock (_state.Lock)
                    {
                        var now = _state.Backups.FirstOrDefault(x => x.Id == b.Id);
                        if (now == null || now.Keep || b.Id == _state.RestoringId) return;
                        // Without a folder the player removed the backup with the Explorer.
                        if (Directory.Exists(b.Folder)) Directory.Move(b.Folder, tomb);
                        _state.Backups.Remove(now);
                        removed = true;
                    }
                });
            }
            catch (Exception ex)
            {
                Log("Could not remove " + b.Folder + ": " + ex.Message);
            }
            if (removed) DeleteDir(tomb);
            return removed;
        }

        public void Thin(string city)
        {
            List<BackupInfo> copies;
            lock (_state.Lock)
            {
                copies = _state.Backups.Where(b => Layout.SameCity(b.City, city)).Select(b => b.Clone()).ToList();
            }
            foreach (var victim in Thinning.ToDelete(copies, _options.ToLocal, _maxPerCity()))
            {
                DeleteBackup(victim);
            }
        }

        // nextSave: the size of a save that must fit on the disk above the reserve, so the next backup is possible.
        public void EnforceLimit(long nextSave)
        {
            // One look at the free space: when it does not grow, not more than the missing part goes.
            // If the old backups are too small to make the space, they stay.
            var groups = Groups();
            long used = groups.Sum(g => Thinning.RealSize(g));
            long missing = Layout.ReserveBytes + nextSave - _options.FreeSpace(Root);
            long target = missing > 0 && used - groups.Sum(g => Thinning.SmallestSize(g)) >= missing ? used - missing : long.MaxValue;
            var excluded = new HashSet<string>();
            while (true)
            {
                var victim = Thinning.NextForLimit(Groups(), Math.Min(_limit(), target), excluded);
                if (victim == null) break;
                if (!DeleteBackup(victim)) excluded.Add(victim.Id);
            }
            long total = Groups().Sum(g => Thinning.RealSize(g));
            if (total > _limit() && !_limitWarned)
            {
                _limitWarned = true;
                Emit(GuardEventType.LimitTooSmall, "", "");
            }
        }

        private List<List<BackupInfo>> Groups()
        {
            lock (_state.Lock)
            {
                return _state.Backups.GroupBy(b => b.City, StringComparer.OrdinalIgnoreCase)
                    .Select(g => g.Select(b => b.Clone()).ToList())
                    .ToList();
            }
        }

        private BackupInfo NoDataBackup(string city, string dir, SaveHead head)
        {
            string folder = Path.GetFileName(dir);
            var info = new BackupInfo
            {
                Id = Sha256Prefix(city + "/" + folder),
                City = city,
                CityName = head.CityName ?? "",
                SaveName = head.SaveName ?? "",
                SaveTicks = head.Ticks,
                Kind = folder.EndsWith(" Autosave", StringComparison.Ordinal) ? BackupKind.Autosave
                    : folder.EndsWith(" Opened", StringComparison.Ordinal) ? BackupKind.Opened : BackupKind.Manual,
                AutoSave = head.AutoSave,
                Population = head.Population,
                Months = head.Months,
                SaveVersion = head.SaveVersion,
                Keep = true,
                HasData = false,
                Folder = dir,
                SizeWithoutList = Layout.DirectorySize(dir),
            };
            return info;
        }

        private static string Sha256Prefix(string text)
        {
            return FileOps.Hash(System.Text.Encoding.UTF8.GetBytes(text)).Substring(0, 32);
        }
    }
}
