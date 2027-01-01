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

        // The safety copy after a game update may use this much more than the disk limit (it removes nothing to make room).
        private const long SweepExtraBytes = 1024L * 1024 * 1024;
        private static readonly TimeSpan GoodLoadDelay = TimeSpan.FromSeconds(60);
        private static readonly TimeSpan LockDelay = TimeSpan.FromSeconds(10);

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
        private bool _passive;           // another window of the game has the lock
        private long _lockTried;
        private bool _notCopiedTold;     // one message in a session: the log has every cause
        private PendingSweep _sweep;     // cities of a safety copy that still wait for their turn

        public volatile bool Enabled, Paused;
        public long LimitBytes;
        public volatile int MaxPerCity;   // 0: no maximum

        // A safety copy stages cities for this long at once. The others follow, one in each Tick: on a drive without
        // hard links each city is a full copy, and the game must not stand still for all of them.
        internal int SweepBatchMilliseconds = 1500;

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
            if (Guard.Run(() => SavedStep(slotFolder, game ?? "", mods ?? new ModEntry[0], warnings, newCity), _log)) return;
            if (_active && Enabled) NotCopied(slotFolder, "see the error above", true);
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
            if (_passive) Guard.Run(TakeOver, _log);
            if (_sweep != null) Guard.Run(() => ContinueSweep(0), _log);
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

        public bool Active
        {
            get { return _active; }
        }

        // The safety copy after a game update: a copy of the newest save of every city, when the game version differs from lastGame.
        // automatic false (option off): nothing is copied, the version is only stored. See SweepResult: Tick can finish it later.
        public SweepResult SafetyCopy(string game, string lastGame, long lastGameTicks, bool automatic)
        {
            var result = new SweepResult { Ticks = Now() };
            RunSweep(result, () => SafetyCopyStep(result, game ?? "", lastGame ?? "", lastGameTicks, automatic));
            return result;
        }

        // The button "Back up all cities now": the same copies, without label and without a version check.
        public SweepResult BackupAll()
        {
            var result = new SweepResult { Ticks = Now() };
            RunSweep(result, () => BackupAllStep(result));
            return result;
        }

        // An error in the plan ends the safety copy: the caller does not store the version, so the next start tries again.
        private void RunSweep(SweepResult result, Action step)
        {
            if (Guard.Run(step, _log))
            {
                if (_sweep == null || _sweep.Result != result) result.Done = true;
                return;
            }
            result.Failed = true;
            result.Done = true;
            _state.Emit(GuardEventType.BackupFailed, "", "safety copy");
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
                _passive = true;
                _lockTried = Now();
                lock (_state.Lock) { _state.Passive = true; }
                _store.Load(new List<BackupInfo>());
                PublishView();
                _log("Save Guard: the game is open in another window. No backups here until that window closes.");
                _state.Emit(GuardEventType.SecondWindow, "", "");
                return null;
            }
            Activate();
            return ReadStartMarker();
        }

        // The first window is closed: this one makes the backups from now on. The loading marker is not read here: it is
        // from the other window. When that one crashed during a load, the next start is still a safe start.
        private void TakeOver()
        {
            if (!_passive || Now() - _lockTried < LockDelay.Ticks) return;
            _lockTried = Now();
            if (!TakeLock()) return;
            _passive = false;
            lock (_state.Lock) { _state.Passive = false; }
            _log("Save Guard: the other window is closed. This one makes the backups now.");
            Activate();
        }

        private void Activate()
        {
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
        }

        private void SavedStep(string slotFolder, string game, IList<ModEntry> mods, int warnings, bool newCity)
        {
            if (!_active) return;
            ConfirmGoodLoad();
            if (!Enabled) return;
            string slot = FullSlot(slotFolder);
            string city = Path.GetFileName(Path.GetDirectoryName(slot));
            var head = ReadHead(Path.Combine(slot, "saveInfo.csm"));
            if (head == null)
            {
                NotCopied(slot, "its saveInfo.csm is missing or has a format that this version of the mod does not know", true);
                return;
            }
            if (newCity) StartNewCityHistory(slot, city);
            if (!Layout.SlotComplete(slot))
            {
                NotCopied(slot, "a file of the save is missing", true);
                return;
            }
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

            if (!Enabled || (head != null && InHistory(city, ticks))) return;
            if (head != null && Layout.SlotComplete(slot))
                StageAndQueue(NewJob(slot, city, head, BackupKind.Opened, "", new List<ModEntry>(), false, 0), slot);
            else
                NotCopied(slot, "the opened save is not complete or cannot be read", false);   // the game tells the player if it does not load
        }

        private void NotCopied(string slot, string cause, bool tell)
        {
            string city = Path.GetFileName(Path.GetDirectoryName(FullSlot(slot)));
            _log("Save Guard: no backup of " + city + " (" + Path.GetFileName(FullSlot(slot)) + "): " + cause + ".");
            if (!tell || _notCopiedTold) return;
            _notCopiedTold = true;
            _state.Emit(GuardEventType.BackupFailed, city, cause);
        }

        private void LoadedStep(bool success)
        {
            if (!_active) return;
            if (!_loading)
            {
                // This load was not announced (see Opening), so _current is an older save: no mark for it.
                LastOpening = null;
                return;
            }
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
            // The game removes the autosaves of the old city with the next ones. After a first save by hand, both are still there.
            foreach (var name in new[] { "autosave_previous", "autosave" })
            {
                string old = Path.Combine(Path.GetDirectoryName(slot), name);
                if (string.Equals(old, slot, StringComparison.OrdinalIgnoreCase) || !Layout.SlotComplete(old)) continue;
                var head = ReadHead(Path.Combine(old, "saveInfo.csm"));
                if (head == null || InHistory(city, head.Ticks)) continue;
                StageAndQueue(NewJob(old, city, head, BackupKind.Opened, "", new List<ModEntry>(), false, 0), old);
            }
            var newest = CityCopies(city).OrderByDescending(b => b.SaveTicks).FirstOrDefault();
            if (newest != null) EnqueueMark(newest.Id, b => b.Replaced = "newCity");
        }

        private void SafetyCopyStep(SweepResult result, string game, string lastGame, long lastGameTicks, bool automatic)
        {
            if (!_active || !Enabled || game.Length == 0) return;
            FinishSweep();

            List<BackupInfo> published, jobs;
            Snapshot(out published, out jobs);
            long seen;
            string last = UpdateSweep.LastSeen(lastGame, lastGameTicks, published.Concat(jobs), out seen);
            if (!automatic || !UpdateSweep.Due(last, game))
            {
                result.Stored = true;
                return;
            }
            result.Ran = true;
            StartSweep(published, jobs, seen, last, game, result);
        }

        private void BackupAllStep(SweepResult result)
        {
            if (!_active || !Enabled) return;
            FinishSweep();

            List<BackupInfo> published, jobs;
            Snapshot(out published, out jobs);
            result.Ran = true;
            // Last seen 0: no copy is "before the update", so no label and no mark.
            StartSweep(published, jobs, 0, "", "", result);
        }

        private sealed class PendingSweep
        {
            public SweepResult Result;
            public Queue<SweepCopy> Left;
            public string OldGame, Game;
        }

        // Plans the copies and stages the first ones. Main thread. Never removes a backup: no StageAndQueue (it makes room by removing).
        private void StartSweep(List<BackupInfo> published, List<BackupInfo> jobs, long seenTicks, string oldGame, string game,
            SweepResult result)
        {
            long used = 0;
            foreach (var city in published.GroupBy(b => b.City, StringComparer.OrdinalIgnoreCase))
            {
                used += Thinning.RealSize(city);
            }
            // The jobs are not deduplicated: their hashes are not known yet.
            foreach (var job in jobs) used += job.Files.Sum(f => f.Size);
            long budget = Interlocked.Read(ref LimitBytes) + SweepExtraBytes - used;

            var slots = ReadSlots();
            var plan = UpdateSweep.Plan(slots, published.Concat(jobs).ToList(), seenTicks, budget, _options.FreeSpace(_root));
            result.NoSpace.AddRange(plan.NoSpace);
            result.NoDisk.AddRange(plan.NoDisk);
            foreach (var city in plan.Unusable)
            {
                _log("Save Guard: no safety copy of " + city + ": it has no complete save that can be read.");
                // A folder without saveInfo.csm is not a save of the game either: only the log says it.
                if (slots.Any(s => s.Unreadable && Layout.SameCity(s.City, city))) result.Unreadable.Add(city);
            }
            if (result.Unreadable.Count > 0)
                _state.Emit(GuardEventType.BackupFailed, result.Unreadable[0], "unreadable save");
            foreach (var id in plan.MarkIds)
            {
                result.Marked++;
                EnqueueMark(id, b => b.BeforeGame = game);
            }
            _sweep = new PendingSweep { Result = result, Left = new Queue<SweepCopy>(plan.Copies), OldGame = oldGame, Game = game };
            ContinueSweep(SweepBatchMilliseconds);
        }

        // At least one city in each call, then more until the time is over.
        private void ContinueSweep(long milliseconds)
        {
            var sweep = _sweep;
            if (sweep == null) return;
            var clock = Stopwatch.StartNew();
            while (sweep.Left.Count > 0)
            {
                if (!Enabled)
                {
                    // The player turned the backups off: the next start makes the rest.
                    sweep.Result.Failed = true;
                    sweep.Left.Clear();
                    break;
                }
                CopyNext(sweep);
                if (clock.ElapsedMilliseconds >= milliseconds) break;
            }
            if (sweep.Left.Count > 0) return;
            _sweep = null;
            sweep.Result.Stored = !sweep.Result.Failed && sweep.Game.Length > 0;   // the button stores no version
            sweep.Result.Done = true;
            PublishView();
        }

        private void FinishSweep()
        {
            while (_sweep != null) ContinueSweep(long.MaxValue);
        }

        private void CopyNext(PendingSweep sweep)
        {
            var copy = sweep.Left.Dequeue();
            try
            {
                if (StageCopy(copy, sweep.OldGame, sweep.Game)) sweep.Result.Copies++;
            }
            catch (InsufficientSpace)
            {
                // Not the old backups: the city waits, and the player can free the disk.
                sweep.Result.NoDisk.Add(copy.City);
            }
            catch (Exception ex)
            {
                sweep.Result.Failed = true;
                _log("Save Guard: safety copy of " + copy.City + " failed: " + ex);
                _state.Emit(GuardEventType.BackupFailed, copy.City, ex.Message);
            }
        }

        // False: the save was opened since the plan, so it has its backup already.
        private bool StageCopy(SweepCopy copy, string oldGame, string game)
        {
            if (InHistory(copy.City, copy.Ticks)) return false;
            string slot = Path.Combine(_saves, copy.City, copy.Slot);
            var head = ReadHead(Path.Combine(slot, "saveInfo.csm"));
            if (head == null || head.Ticks != copy.Ticks || !Layout.SlotComplete(slot))
            {
                throw new IOException("the save changed while the safety copy was planned: " + copy.City + "/" + copy.Slot);
            }
            var job = NewJob(slot, copy.City, head, BackupKind.Opened, "", new List<ModEntry>(), false, 0);
            job.Sweep = true;
            if (copy.BeforeUpdate)
            {
                job.Game = oldGame;
                job.BeforeGame = game;
            }
            _snapshots.Stage(job, slot);
            QueueJob(job);
            return true;
        }

        // The save folders of Saves\<City>\<Slot>, read only. A folder that throws is unusable and the others go on.
        // The list of files is read later, and only for the save that is copied: a player can have hundreds of saves.
        private List<SweepSlot> ReadSlots()
        {
            var slots = new List<SweepSlot>();
            if (!Directory.Exists(_saves)) return slots;
            foreach (var cityDir in Directory.GetDirectories(_saves))
            {
                string city = Path.GetFileName(cityDir);
                try
                {
                    foreach (var slotDir in Directory.GetDirectories(cityDir)) slots.Add(ReadSlot(city, slotDir));
                }
                catch (Exception ex)
                {
                    _log("Save Guard: city not read for the safety copy: " + city + ": " + ex.Message);
                    slots.Add(new SweepSlot { City = city, Slot = "", Unreadable = true });
                }
            }
            return slots;
        }

        private SweepSlot ReadSlot(string city, string slotDir)
        {
            string info = Path.Combine(slotDir, "saveInfo.csm");
            var head = ReadHead(info);
            return new SweepSlot
            {
                City = city,
                Slot = Path.GetFileName(slotDir),
                Ticks = head == null ? 0 : head.Ticks,
                Unreadable = head == null && File.Exists(info),
                Complete = Layout.SlotComplete(slotDir),
                ReadFiles = () => Layout.EnumerateSlot(slotDir),
            };
        }

        private void Snapshot(out List<BackupInfo> published, out List<BackupInfo> jobs)
        {
            lock (_state.Lock)
            {
                published = _state.Backups.Select(b => b.Clone()).ToList();
                jobs = _state.Jobs.Select(b => b.Clone()).ToList();
            }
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
            QueueJob(job);
        }

        private void QueueJob(BackupInfo job)
        {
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
