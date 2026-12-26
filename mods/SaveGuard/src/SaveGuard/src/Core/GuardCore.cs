using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;

namespace SaveGuard.Core
{
    // Main-thread entry points. Each public method contains only Guard.Run around one private step.
    public sealed class GuardCore
    {
        private const long DefaultLimitBytes = 5L * 1024 * 1024 * 1024;
        private static readonly TimeSpan GoodLoadDelay = TimeSpan.FromSeconds(60);

        private readonly CoreOptions _options;
        private readonly Action<string> _log;
        private readonly string _markerPath, _root, _saves, _staging;
        private readonly SharedState _state = new SharedState();
        private readonly Worker _worker;
        private readonly BackupStore _store;
        private readonly JobRunner _jobs;
        private readonly RestoreRunner _restore;
        private readonly Snapshotter _snapshots;
        private FileStream _lockFile;
        private bool _active;
        private OpeningSave _current, _goodOpening;
        private bool _loading, _goodPending;
        private long _goodSince;

        public volatile bool Enabled, Paused;
        public long LimitBytes;
        public volatile int MaxPerCity;   // 0: no maximum

        public GuardCore(CoreOptions options)
        {
            if (options == null) throw new ArgumentNullException("options");
            if (options.Codec == null) throw new ArgumentNullException("options.Codec");
            if (string.IsNullOrEmpty(options.DataRoot)) throw new ArgumentException("DataRoot is empty", "options");
            if (string.IsNullOrEmpty(options.MarkerPath)) throw new ArgumentException("MarkerPath is empty", "options");

            _log = options.Log ?? (message => { });
            _options = new CoreOptions
            {
                DataRoot = options.DataRoot,
                MarkerPath = options.MarkerPath,
                Codec = options.Codec,
                Log = _log,
                UtcNow = options.UtcNow ?? (() => DateTime.UtcNow),
                ToLocal = options.ToLocal ?? (ticks => new DateTime(ticks, DateTimeKind.Utc).ToLocalTime()),
                FreeSpace = options.FreeSpace ?? FileOps.FreeSpace,
            };
            _markerPath = options.MarkerPath;
            _root = Path.Combine(options.DataRoot, "CityBackups");
            _saves = Path.Combine(options.DataRoot, "Saves");
            _staging = Path.Combine(_root, ".staging");
            Enabled = true;
            LimitBytes = DefaultLimitBytes;

            _worker = new Worker(_state.Lock, () => Paused, _log);
            _store = new BackupStore(_options, _state, _worker, () => Interlocked.Read(ref LimitBytes), () => MaxPerCity, _root, _staging);
            _jobs = new JobRunner(_store, _worker);
            _restore = new RestoreRunner(_store, _options, _saves);
            _snapshots = new Snapshotter(_options, _root, _staging);
        }

        public GuardView View
        {
            get { lock (_state.Lock) return _state.View; }
        }

        public int ViewVersion
        {
            get { lock (_state.Lock) return _state.ViewVersion; }
        }

        public OpeningSave LastOpening { get; private set; }

        public OpeningSave Start()
        {
            OpeningSave result = null;
            if (Guard.Run(() => { result = StartStep(); }, _log)) return result;
            lock (_state.Lock)
            {
                _state.Ready = true;
                _state.Failed = true;
            }
            _state.Emit(GuardEventType.BackupFailed, "", "start");
            PublishView();
            return null;
        }

        public void Saved(string slotFolder, string game, IList<ModEntry> mods, int warnings, bool newCity)
        {
            Guard.Run(() => SavedStep(slotFolder, game ?? "", mods ?? new ModEntry[0], warnings, newCity), _log);
        }

        public void Opening(string slotFolder, string game, IList<ModEntry> mods)
        {
            Guard.Run(() => OpeningStep(slotFolder, game ?? "", mods ?? new ModEntry[0]), _log);
        }

        public void Loaded(bool success)
        {
            Guard.Run(() => LoadedStep(success), _log);
        }

