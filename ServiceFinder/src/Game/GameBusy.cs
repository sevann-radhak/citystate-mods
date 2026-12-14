using System;
using UnityEngine;

namespace ServiceFinder.src.Game
{
    /// <summary>
    /// True while the player has another game tool or menu open (road tool, budget, stats, overlays).
    /// The building inspector does not count: the "Go" button opens it on purpose.
    /// Each source is checked on its own: a missing or changed game field only drops that source.
    /// </summary>
    public static class GameBusy
    {
        /// <summary>True while the game's own building info panel (Census) is open.</summary>
        public static bool InspectorOpen()
        {
            try
            {
                return Census._ != null && Census._.gameObject.activeInHierarchy;
            }
            catch (Exception)
            {
                return false;
            }
        }

        /// <summary>Escape or a right click on the map (not on a panel) clears the selection.</summary>
        public static bool ClearRequested()
        {
            try
            {
                if (Input.GetKeyDown(KeyCode.Escape))
                {
                    return true;
                }

                bool overUi = UnityEngine.EventSystems.EventSystem.current != null
                    && UnityEngine.EventSystems.EventSystem.current.IsPointerOverGameObject();
                return Input.GetMouseButtonDown(1) && !overUi;
            }
            catch (Exception)
            {
                return false;
            }
        }

        private static bool loggedBottomLeft;
        private static bool loggedLegacy;

        /// <summary>
        /// The game's Lares / Hitos window (milestones). Its panel is found by name in MainInterface and StatsUI
        /// (fields whose name says milestone, legacy, lares or achiev). "true" when one is shown, "false" when all
        /// of them are hidden, "n/a" when no such field exists (then nothing is hidden for it).
        /// </summary>
        public static string LegacyPanelOpen()
        {
            try
            {
                string result = "n/a";
                object[] owners = { MainInterface._, StatsUI._ };
                foreach (object owner in owners)
                {
                    if (owner == null)
                    {
                        continue;
                    }

                    foreach (System.Reflection.FieldInfo field in owner.GetType().GetFields(
                        System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance))
                    {
                        string name = field.Name.ToLowerInvariant();
                        if (!(name.Contains("milestone") || name.Contains("legacy") || name.Contains("lares") || name.Contains("achiev")))
                        {
                            continue;
                        }

                        object value = field.GetValue(owner);
                        bool shown = IsShown(value);
                        if (!loggedLegacy)
                        {
                            loggedLegacy = true;
                            Debug.Log("Service Finder: legacy window read from " + owner.GetType().Name + "." + field.Name
                                + " (" + (value == null ? "null" : value.GetType().Name) + ").");
                        }
                        if (shown)
                        {
                            return "true";
                        }
                        result = "false";
                    }
                }

                if (result == "n/a" && !loggedLegacy)
                {
                    loggedLegacy = true;
                    Debug.Log("Service Finder: no Lares/Hitos window field found; that window is not read.");
                }
                return result;
            }
            catch (Exception)
            {
                return "n/a";
            }
        }

        /// <summary>
        /// The game's Escape menu (tabs Graphics, Audio, Controls). Its panel is PlayerSettings.settingsPanelRect
        /// (public field, found in Assembly-CSharp.dll). "true" when shown, "false" when hidden, "n/a" when the
        /// settings object or its panel is missing.
        /// </summary>
        public static string EscMenuOpen()
        {
            try
            {
                PlayerSettings settings = PlayerSettings._;
                if (settings == null || settings.settingsPanelRect == null)
                {
                    return "n/a";
                }
                return IsShown(settings.settingsPanelRect) ? "true" : "false";
            }
            catch (Exception)
            {
                return "n/a";
            }
        }

        /// <summary>A GameObject or Component that is active in the hierarchy and, for a RectTransform, has a size above zero.</summary>
        private static bool IsShown(object value)
        {
            GameObject go = value as GameObject ?? (value as Component)?.gameObject;
            if (go == null || !go.activeInHierarchy)
            {
                return false;
            }
            if (value is RectTransform rt)
            {
                return rt.rect.width > 0f && rt.rect.height > 0f;
            }
            return true;
        }

