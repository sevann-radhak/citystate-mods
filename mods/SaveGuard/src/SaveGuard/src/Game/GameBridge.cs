using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.CompilerServices;
using SaveGuard.Core;
using SaveGuard.UI;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace SaveGuard.Game
{
    // The only place that calls game members. NoInlining keeps a missing member inside the caller's try.
    public static class GameBridge
    {
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static string Version() => World._.version;

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static List<ModEntry> ActiveMods(string ownId)
        {
            var list = new List<ModEntry>();
            foreach (SGMod m in SGModManager.Mods)
            {
                if (m.manifest.id == ownId) continue;
                bool on = m.HasCode ? (SGCodeMods.Find(m)?.loaded == true) : m.Active;
                if (!on) continue;
                list.Add(new ModEntry
                {
                    Id = m.manifest.id,
                    Title = m.Title,
                    Version = m.manifest.version,
                    Workshop = m.workshopId == 0 ? "" : m.workshopId.ToString(CultureInfo.InvariantCulture),
                });
            }
            list.Sort((a, b) => string.Compare(a.Title, b.Title, StringComparison.OrdinalIgnoreCase));
            return list;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static bool AutosaveOff() =>
            DataManager._ != null && DataManager._.graphicsSettings.autosaveIntervalMinutes <= 0;

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static bool Loading() => MainInterface.loadingTime >= 0f;

        // False before the first scene: the game has no texts and no message box yet.
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static bool CanTalk() => Loc._ != null && ToolTip._ != null;

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static bool Busy() => DataManager._ != null && DataManager._.operationActive;

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static bool ModsWindowOpen() => SGModUI.IsOpen;

        [MethodImpl(MethodImplOptions.NoInlining)]
        // A tool or a panel of the game, or a window of any mod, is open.
        public static bool PlayerIsBusy()
        {
            if (!string.IsNullOrEmpty(ToolManager._.openMainTool) || SavePanelOpen() || ModsWindowOpen()) return true;
            foreach (Transform child in SGModUIResources._.parent)
            {
                if (child.gameObject.activeSelf && child.name.StartsWith("Window ", StringComparison.Ordinal)) return true;
            }
            return false;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        // The panel of the game is always active: it slides in from outside the screen.
        public static bool SavePanelOpen() => DataUI._ != null
            && Mathf.Abs(DataUI._.dataPanelRect.anchoredPosition.x - DataUI._.openAnchorX) < 300f;

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static bool CityRuns() => DataUI._ != null && DataUI._.cityApproved;

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static bool LoadRequested(out string folder)
        {
            folder = null;
            if (!DataManager.loadRequested || string.IsNullOrEmpty(DataManager.loadSaveFolder)) return false;
            folder = Path.GetFullPath(DataManager.loadSaveFolder);
            return true;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static string CompletedFolder() => Path.GetFullPath(DataManager._.completedSaveFolder);

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static int SaveWarnings() => DataManager._.saveWarnings;

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void StartWithoutCity() => DataManager.skipAutomaticLaunchLoad = true;

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void Autosave() => DataUI._.RequestAutosave();

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void OpenLoadList() => DataUI._.OpenLoadPanel();

        // The city with that name in the Load list, or the first one: the city with the newest save.
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void PressCity(string name)
        {
            GameObject item = FindItem(DataUI._.cityListParent, name) ?? FindItem(DataUI._.cityListParent, null);
            if (item != null) Press(item);
        }

        // Null: the list does not show that save.
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static GameObject FindSave(string name) => FindItem(DataUI._.saveListParent, name);

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void Press(GameObject item) => item.GetComponent<Button>().onClick.Invoke();

        private static GameObject FindItem(Transform list, string name)
        {
            for (int i = 0; i < list.childCount; i++)
            {
                Transform item = list.GetChild(i);
                if (!item.gameObject.activeSelf) continue;
                if (name == null || item.Find("PrimaryText")?.GetComponent<TMP_Text>()?.text == name) return item.gameObject;
            }
            return null;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void OpenFolder(string path) => SGModUI.OpenFolder(path);

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static RectTransform OpenOptions(SGCodeMod mod)
        {
            RectTransform root = SGModUIResources._.CreateWindow(mod.Name + " - " + Loc._.Text("modoptions"), 1600, 1200, out RectTransform content);
            SGCodeMods.BuildSettings(mod.Mod, content);
            Fit.Readable(root);
            return root;
        }

        // What the player has open. Nothing is allocated: the struct is a copy of two values.
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static GameScreen Screen()
        {
            GamePanels panels = GamePanels.None;
            string tool = null;
            if (SavePanelOpen()) panels |= GamePanels.SaveLoad;
            if (ModsWindowOpen()) panels |= GamePanels.Mods;

            ToolManager tools = ToolManager._;
            if (tools != null)
            {
                if (tools.optionsOpen) panels |= GamePanels.Menu;
                if (tools.overlayOpen) panels |= GamePanels.Overlays;
                tool = tools.openMainTool;
            }

            if (PlayerSettings._ != null && PlayerSettings._.settingsPanelOpened) panels |= GamePanels.Settings;

            if (MainInterface._ != null)
            {
                if (MainInterface.IsCenterPanelOpen(MainInterface._.budgetPanel)) panels |= GamePanels.Budget;
                if (MainInterface.IsCenterPanelOpen(MainInterface._.statsPanel)) panels |= GamePanels.Statistics;
            }

            if ((Census._ != null && Census._.isActiveAndEnabled) || (CensusAgent._ != null && CensusAgent._.isActiveAndEnabled))
                panels |= GamePanels.Census;

            return new GameScreen(panels, tool);
        }

        // Each tab of the game runs the action too, so a click on another tab closes the windows of the mod.
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void OnTabPressed(UnityAction action)
        {
            if (DataUI._ == null) return;
            foreach (ButtonSpriteGroup.GroupButton b in DataUI._.tabButtons.buttons) b.button.onClick.AddListener(action);
        }

        // Called in each frame until the player saw the message; true: it is on the screen. The game shows it in its tooltip, and
        // each button that disappears hides the tooltip (ToolTipTrigger.OnDisable), for example when a window closes.
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static bool ShowMessage(string text)
        {
            ToolTip tip = ToolTip._;
            if (tip.canvasGroup.alpha > 0f && tip.text.text == text) return true;
            if (tip.hovered != null) return false;   // the player reads the tooltip of a button
            tip.targetRect = null;
            tip.triggerWaitFrames = 0;
            SGModAPI.Notify(text, 6f);
            return false;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static string Date(long utcTicks) => DataUI.FormatSaveDate(utcTicks);

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static string Year(int months) => CityTitle.YearText(months);

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static Transform LoadPanel() => DataUI._.loadPanel.transform;

        // A copy of the Load tab, placed after it. Null: there is no free place for it.
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static Button AddSaveTab(string text, UnityAction onClick)
        {
            ButtonSpriteGroup group = DataUI._.tabButtons;
            ButtonSpriteGroup.GroupButton save = null, load = null;
            foreach (ButtonSpriteGroup.GroupButton b in group.buttons)
            {
                if (b.buttonID == "save") save = b;
                else if (b.buttonID == "load") load = b;
            }
            if (save == null || load == null) return null;

            Transform parent = load.button.transform.parent;
            if (save.button.transform.parent != parent) return null;

            var others = new List<Box>();
            for (int i = 0; i < parent.childCount; i++)
            {
                Transform child = parent.GetChild(i);
                if (!child.gameObject.activeSelf) continue;
                if (child.gameObject == save.button.gameObject || child.gameObject == load.button.gameObject) continue;
                if (child.gameObject == DataUI._.savePanel || child.gameObject == DataUI._.loadPanel) continue;
                if (child is RectTransform r) others.Add(BoxOf(r));
            }

            Box saveBox = BoxOf((RectTransform)save.button.transform);
            Box loadBox = BoxOf((RectTransform)load.button.transform);
            if (!TabPlace.TryNext(group.buttons.Length, saveBox, loadBox, others, out Box next)) return null;

            Button tab = UnityEngine.Object.Instantiate(load.button, parent);
            tab.name = "Save Guard Tab";
            tab.transform.SetSiblingIndex(load.button.transform.GetSiblingIndex() + 1);

            // The copy would write the game's words again.
            foreach (LocText t in tab.GetComponentsInChildren<LocText>(true)) UnityEngine.Object.DestroyImmediate(t);
            foreach (LocKey k in tab.GetComponentsInChildren<LocKey>(true)) UnityEngine.Object.DestroyImmediate(k);

            // The copy keeps the click actions of the Load tab: replace them.
            tab.onClick = new Button.ButtonClickedEvent();
            tab.onClick.AddListener(onClick);
            tab.interactable = true;
            tab.GetComponent<Image>().sprite = load.inactiveSprite;

            float step = next.X - loadBox.X;
            tab.transform.localPosition = load.button.transform.localPosition + new Vector3(step, 0f, 0f);
            tab.GetComponentInChildren<TMP_Text>(true).text = text;
            return tab;
        }

        // Centre and size of a rectangle, in the units of its parent.
        private static Box BoxOf(RectTransform r)
        {
            Vector2 centre = (Vector2)r.localPosition + r.rect.center;
            Vector2 size = r.rect.size;
            return new Box(centre.x, centre.y, size.x, size.y);
        }
    }
}