        // A new scene is ready and the game loads no save: a load that was in work is over, and the marker is not needed.
        // Not in Start: a process that Steam starts again would remove the marker of the last session for the second one.
        public void NoOpening()
        {
            Guard.Run(() =>
            {
                if (!_active) return;
                ConfirmGoodLoad();
                _loading = false;
                DeleteMarker();
            }, _log);
        }

        public void Tick()
        {
            if (!_goodPending) return;
            Guard.Run(() =>
            {
                if (_active && Now() - _goodSince >= GoodLoadDelay.Ticks) ConfirmGoodLoad();
            }, _log);
        }

        public void SetKeep(string id, bool keep)
        {
            Guard.Run(() =>
            {
                if (!_active) return;
                lock (_state.Lock)
                {
                    var backup = _state.Backups.FirstOrDefault(b => b.Id == id);
                    if (backup == null || !backup.HasData) return;
                    // At once: the work that runs now must not remove a backup that the player keeps.
                    backup.Keep = keep;
                }
                PublishView();
                // Writes the state of that moment: the player can press the button again before.
                EnqueueMark(id, b => { });
            }, _log);
        }

        public bool Restore(string id)
        {
            bool started = false;
            Guard.Run(() => { started = RestoreStep(id); }, _log);
            return started;
        }

        public void Rescan()
        {
            Guard.Run(() =>
            {
                if (_active) _worker.Enqueue(new WorkItem { Work = RescanStep });
            }, _log);
        }

        public bool TryTakeEvent(out GuardEvent e)
        {
            lock (_state.Lock)
            {
                if (_state.Events.Count == 0)
                {
                    e = null;
                    return false;
                }
                e = _state.Events.Dequeue();
                return true;
            }
        }

        public void Quit()
        {
            Guard.Run(QuitStep, _log);
        }

        // Tests only: true when the worker has no queued or running work.
        public bool WaitIdle(int milliseconds)
        {
            return _worker.WaitIdle(milliseconds);
        }

        private OpeningSave StartStep()
        {
            Directory.CreateDirectory(_root);
            if (!TakeLock())
            {
                lock (_state.Lock) { _state.Passive = true; }
                _store.Load(new List<BackupInfo>());
                PublishView();
                return null;
            }
            var clock = Stopwatch.StartNew();
            Directory.CreateDirectory(_staging);
            WriteReadMe();
            _store.Load(_store.Scan(ReadHead, null));
            var resumed = _store.ReadStaging();
            _store.AddJobs(resumed);
            PublishView();
            _log(_state.Backups.Count + " backups of " + _state.View.Cities.Length + " cities, "
                + _state.View.TotalSize / (1024 * 1024) + " MB, " + resumed.Count + " to finish. Read in " + clock.ElapsedMilliseconds + " ms.");
            _worker.Start();
            _active = true;
            foreach (var job in resumed) _jobs.Enqueue(job.Id, false);
            return ReadStartMarker();
        }

        private void SavedStep(string slotFolder, string game, IList<ModEntry> mods, int warnings, bool newCity)
        {
            if (!_active) return;
            ConfirmGoodLoad();
            if (!Enabled) return;
            string slot = FullSlot(slotFolder);
            string city = Path.GetFileName(Path.GetDirectoryName(slot));
            var head = ReadHead(Path.Combine(slot, "saveInfo.csm"));
            if (head == null) return;
            if (newCity) StartNewCityHistory(slot, city);
            if (!Layout.SlotComplete(slot)) return;
            if (InHistory(city, head.Ticks)) return;
            var kind = head.AutoSave ? BackupKind.Autosave : BackupKind.Manual;
            StageAndQueue(NewJob(slot, city, head, kind, game, CopyMods(mods), true, warnings), slot);
        }

