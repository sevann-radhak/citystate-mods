using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using SaveGuard.Core;
using SaveGuard.UI;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace SaveGuard.Game
{
    public sealed class GuardRunner : MonoBehaviour
    {
        public enum NoticeKind { None, Crash, Failed }

        private const long Gb = 1024L * 1024 * 1024;

        private SaveGuardMod mod;
        private GuardSettings settings;
        private GuardCore core;
        private Action<string> logError;
        private string backupsFolder;
        private DataManager subscribed;

        private BackupsWindow window;
        private GuideWindow guide;
        private RectTransform options;
        private Button openButton;
        private GameScreen screen;
        private float screenFrom;
        private int guideReturns;
        private bool guideFirst;
        private bool guideIsNews;
        private bool newsWaiting;   // the window that waits is "What's new", not the welcome guide

        private string currentCity;
        private bool newCity;
        private bool openWhenVisible;
        private bool guideWaiting;
        private float guideQuiet;
        private NoticeKind notice;
        private OpeningSave noticeSave;
        private bool restoring;
        private string restoreError;
        private bool openLoadList;
        private int pressCityAt = -1;
        private string restoredCity, restoredSave;
        private GameObject restoredItem;
        private bool listSeen;
        private readonly Queue<string> messages = new Queue<string>();
        private float messageSeen;
        private bool settingsChanged;
        private float settingsChangedAt;
        private int lastViewVersion = -1;
        private int updateErrors;
        private SeenGame seen;         // the game version of the last session
        private string seenPath;
        private bool sweepDone;        // the safety copy after a game update started in this process
        private SweepResult sweep;     // it works, or its result was not told yet
        private bool sweepByButton;
        private string sweepGame;      // the version to store at the end of the safety copy, or null
        private bool copyAllAsked;

        private Action updateStep;
        private Action<string> updateFailed;
        private UnityAction toggleWindow;
        private UnityAction closeAll;

        public static GuardRunner Current { get; private set; }

        public SaveGuardMod Mod => mod;
        public GuardSettings Settings => settings;
        public GuardCore Core => core;
        public NoticeKind Notice => notice;
        public OpeningSave NoticeSave => noticeSave;
        public bool Restoring => restoring;
        public string RestoreError => restoreError;
        public string CurrentCity => currentCity;
        public string BackupsFolder => backupsFolder;
        public Action<string> LogError => logError;

        public static GuardRunner Create(SaveGuardMod owner)
        {
            var go = new GameObject("Save Guard");
            UnityEngine.Object.DontDestroyOnLoad(go);
            GuardRunner runner = go.AddComponent<GuardRunner>();
            runner.enabled = false;
            Current = runner;
            runner.Begin(owner);
            runner.enabled = true;
            return runner;
        }

        public static CityView FindCity(GuardView view, string city)
        {
            if (city == null) return null;
            foreach (CityView c in view.Cities)
            {
                if (string.Equals(c.City, city, StringComparison.OrdinalIgnoreCase)) return c;
            }
            return null;
        }

        private void Begin(SaveGuardMod owner)
        {
            mod = owner;
            logError = owner.LogError;
            updateStep = UpdateStep;
            updateFailed = UpdateFailed;
            toggleWindow = () => Guard.Run(ToggleWindowStep, logError);
            closeAll = () => Guard.Run(CloseAll, logError);

            Directory.CreateDirectory(owner.SettingsFolder);
            settings = SGModSettings.Load<GuardSettings>(owner);
            bool file = File.Exists(Path.Combine(owner.SettingsFolder, "settings.json"));
            bool unreadable = LimitRules.Unreadable(settings.limitGb, file);
            settings.limitGb = LimitRules.Limit(settings.limitGb, file);
            if (unreadable)
            {
                // Nothing is saved until the player changes an option: the file can be good at the next start.
                settings.guideSeen = true;
                settings.seenVersion = GuideRules.CurrentVersion;
                owner.LogWarning("The options could not be read. Disk limit for this session: " + settings.limitGb + " GB.");
            }
            settings.maxBackups = LimitRules.Count(settings.maxBackups);

            string root = Path.GetFullPath(Application.persistentDataPath);
            backupsFolder = Path.Combine(root, "CityBackups");
            seenPath = Path.Combine(owner.SettingsFolder, "game.txt");
            seen = SeenGame.Read(seenPath);
            core = new GuardCore(new CoreOptions
            {
                DataRoot = root,
                MarkerPath = Path.Combine(owner.SettingsFolder, "loading.txt"),
                Codec = new MemoryPackCodec(owner.LogWarning),
                Log = owner.Log,
            });
            core.Enabled = settings.enabled;
            core.LimitBytes = settings.limitGb * Gb;
            core.MaxPerCity = MaxPerCity;

            OpeningSave crash = core.Start();
            if (crash != null && settings.safeStart)
            {
                GameBridge.StartWithoutCity();
                notice = NoticeKind.Crash;
                noticeSave = crash;
            }

            Application.quitting += () => Guard.Run(Quitting, logError);
            Loc.OnLanguageChanged += () => Guard.Run(LanguageChanged, logError);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        public void SceneReady()
        {
            window = null;
            guide = null;
            options = null;
            guideFirst = false;
            guideIsNews = false;
            guideReturns = 0;
            openLoadList = false;
            pressCityAt = -1;
            restoredSave = null;
            messages.Clear();
            messageSeen = 0f;

            // Before Opening: the copies of the update are staged before this scene's first save.
            // An error in it must not stop the rest: without the lines below there are no backups in this session.
            if (!sweepDone) Guard.Run(SafetyCopyStep, logError);

            DataManager dm = DataManager._;
            if (dm != null && !ReferenceEquals(dm, subscribed))
            {
                subscribed = dm;
                dm.SaveCompleted += ok => Guard.Run(() => SaveDone(ok), logError);
                dm.LoadCompleted += ok => Guard.Run(() => LoadDone(ok), logError);
            }

            if (GameBridge.LoadRequested(out string folder))
            {
                // A new load begins: the message of the last one is over. If this one fails too, LoadDone sets it again.
                notice = NoticeKind.None;
                currentCity = CityOf(folder);
                core.Opening(folder, GameBridge.Version(), GameBridge.ActiveMods(mod.Mod.manifest.id));
            }
            else
            {
                currentCity = null;
                core.NoOpening();
            }

            openWhenVisible = notice != NoticeKind.None;
            MakeButtons();
        }

        // Once per process, at the first scene whose game version is known. Nothing removes a backup here: see GuardCore.SafetyCopy.
        // No text here: at the first scene the game can still have none. UpdateWork tells the result when the player can see it.
        [MethodImpl(MethodImplOptions.NoInlining)]
        private void SafetyCopyStep()
        {
            string game = GameVersion();
            if (string.IsNullOrEmpty(game) || !core.Active || !core.Enabled) return;   // the next scene tries again
            sweepDone = true;
            sweepGame = game;
            sweep = core.SafetyCopy(game, seen.Game, seen.Ticks, settings.updateBackup);
            StoreSweep();
        }

        // As soon as every city had its turn, also while the game loads: the player can close it before a message.
        private void StoreSweep()
        {
            if (sweep == null || !sweep.Done || sweepGame == null) return;
            string game = sweepGame;
            sweepGame = null;
            if (seen.Apply(game, sweep)) WriteSeen();
        }

        // The button "Back up all cities now" in the options. The next Update does it when the game is not busy: during a save
        // the newest save of the city is not complete, and an older one would be copied.
        public void BackupAllNow() => copyAllAsked = true;

        [MethodImpl(MethodImplOptions.NoInlining)]
        private void CopyAllStep()
        {
            if (sweep != null || GameBridge.Loading() || GameBridge.Busy()) return;
            copyAllAsked = false;
            if (!core.Active || !core.Enabled)
            {
                Say(Texts.Get(core.View.Failed ? "sg_msg_backup_failed" : core.View.Passive ? "sg_msg_passive" : "sg_msg_off"));
                return;
            }
            sweepByButton = true;
            sweep = core.BackupAll();
        }

        public void SetUpdateBackup(bool value)
        {
            settings.updateBackup = value;
            MarkSettings();
        }

        // Without new copies there is nothing to tell after an update: every city had its backup already.
        [MethodImpl(MethodImplOptions.NoInlining)]
        private void ShowSweep(SweepResult result, bool button)
        {
            bool complete = !result.Failed && result.NoSpace.Count == 0 && result.NoDisk.Count == 0 && result.Unreadable.Count == 0;
            if (result.Copies > 0) Say(Texts.Get(button ? "sg_msg_now" : "sg_msg_update", result.Copies));
            else if (button && complete) Say(Texts.Get("sg_msg_now_none"));
            if (result.NoSpace.Count > 0) Say(Texts.Get("sg_msg_update_space", Names(result.NoSpace)));
            if (result.NoDisk.Count > 0) Say(Texts.Get("sg_msg_low_space"));
        }

        // The message box of the game is small.
        private static string Names(List<string> cities)
        {
            string text = string.Join(", ", cities.Take(3).Select(Texts.Plain));
            return cities.Count > 3 ? text + " " + Texts.Get("sg_tip_more", cities.Count - 3) : text;
        }

        // A message that already waits is not repeated: several cities can fail for one reason.
        private void Say(string text)
        {
            if (!messages.Contains(text)) messages.Enqueue(text);
        }

        private static string GameVersion()
        {
            try
            {
                return GameBridge.Version();
            }
            catch (Exception)
            {
                return null;
            }
        }

        private void WriteSeen()
        {
            Guard.Run(() => seen.Write(seenPath), logError);
        }

        // After each successful game save: the version was in use at this moment. Without it, the newest save of the
        // session would look newer than the last version seen, and an update would not label it.
        private void RefreshSeen()
        {
            if (core.Enabled && core.Active && seen.Saved(GameVersion() ?? "", DateTime.UtcNow.Ticks)) WriteSeen();
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        public void CityReady(bool loadedFromSave)
        {
            newCity = !loadedFromSave;
            notice = NoticeKind.None;
            newsWaiting = NewsDue;
            guideWaiting = !settings.guideSeen || newsWaiting;
            guideQuiet = 0f;
        }

        public void OpenWindow()
        {
            if (window != null) return;
            core.Rescan();
            window = new BackupsWindow(this, () => Guard.Run(WindowClosed, logError));
            // After a crash the game still opens its own panels for a moment: the window must stay.
            WatchScreen(notice == NoticeKind.None ? 0f : 2f);
        }

        public void CloseWindow()
        {
            if (window == null) return;
            if (window.Alive) window.Close();
            else WindowClosed();
        }

        public void OpenGuide() => OpenGuide(false);

        private bool NewsDue => GuideRules.NewsDue(settings.guideSeen, settings.seenVersion);

        // first: the guide opened by itself at the first use. The player's own guide never comes back.
        private void OpenGuide(bool first, bool news = false)
        {
            if (guide != null) return;
            guideFirst = first;
            guideIsNews = news;
            guide = new GuideWindow(news, settings.seenVersion, mod.Folder, logError, finished => Guard.Run(() => GuideClosed(finished), logError));
            if (window == null && options == null) WatchScreen(0f);
        }

        public void OpenOptions()
        {
            if (options != null) SGModUIResources.CloseWindow(options.gameObject);
            options = GameBridge.OpenOptions(mod);
            if (window == null && guide == null) WatchScreen(0f);
        }

        private void WatchScreen(float after)
        {
            screen = GameBridge.Screen();
            screenFrom = Time.unscaledTime + after;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private void CloseWhenPlayerMovesOn()
        {
            GameScreen now = GameBridge.Screen();
            bool moved = Time.unscaledTime >= screenFrom && WindowRules.MovedOn(screen, now);
            screen = now;
            if (moved) CloseAll();
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private void CloseAll()
        {
            CloseWindow();
            if (options != null)
            {
                SGModUIResources.CloseWindow(options.gameObject);
                options = null;
            }
            if (guide != null) guide.CloseByGame();
        }

        public void OpenLoadList() => OpenLoadList(null, null);

        // The next Update opens the list, as soon as the game is not busy.
        private void OpenLoadList(string city, string save)
        {
            CloseWindow();
            restoredCity = city;
            restoredSave = save;
            openLoadList = true;
        }

        public void OpenBackupFolder()
        {
            GameBridge.OpenFolder(backupsFolder);
        }

        public void Restore(string id)
        {
            restoring = core.Restore(id);
            restoreError = null;
        }

        public void SetEnabled(bool value)
        {
            settings.enabled = value;
            core.Enabled = value;
            MarkSettings();
        }

        public void SetLimitGb(int value)
        {
            settings.limitGb = value;
            core.LimitBytes = value * Gb;
            MarkSettings();
        }

        // 0: no maximum.
        public int MaxPerCity => settings.maxOn ? settings.maxBackups : 0;

        public void SetMaxOn(bool value)
        {
            settings.maxOn = value;
            core.MaxPerCity = MaxPerCity;
            MarkSettings();
        }

        public void SetMaxBackups(int value)
        {
            settings.maxBackups = LimitRules.Count(value);
            core.MaxPerCity = MaxPerCity;
            MarkSettings();
        }

        public void SetSafeStart(bool value)
        {
            settings.safeStart = value;
            MarkSettings();
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private void SaveDone(bool ok)
        {
            if (ok)
            {
                string folder = GameBridge.CompletedFolder();
                currentCity = CityOf(folder);
                core.Saved(folder, GameBridge.Version(), GameBridge.ActiveMods(mod.Mod.manifest.id),
                    GameBridge.SaveWarnings(), newCity);
                newCity = false;
                RefreshSeen();
                return;
            }

            CityView city = FindCity(core.View, currentCity);
            if (city != null && city.Backups.Length > 0)
                messages.Enqueue(Texts.Get("sg_msg_save_failed", GameBridge.Date(city.Backups[0].SaveTicks)));
            else
                messages.Enqueue(Texts.Get("sg_msg_save_failed_none"));
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private void LoadDone(bool ok)
        {
            core.Loaded(ok);
            notice = NoticeKind.None;
            if (ok || string.IsNullOrEmpty(core.LastOpening?.City)) return;
            notice = NoticeKind.Failed;
            noticeSave = core.LastOpening;
        }

        private void Update() => Guard.Run(updateStep, updateFailed);

        [MethodImpl(MethodImplOptions.NoInlining)]
        private void UpdateStep()
        {
            UpdateWork();
            updateErrors = 0;
        }

        private void UpdateWork()
        {
            core.Paused = GameBridge.Loading() || GameBridge.Busy();
            core.Tick();
            StoreSweep();
            if (copyAllAsked) CopyAllStep();
            if (settingsChanged && Time.unscaledTime - settingsChangedAt > 0.5f) SaveSettings();

            // The events wait until the player can see a message.
            if (GameBridge.Loading() || !GameBridge.CanTalk()) return;
            while (core.TryTakeEvent(out GuardEvent e)) HandleEvent(e);
            if (sweep != null && sweep.Done)
            {
                ShowSweep(sweep, sweepByButton);
                sweep = null;
                sweepByButton = false;
            }

            if (openWhenVisible)
            {
                openWhenVisible = false;
                OpenWindow();
            }
            else if (guideWaiting && window == null && guide == null && GuideTime())
            {
                guideWaiting = false;
                if (!newsWaiting)
                {
                    // A new player gets the guide only, also when the game closes before the end of it.
                    if (!settings.guideSeen) settings.seenVersion = GuideRules.CurrentVersion;
                    settings.guideSeen = true;
                    SaveSettings();
                }
                OpenGuide(true, newsWaiting);
            }

            // The game can change the scene while the window is open: its objects are gone, but the close action did not run.
            if (window != null && !window.Alive) window = null;
            if (window != null || guide != null || options != null) CloseWhenPlayerMovesOn();
            if (window != null) window.Refresh();

            UpdateLoadList();
            UpdateMessages();

            if (core.ViewVersion != lastViewVersion)
            {
                lastViewVersion = core.ViewVersion;
                UpdateToolTip();
            }
        }

        // Other mods show a welcome window too. The guide comes when no window and no tool was open for 4 seconds.
        // The first frames of a city are long: each one counts as 0.1 seconds at most.
        private bool GuideTime()
        {
            guideQuiet = GameBridge.PlayerIsBusy() ? 0f : guideQuiet + Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            return guideQuiet >= 4f;
        }

        // The game keeps the last city and selects its newest save, each time that it makes the list: also after an autosave
        // while the player reads the list. After a restore, the restored save must stay selected until the panel closes.
        private void UpdateLoadList()
        {
            if (openLoadList)
            {
                if (GameBridge.Busy()) return;
                openLoadList = false;
                listSeen = false;
                restoredItem = null;
                GameBridge.OpenLoadList();
                pressCityAt = Time.frameCount + 2;   // the old items leave the list at the end of the frame
            }
            else if (pressCityAt >= 0)
            {
                if (Time.frameCount < pressCityAt) return;
                pressCityAt = -1;
                GameBridge.PressCity(restoredCity);
            }
            else if (restoredSave != null && GameBridge.SavePanelOpen())
            {
                listSeen = true;
                if (restoredItem != null) return;
                restoredItem = GameBridge.FindSave(restoredSave);
                if (restoredItem != null) GameBridge.Press(restoredItem);
            }
            else if (listSeen)
            {
                restoredSave = null;
            }
        }

        // A message leaves the queue when the player saw it for 4 seconds in total.
        private void UpdateMessages()
        {
            if (messages.Count == 0 || !GameBridge.ShowMessage(messages.Peek())) return;
            messageSeen += Time.unscaledDeltaTime;
            if (messageSeen < 4f) return;
            messages.Dequeue();
            messageSeen = 0f;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private void HandleEvent(GuardEvent e)
        {
            switch (e.Type)
            {
                case GuardEventType.BackupFailed:
                    Say(Texts.Get("sg_msg_backup_failed"));
                    break;
                case GuardEventType.LowSpace:
                    Say(Texts.Get("sg_msg_low_space"));
                    break;
                case GuardEventType.LimitTooSmall:
                    Say(Texts.Get("sg_msg_limit"));
                    break;
                case GuardEventType.SecondWindow:
                    // Not when the other window closed in the meantime.
                    if (core.View.Passive) Say(Texts.Get("sg_msg_passive"));
                    break;
                case GuardEventType.RestoreDone:
                    restoring = false;
                    notice = NoticeKind.None;
                    OpenLoadList(FindCity(core.View, e.City)?.CityName, Layout.SaveName(e.Detail));
                    messages.Enqueue(Texts.Get("sg_msg_restored"));
                    break;
                case GuardEventType.RestoreFailed:
                    restoring = false;
                    restoreError = e.Detail;
                    if (window == null) messages.Enqueue(Texts.RestoreFailure(e.Detail));
                    break;
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private void ToggleWindowStep()
        {
            if (window != null && window.Alive)
            {
                window.Close();
                return;
            }
            window = null;
            OpenWindow();
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private void WindowClosed()
        {
            window = null;
            notice = NoticeKind.None;
            restoreError = null;
        }

        // The guide of the first use and the "What's new" window come back when the game closed it before the end: twice at most.
        [MethodImpl(MethodImplOptions.NoInlining)]
        private void GuideClosed(bool finished)
        {
            guide = null;
            if (guideFirst && !finished && guideReturns < 2)
            {
                guideReturns++;
                guideWaiting = true;
                newsWaiting = guideIsNews;
                guideQuiet = 0f;
            }
            else if (guideIsNews)
            {
                settings.seenVersion = GuideRules.CurrentVersion;
                SaveSettings();
            }
            guideFirst = false;
            guideIsNews = false;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private void MakeButtons()
        {
            bool newScene = openButton == null;
            if (newScene)
                Guard.Run(() => openButton = GameBridge.AddSaveTab(Texts.Get("sg_backups"), toggleWindow), logError);
            if (newScene)
                Guard.Run(() => GameBridge.OnTabPressed(closeAll), logError);

            if (openButton != null)
            {
                Fit.Text(openButton);
            }
            else
            {
                openButton = Fit.Label(SGModUIResources._.CreateButton(GameBridge.LoadPanel(), Texts.Get("sg_backups"),
                    0, 0, 420, 72, toggleWindow));
                var rect = (RectTransform)openButton.transform;
                rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
                rect.sizeDelta = new Vector2(420, 72);
                rect.anchoredPosition = new Vector2(524, -720);
                mod.Log("The place of the tab is not free: the Backups button is in the Load window.");
            }
            UpdateToolTip();
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private void UpdateToolTip()
        {
            if (openButton != null) SGModUIResources.SetTooltip(openButton, ToolTipText());
        }

        private string ToolTipText()
        {
            CityView city = FindCity(core.View, currentCity);
            if (city == null || city.Backups.Length == 0) return Texts.Get("sg_tool_tip_none");
            return Texts.Get("sg_tool_tip", GameBridge.Date(city.Backups[0].SaveTicks));
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private void LanguageChanged()
        {
            UpdateToolTip();
            if (openButton != null)
                openButton.GetComponentInChildren<TMP_Text>(true).text = Texts.Get("sg_backups");
            if (window != null) window.Invalidate();
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private void Quitting()
        {
            if (settingsChanged) SaveSettings();
            core.Quit();
        }

        private void UpdateFailed(string message)
        {
            logError(message);
            if (++updateErrors == 10)
            {
                logError("Save Guard stopped its Update after 10 errors in a row. Backups continue.");
                core.Paused = false;
                enabled = false;
            }
        }

        private void MarkSettings()
        {
            settingsChanged = true;
            settingsChangedAt = Time.unscaledTime;
        }

        private void SaveSettings()
        {
            SGModSettings.Save(mod, settings);
            settingsChanged = false;
        }

        private static string CityOf(string slotFolder)
        {
            string trimmed = slotFolder.TrimEnd('\\', '/');
            return Path.GetFileName(Path.GetDirectoryName(trimmed));
        }
    }
}
