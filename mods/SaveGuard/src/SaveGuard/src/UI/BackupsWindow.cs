using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.CompilerServices;
using SaveGuard.Core;
using SaveGuard.Game;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SaveGuard.UI
{
    public sealed class BackupsWindow
    {
        private const float RowWidth = 1340f;

        private readonly GuardRunner runner;
        private readonly Action onClose;
        private readonly RectTransform root;
        private readonly RectTransform content;
        private ScrollRect scroll;
        private Button saveButton;
        private CityView[] shown = Array.Empty<CityView>();
        private CityView chosen;
        private string choice;
        private bool dirty;
        private CityView[] lastCities;
        private int lastSignature;
        private long lastLimit = -1;
        private int lastMax = -1;
        private OpeningSave lastSave;

        public BackupsWindow(GuardRunner runner, Action onClose)
        {
            this.runner = runner;
            this.onClose = onClose;
            root = SGModUIResources._.CreateWindow(Texts.Get("sg_title"), 1500, 1320, out RectTransform c, onClose);
            Fit.Readable(root);
            content = c;
            Refresh();
        }

        public bool Alive => root != null;

        public void Close() => SGModUIResources.CloseWindow(root.gameObject, onClose);

        public void Invalidate() => dirty = true;

        // Runs every frame: allocates nothing unless the window really changes.
        public void Refresh()
        {
            GuardView view = runner.Core.View;
            int signature = Signature(view);
            long limit = runner.Core.LimitBytes;
            if (dirty || !ReferenceEquals(view.Cities, lastCities) || signature != lastSignature || limit != lastLimit
                || runner.MaxPerCity != lastMax
                || !ReferenceEquals(runner.NoticeSave, lastSave))
            {
                float position = scroll != null ? scroll.verticalNormalizedPosition : 1f;
                Build(view);
                Canvas.ForceUpdateCanvases();
                scroll.verticalNormalizedPosition = position;
                lastCities = view.Cities;
                lastSignature = signature;
                lastLimit = limit;
                lastMax = runner.MaxPerCity;
                lastSave = runner.NoticeSave;
                dirty = false;
            }
            saveButton.interactable = GameBridge.CityRuns() && !GameBridge.Busy()
                && runner.Settings.enabled && !view.Passive && !view.Failed;
        }

        private int Signature(GuardView view)
        {
            int s = runner.Restoring ? 1 : 0;
            s |= RestoreCode(runner.RestoreError) << 1;
            s |= (int)runner.Notice << 3;
            if (view.Passive) s |= 1 << 5;
            if (!runner.Settings.enabled) s |= 1 << 6;
            if (GameBridge.AutosaveOff()) s |= 1 << 7;
            if (view.Failed) s |= 1 << 8;
            if (view.Ready) s |= 1 << 9;
            return s;
        }

        private static int RestoreCode(string error)
        {
            if (error == null) return 0;
            if (error == "damaged") return 1;
            if (error == "space") return 2;
            return 3;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private void Build(GuardView view)
        {
            for (int i = content.childCount - 1; i >= 0; i--) UnityEngine.Object.Destroy(content.GetChild(i).gameObject);

            SGModUIResources kit = SGModUIResources._;
            shown = view.Cities;
            chosen = ChosenCity(view);

            if (shown.Length > 0)
            {
                var names = new List<string>(shown.Length);
                int index = 0;
                for (int i = 0; i < shown.Length; i++)
                {
                    names.Add(Texts.Plain(shown[i].CityName));
                    if (shown[i] == chosen) index = i;
                }
                TMP_Dropdown dropdown = kit.CreateDropdown(content, names, index, 0, 0, 560, v => Guard.Run(() => ChooseCity(v), runner.LogError));
                Fit.MainText(dropdown.captionText);
                Fit.SmallText(kit.CreateLabel(content, Texts.Get("sg_summary", chosen.Backups.Length,
                    Texts.Size(chosen.RealSize)), 584, 0, 820, 64, 28f, TextAlignmentOptions.MidlineRight));
            }

            RectTransform intro = kit.CreatePanel(content, 0, 80, 1404, 112);
            Fit.MainText(kit.CreateLabel(intro, Texts.Get("sg_intro"), 24, 4, 1000, 104, 28f, TextAlignmentOptions.MidlineLeft, true));
            Fit.Label(kit.CreateButton(intro, Texts.Get("sg_opt_guide"), 1048, 24, 332, 64,
                () => Guard.Run(runner.OpenGuide, runner.LogError)));

            AddLimits(view);

            string message = BuildMessage(view, out bool crash);
            float top = 336f;
            if (message != null)
            {
                top = 480f;
                RectTransform bar = kit.CreatePanel(content, 0, 336, 1404, 128);
                Fit.MainText(kit.CreateLabel(bar, message, 24, 4, crash ? 956 : 1356, 120, 28f, TextAlignmentOptions.MidlineLeft, true));
                if (crash)
                    Fit.Label(kit.CreateButton(bar, Texts.Get("sg_load_list"), 1000, 32, 380, 64,
                        () => Guard.Run(runner.OpenLoadList, runner.LogError)));
            }

            scroll = kit.CreateScrollList(content, 0, top, 1404, 1152 - top - 80, out RectTransform list);
            if (chosen == null || chosen.Backups.Length == 0)
            {
                if (!view.Passive && !view.Failed)
                    Fit.MainText(kit.CreateLabel(SGModUIResources.AddRow(list, 96f), Texts.Get(view.Ready ? "sg_empty" : "sg_wait"),
                        20, 0, RowWidth, 96, 30f, TextAlignmentOptions.MidlineLeft, true));
            }
            else
            {
                foreach (BackupInfo b in chosen.Backups) AddBackupRow(list, b, view.Passive);
            }

            saveButton = Fit.Label(kit.CreateButton(content, Texts.Get("sg_save_now"), 0, 1088, 520, 64,
                () => Guard.Run(GameBridge.Autosave, runner.LogError)));
            Fit.Label(kit.CreateButton(content, Texts.Get("sg_open_folder"), 536, 1088, 320, 64,
                () => Guard.Run(OpenFolderStep, runner.LogError)));
            Fit.Label(kit.CreateButton(content, Texts.Get("sg_options"), 1124, 1088, 280, 64,
                () => Guard.Run(OptionsStep, runner.LogError)));
        }

        // The space that the backups use, the limits, and what goes first.
        [MethodImpl(MethodImplOptions.NoInlining)]
        private void AddLimits(GuardView view)
        {
            SGModUIResources kit = SGModUIResources._;
            RectTransform panel = kit.CreatePanel(content, 0, 208, 1404, 112);
            string used = Texts.Get("sg_disk", Texts.Size(view.TotalSize), Texts.Size(runner.Core.LimitBytes));
            if (runner.MaxPerCity > 0) used += " \u00B7 " + Texts.Get("sg_disk_max", runner.MaxPerCity);
            Fit.MainText(kit.CreateLabel(panel, used, 24, 6, 1000, 48, 32f));
            Fit.SmallText(kit.CreateLabel(panel, Texts.Get("sg_disk_rule"), 24, 54, 1000, 54, 26f,
                TextAlignmentOptions.MidlineLeft, true));
            Fit.Label(kit.CreateButton(panel, Texts.Get("sg_disk_change"), 1048, 24, 332, 64,
                () => Guard.Run(OptionsStep, runner.LogError)));
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private void AddBackupRow(RectTransform list, BackupInfo b, bool passive)
        {
            SGModUIResources kit = SGModUIResources._;
            RectTransform row = SGModUIResources.AddRow(list, 108f);
            RectTransform panel = kit.CreatePanel(row, 0, 0, RowWidth, 108);

            string name = b.AutoSave ? Texts.Get("sg_autosave") : Texts.Plain(b.SaveName);
            Fit.MainText(kit.CreateLabel(panel, GameBridge.Date(b.SaveTicks) + "   " + name, 20, 8, RowWidth - 550, 46, 32f));
            // Several marks do not fit in one line: the text wraps before it gets too small.
            Fit.SmallText(kit.CreateLabel(panel, Details(b), 20, 54, RowWidth - 550, 52, 28f, TextAlignmentOptions.MidlineLeft, true));

            bool kept = b.Keep || !b.HasData;
            Button keep = kit.CreateButton(panel, Texts.Get(kept ? "sg_kept" : "sg_keep"), RowWidth - 510, 22, 220, 64,
                () => Guard.Run(() => runner.Core.SetKeep(b.Id, !b.Keep), runner.LogError));
            kit.SetButtonColors(keep, kept);
            Fit.Label(keep, kept);
            keep.interactable = b.HasData && !passive;
            SGModUIResources.SetTooltip(keep, Texts.Get("sg_tip_keep"));

            Button restore = Fit.Label(kit.CreateButton(panel, Texts.Get("sg_restore"), RowWidth - 270, 22, 250, 64,
                () => Guard.Run(() => runner.Restore(b.Id), runner.LogError)));
            restore.interactable = !runner.Restoring && !passive;
            SGModUIResources.SetTooltip(restore, Texts.Get("sg_tip_restore"));

            SGModUIResources.SetTooltip(panel, Tooltip(b));
        }

        private static string Details(BackupInfo b)
        {
            var parts = new List<string>();
            parts.Add(GameBridge.Year(b.Months));
            parts.Add(Texts.Get("sg_residents", b.Population.ToString("N0", CultureInfo.CurrentCulture)));
            if (b.FailedTicks > b.LoadedTicks)
                parts.Add(SGModUIResources.Red + Texts.Get("sg_mark_failed") + "</color>");
            if (b.LoadedTicks > b.FailedTicks)
                parts.Add(SGModUIResources.Green + Texts.Get("sg_mark_ok") + "</color>");
            if (b.BeforeGame.Length > 0)
                parts.Add(SGModUIResources.Gold + Texts.Get("sg_mark_before_game", Texts.Plain(b.BeforeGame)) + "</color>");
            if (b.BeforeMods.Count > 0)
                parts.Add(SGModUIResources.Gold + Texts.Get("sg_mark_before_mods", b.BeforeMods.Count) + "</color>");
            if (b.Replaced == "restore")
                parts.Add(SGModUIResources.Gold + Texts.Get("sg_mark_restore") + "</color>");
            else if (b.Replaced == "older")
                parts.Add(SGModUIResources.Gold + Texts.Get("sg_mark_older") + "</color>");
            else if (b.Replaced == "newCity")
                parts.Add(SGModUIResources.Gold + Texts.Get("sg_mark_newcity") + "</color>");
            if (b.Warnings > 0)
                parts.Add(SGModUIResources.Gold + Texts.Get("sg_mark_warnings") + "</color>");
            return string.Join(" \u00B7 ", parts);
        }

        private static string Tooltip(BackupInfo b)
        {
            var lines = new List<string>();
            if (b.Game.Length > 0) lines.Add(Texts.Get("sg_tip_version", Texts.Plain(b.Game)));
            if (b.ModsKnown && b.Mods.Count > 0)
            {
                var titles = new List<string>();
                for (int i = 0; i < b.Mods.Count && i < 12; i++) titles.Add(Texts.Plain(b.Mods[i].Title));
                string text = string.Join(", ", titles);
                if (b.Mods.Count > 12) text += ", " + Texts.Get("sg_tip_more", b.Mods.Count - 12);
                lines.Add(Texts.Get("sg_tip_mods", text));
            }
            if (b.BeforeMods.Count > 0)
                lines.Add(Texts.Get("sg_tip_changes", string.Join(", ", b.BeforeMods.ConvertAll(Texts.Change))));
            lines.Add(Texts.Get("sg_tip_ok"));
            return string.Join("\n", lines);
        }

        private CityView ChosenCity(GuardView view)
        {
            if (view.Cities.Length == 0) return null;
            string want = choice;
            if (want == null && runner.Notice != GuardRunner.NoticeKind.None && runner.NoticeSave != null)
                want = runner.NoticeSave.City;
            if (string.IsNullOrEmpty(want)) want = runner.CurrentCity;
            return GuardRunner.FindCity(view, want) ?? view.Cities[0];
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private void ChooseCity(int index)
        {
            choice = shown[index].City;
            dirty = true;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private void OpenFolderStep()
        {
            string path = chosen == null ? runner.BackupsFolder : Path.Combine(runner.BackupsFolder, chosen.City);
            if (!Directory.Exists(path)) path = runner.BackupsFolder;
            GameBridge.OpenFolder(path);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private void OptionsStep() => runner.OpenOptions();

        private string BuildMessage(GuardView view, out bool crash)
        {
            crash = false;
            if (runner.Restoring) return Texts.Get("sg_msg_restoring");
            if (runner.RestoreError != null) return Texts.RestoreFailure(runner.RestoreError);
            if (runner.Notice == GuardRunner.NoticeKind.Crash)
            {
                crash = true;
                string city = runner.NoticeSave?.City;
                string head = string.IsNullOrEmpty(city)
                    ? Texts.Get("sg_msg_crash_unknown")
                    : Texts.Get("sg_msg_crash", Texts.Plain(city));
                return head + ChangesText();
            }
            if (runner.Notice == GuardRunner.NoticeKind.Failed)
                return Texts.Get(OtherBackup(view, runner.NoticeSave) ? "sg_msg_failed" : "sg_msg_failed_none",
                    Texts.Plain(runner.NoticeSave?.City)) + ChangesText();
            if (view.Failed) return Texts.Get("sg_msg_backup_failed");
            if (view.Passive) return Texts.Get("sg_msg_passive");
            if (!runner.Settings.enabled) return Texts.Get("sg_msg_off");
            if (GameBridge.AutosaveOff()) return Texts.Get("sg_msg_autosave_off");
            return null;
        }

        // False for a city that failed the first time the mod saw it: its only backup is the save that did not load.
        private static bool OtherBackup(GuardView view, OpeningSave failed)
        {
            CityView city = failed == null ? null : GuardRunner.FindCity(view, failed.City);
            if (city == null) return false;
            foreach (BackupInfo b in city.Backups)
            {
                if (b.SaveTicks != failed.Ticks) return true;
            }
            return false;
        }

        private string ChangesText()
        {
            string[] changes = runner.NoticeSave?.Changes;
            if (changes == null || changes.Length == 0) return "";
            var parts = new List<string>();
            for (int i = 0; i < changes.Length && i < 3; i++) parts.Add(Texts.Change(changes[i]));
            string text = string.Join(", ", parts);
            if (changes.Length > 3) text += " " + Texts.Get("sg_tip_more", changes.Length - 3);
            return "\n" + Texts.Get("sg_msg_changes", text);
        }
    }
}