        private void OpeningStep(string slotFolder, string game, IList<ModEntry> mods)
        {
            if (!_active) return;
            ConfirmGoodLoad();
            string slot = FullSlot(slotFolder);
            string city = Path.GetFileName(Path.GetDirectoryName(slot));
            var head = ReadHead(Path.Combine(slot, "saveInfo.csm"));
            long ticks = head == null ? 0 : head.Ticks;
            var now = CopyMods(mods);

            var known = CityCopies(city);
            var withMods = known.Where(b => b.ModsKnown && b.Game.Length > 0).ToList();
            var reference = withMods.FirstOrDefault(b => OwnsSave(b, ticks))
                ?? withMods.OrderByDescending(b => b.SaveTicks).FirstOrDefault();
            var changes = reference == null ? new List<string>() : ChangeLines(reference.Game, reference.Mods, game, now);

            _current = new OpeningSave { Slot = Path.GetFileName(slot), City = city, Ticks = ticks, Changes = changes.ToArray() };
            _loading = true;
            WriteMarker();

            var newestWithMods = withMods.OrderByDescending(b => b.SaveTicks).FirstOrDefault();
            if (newestWithMods != null)
            {
                var diff = EnvironmentDiff.Lines(newestWithMods.Mods, now);
                bool versionChanged = newestWithMods.Game != game;
                if (versionChanged || diff.Count > 0)
                {
                    EnqueueMark(newestWithMods.Id, b =>
                    {
                        if (versionChanged) b.BeforeGame = game;
                        b.BeforeMods = new List<string>(diff);
                    });
                }
            }

            var newest = known.OrderByDescending(b => b.SaveTicks).FirstOrDefault();
            if (newest != null && ticks > 0 && ticks < newest.SaveTicks)
            {
                EnqueueMark(newest.Id, b => b.Replaced = "older");
            }

            if (Enabled && head != null && Layout.SlotComplete(slot) && !InHistory(city, ticks))
            {
                StageAndQueue(NewJob(slot, city, head, BackupKind.Opened, "", new List<ModEntry>(), false, 0), slot);
            }
        }

        private void LoadedStep(bool success)
        {
            if (!_active) return;
            _loading = false;
            if (success)
            {
                _goodOpening = _current;
                _goodPending = true;
                _goodSince = Now();
                return;
            }
            _goodPending = false;
            DeleteMarker();
            var failed = _current;
            if (failed != null && failed.City.Length > 0)
            {
                EnqueueSaveMark(failed.City, failed.Ticks, b => b.FailedTicks = Now());
            }
            LastOpening = failed;
        }

        private bool RestoreStep(string id)
        {
            if (!_active) return false;
            BackupInfo backup;
            lock (_state.Lock)
            {
                if (_state.Restoring) return false;
                var found = _state.Backups.FirstOrDefault(b => b.Id == id);
                if (found == null) return false;
                backup = found.Clone();
                _state.Restoring = true;
                _state.RestoringId = id;
            }

            byte[] original;
            try
            {
                original = File.ReadAllBytes(Path.Combine(backup.Folder, "saveInfo.csm"));
                var entry = backup.Files.FirstOrDefault(f => f.Path == "saveInfo.csm");
                if (entry != null && FileOps.Hash(original) != entry.Hash) throw new IOException("the file differs from its hash");
            }
            catch (Exception ex)
            {
                _log("Save Guard: restore, saveInfo.csm unreadable: " + ex.Message);
                _store.Finish(new GuardEvent { Type = GuardEventType.RestoreFailed, City = backup.City, Detail = "damaged" });
                return false;
            }

            string name;
            long ticks, size;
            try
            {
                long newestSaves = Snapshotter.NewestSaveTicks(_saves, ReadHead);
                ticks = Math.Max(Now(), newestSaves + 1);
                name = "Backup " + _options.ToLocal(backup.SaveTicks).ToString("yyyy MM dd HH mm", CultureInfo.InvariantCulture);
                size = backup.HasData ? backup.Files.Sum(f => f.Size) : backup.SizeWithoutList;
            }
            catch (Exception ex)
            {
                _log("Save Guard: restore preparation failed: " + ex);
                _store.Finish(new GuardEvent { Type = GuardEventType.RestoreFailed, City = backup.City, Detail = "error" });
                return false;
            }

            var request = new RestoreRequest
            {
                Id = backup.Id,
                City = backup.City,
                Folder = backup.Folder,
                Name = name,
                Ticks = ticks,
                Size = size,
                SaveInfo = original,
                Files = backup.Files,
                HasData = backup.HasData,
            };
            _worker.Enqueue(new WorkItem { IsJob = true, Work = () => _restore.Run(request) }, true);
            _state.PublishCounters();
            return true;
        }