        /// <summary>
        /// Visible state of the game's bottom-left bar, read from ToolManager.bottomLeft (field or property) when it
        /// is a GameObject, Component or bool. Returns "true", "false" or "n/a". Not used to hide the panel yet:
        /// bottomLeftOpen itself is always True, so the real signal of its menus is still unknown.
        /// </summary>
        public static string BottomLeftVisible()
        {
            try
            {
                ToolManager tools = ToolManager._;
                if (tools == null)
                {
                    return "n/a";
                }

                const System.Reflection.BindingFlags Flags = System.Reflection.BindingFlags.Public
                    | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
                System.Type type = tools.GetType();
                System.Reflection.FieldInfo field = type.GetField("bottomLeft", Flags);
                System.Reflection.PropertyInfo property = field == null ? type.GetProperty("bottomLeft", Flags) : null;
                if (field == null && property == null)
                {
                    if (!loggedBottomLeft)
                    {
                        loggedBottomLeft = true;
                        Debug.Log("Service Finder: ToolManager.bottomLeft not found; bottom-left menus are not read.");
                    }
                    return "n/a";
                }

                object value = field != null ? field.GetValue(tools) : property.GetValue(tools, null);
                string kind = value == null ? "null" : value.GetType().Name;
                if (!loggedBottomLeft)
                {
                    loggedBottomLeft = true;
                    Debug.Log("Service Finder: ToolManager.bottomLeft is " + kind + " (" + (field != null ? "field" : "property") + ").");
                }

                if (value is GameObject go)
                {
                    return go.activeInHierarchy ? "true" : "false";
                }
                if (value is Component component)
                {
                    return component.gameObject.activeInHierarchy ? "true" : "false";
                }
                if (value is bool flag)
                {
                    return flag ? "true" : "false";
                }
                return "n/a";
            }
            catch (Exception)
            {
                return "n/a";
            }
        }

        /// <summary>The raw state of the game's tool flags, for the log. Helps to find menus the mod does not see.</summary>
        public static string Describe()
        {
            try
            {
                ToolManager tools = ToolManager._;
                if (tools == null)
                {
                    return "tools=null";
                }

                return "main=" + (tools.openMainTool != null) + " bottomLeft=" + tools.bottomLeftOpen
                    + " bottomLeftVisible=" + BottomLeftVisible() + " legacyPanel=" + LegacyPanelOpen()
                    + " escMenu=" + EscMenuOpen()
                    + " overlay=" + tools.overlayOpen + " activeTool=" + (SGModAPI.ActiveTool != null)
                    + " budget=" + BudgetOpen() + " stats=" + StatsOpen();
            }
            catch (Exception e)
            {
                return "error " + e.GetType().Name;
            }
        }

        /// <summary>
        /// True while a game tool or menu is open. The budget and stats panels are checked with the game's own
        /// test (MainInterface.IsCenterPanelOpen on the panel): the component objects read active while closed.
        /// </summary>
        public static bool IsBusy()
        {
            try
            {
                ToolManager tools = ToolManager._;
                // bottomLeftOpen is not a menu: it reads True all the time (the bottom-left bar), so it is not used.
                if (tools != null && (tools.openMainTool != null || tools.overlayOpen))
                {
                    return true;
                }
            }
            catch (Exception)
            {
                // Ignored: this source is unknown after a game update.
            }

            if (BudgetOpen() || StatsOpen() || LegacyPanelOpen() == "true" || EscMenuOpen() == "true")
            {
                return true;
            }

            try
            {
                return SGModAPI.ActiveTool != null;
            }
            catch (Exception)
            {
                return false;
            }
        }

        public static bool BudgetOpen()
        {
            try
            {
                MainInterface ui = MainInterface._;
                return ui != null && ui.budgetPanel != null && MainInterface.IsCenterPanelOpen(ui.budgetPanel);
            }
            catch (Exception)
            {
                return false;
            }
        }

        public static bool StatsOpen()
        {
            try
            {
                MainInterface ui = MainInterface._;
                return ui != null && ui.statsPanel != null && MainInterface.IsCenterPanelOpen(ui.statsPanel);
            }
            catch (Exception)
            {
                return false;
            }
        }
    }
}