        private void RescanStep()
        {
            List<BackupInfo> previous;
            lock (_state.Lock)
            {
                previous = _state.Backups.Select(b => b.Clone()).ToList();
            }
            _store.Load(_store.Scan(ReadHead, previous));
            PublishView();
        }

        private void QuitStep()
        {
            if (!_active) return;
            ConfirmGoodLoad();
            if (_loading)
            {
                // Closed by the player during a load: the next start is still a safe start, but the save is not marked as bad.
                _current.Quit = true;
                WriteMarker();
            }
            _active = false;
            _worker.RequestStop();
            if (!_worker.Join(1000)) _log("Save Guard: the worker did not stop within 1 s");
            if (_lockFile != null)
            {
                _lockFile.Dispose();
                _lockFile = null;
            }
        }

        private void StartNewCityHistory(string slot, string city)
        {
            string prev = Path.Combine(Path.GetDirectoryName(slot), "autosave_previous");
            if (Directory.Exists(prev) && Layout.SlotComplete(prev))
            {
                var head = ReadHead(Path.Combine(prev, "saveInfo.csm"));
                if (head != null && !InHistory(city, head.Ticks))
                {
                    StageAndQueue(NewJob(prev, city, head, BackupKind.Opened, "", new List<ModEntry>(), false, 0), prev);
                }
            }
            var newest = CityCopies(city).OrderByDescending(b => b.SaveTicks).FirstOrDefault();
            if (newest != null) EnqueueMark(newest.Id, b => b.Replaced = "newCity");
        }

        private void StageAndQueue(BackupInfo job, string slot)
        {
            try
            {
                _snapshots.Stage(job, slot);
            }
            catch (InsufficientSpace low)
            {
                _state.Emit(GuardEventType.LowSpace, job.City, "");
                // Old backups go, so the next save fits again.
                _worker.Enqueue(new WorkItem { Work = () => { _store.EnforceLimit(low.Needed); PublishView(); } });
                return;
            }
            catch (Exception ex)
            {
                _log("Save Guard: snapshot failed: " + ex);
                _state.Emit(GuardEventType.BackupFailed, job.City, ex.Message);
                return;
            }
            lock (_state.Lock)
            {
                _state.Jobs.Add(job);
            }
            _jobs.Enqueue(job.Id, false);
            _state.PublishCounters();
        }

        private BackupInfo NewJob(string slot, string city, SaveHead head, BackupKind kind, string game, List<ModEntry> mods, bool modsKnown, int warnings)
        {
            return new BackupInfo
            {
                Id = Layout.NewId(),
                City = city,
                CityName = head.CityName ?? "",
                SaveName = head.SaveName ?? "",
                Slot = Path.GetFileName(slot),
                SaveTicks = head.Ticks,
                CreatedTicks = Now(),
                Kind = kind,
                AutoSave = head.AutoSave,
                Game = game ?? "",
                ModsKnown = modsKnown,
                Population = head.Population,
                Months = head.Months,
                SaveVersion = head.SaveVersion,
                Warnings = warnings,
                Mods = mods,
                HasData = true,
            };
        }

        private bool InHistory(string city, long ticks)
        {
            lock (_state.Lock)
            {
                return _state.Backups.Any(b => Layout.SameCity(b.City, city) && OwnsSave(b, ticks))
                    || _state.Jobs.Any(b => Layout.SameCity(b.City, city) && OwnsSave(b, ticks));
            }
        }

        private static bool OwnsSave(BackupInfo b, long ticks)
        {
            return b.SaveTicks == ticks || b.RestoredTicks.Contains(ticks);
        }

        private void ConfirmGoodLoad()
        {
            if (!_goodPending) return;
            _goodPending = false;
            DeleteMarker();
            var good = _goodOpening;
            if (good != null && good.City.Length > 0)
            {
                EnqueueSaveMark(good.City, good.Ticks, b => b.LoadedTicks = Now());
            }
        }

        private OpeningSave ReadStartMarker()
        {
            if (!File.Exists(_markerPath)) return null;
            var marker = Marker.Read(_markerPath);
            LastOpening = marker;
            if (marker.City.Length > 0 && !marker.Quit)
            {
                EnqueueSaveMark(marker.City, marker.Ticks, b => b.FailedTicks = Now());
            }
            return marker;
        }

        private static List<string> ChangeLines(string refGame, IList<ModEntry> refMods, string game, IList<ModEntry> now)
        {
            var lines = new List<string>();
            if (refGame != game) lines.Add("= " + refGame + " > " + game);
            lines.AddRange(EnvironmentDiff.Lines(refMods, now));
            return lines.Take(EnvironmentDiff.MaxLines).ToList();
        }

        private List<BackupInfo> CityCopies(string city)
        {
            lock (_state.Lock)
            {
                return _state.Backups.Concat(_state.Jobs)
                    .Where(b => Layout.SameCity(b.City, city))
                    .Select(b => b.Clone())
                    .ToList();
            }
        }

        private void EnqueueMark(string id, Action<BackupInfo> apply)
        {
            _worker.Enqueue(new WorkItem { Work = () => _store.MutateById(id, apply) });
        }

        private void EnqueueSaveMark(string city, long ticks, Action<BackupInfo> apply)
        {
            _worker.Enqueue(new WorkItem { Work = () => _store.MutateSave(city, ticks, apply) });
        }

        private void PublishView()
        {
            _state.PublishView();
        }

        private bool TakeLock()
        {
            try
            {
                _lockFile = new FileStream(Path.Combine(_root, ".lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite,
                    FileShare.None, 1, FileOptions.DeleteOnClose);
                return true;
            }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
        }

        private void WriteReadMe()
        {
            string path = Path.Combine(_root, "READ ME.txt");
            if (File.Exists(path)) return;
            const string text = "Save Guard keeps copies of your city saves.\r\n"
                + "Each folder here is a complete save. Do not change the files.\r\n"
                + "To restore by hand, copy a folder into Saves\\<City name> with Explorer.\r\n"
                + "The sizes in Explorer are larger because the copies share files.\r\n";
            File.WriteAllText(path, text, new UTF8Encoding(false));
        }

        private void WriteMarker()
        {
            try
            {
                Marker.Write(_markerPath, _current);
            }
            catch (Exception ex)
            {
                _log("Save Guard: marker not written: " + ex.Message);
            }
        }

        private void DeleteMarker()
        {
            try
            {
                if (File.Exists(_markerPath)) File.Delete(_markerPath);
            }
            catch (IOException ex) { _log("Save Guard: marker not deleted: " + ex.Message); }
            catch (UnauthorizedAccessException ex) { _log("Save Guard: marker not deleted: " + ex.Message); }
        }

        private SaveHead ReadHead(string saveInfoPath)
        {
            try
            {
                if (!File.Exists(saveInfoPath)) return null;
                SaveHead head;
                if (!_options.Codec.TryRead(File.ReadAllBytes(saveInfoPath), out head)) return null;
                // The game cannot show a save with an impossible date.
                return head.Ticks >= 0 && head.Ticks <= DateTime.MaxValue.Ticks ? head : null;
            }
            catch (IOException ex)
            {
                _log("Save Guard: saveInfo.csm unreadable: " + ex.Message);
                return null;
            }
            catch (UnauthorizedAccessException ex)
            {
                _log("Save Guard: saveInfo.csm unreadable: " + ex.Message);
                return null;
            }
        }

        private long Now()
        {
            return _options.UtcNow().Ticks;
        }

        private string FullSlot(string slotFolder)
        {
            return Path.GetFullPath(slotFolder).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        }

        private static List<ModEntry> CopyMods(IList<ModEntry> mods)
        {
            return mods.Select(m => new ModEntry { Id = m.Id ?? "", Title = m.Title ?? "", Version = m.Version ?? "", Workshop = m.Workshop ?? "" }).ToList();
        }
    }
}
