using CityAdvisor.src.Core.Outcomes;
using CityAdvisor.src.Core.Robustness;
using CityAdvisor.src.Game.Fleet;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace CityAdvisor.src.Game
{
    /// <summary>
    /// The checks of the game version (R-01), once per city load: the things the mod reads by name or by position must
    /// still be there. Every test has its own try/catch; a test that throws counts as failed. Nothing is logged when
    /// all pass. The self-checks that need the game's own numbers (wasted money, school quality) run at the scans.
    /// </summary>
    public static class GameContract
    {
        private const BindingFlags AnyField = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;

        private static bool withNames;
        private static string detail;   // What the check that runs now found missing

        /// <summary>The state of Alerts, Fleet, Menus, Wealth and Classes. The other parts start on; the scans can turn them off.</summary>
        /// <param name="log">One line for each check that fails.</param>
        /// <param name="names">Diagnostics on: the line also names the missing members, or the error.</param>
        public static ContractState Check(Action<string> log, bool names)
        {
            withNames = names;
            bool alerts = Run("game alerts", log, AlertsMatch);
            bool fleet = Run("service vehicle fields", log, FleetStaffReader.AllFieldsPresent);
            bool menus = Run("data menu field", log, () => typeof(DataUI).GetField("dataPanelOpened", AnyField) != null);

            // Loc.modTexts has a fallback (the files of the mod): only a log line.
            _ = Run("Loc.modTexts", log, () => typeof(Loc).GetField("modTexts", AnyField) != null);

            bool wealth = Run("wealth fields", log, () => Has(GameMembers.Wealth)
                && typeof(LotData).GetField("health", AnyField).FieldType == typeof(byte));
            bool classes = Run("class demand fields", log, () => Has(GameMembers.Classes));
            bool lotCheck = Run("lot check members", log, () => Has(GameMembers.LotCheck));
            bool widening = Run("widening members", log, () => Has(GameMembers.Widening));   // 1.7.0 B5.7
            bool growth = Run("growth members", log, () => Has(GameMembers.Growth));          // 1.7.0 C6
            bool story = Run("household story members", log, () => Has(StoryMembers.All));    // 2.2.0
            _ = Run("land tax fields", log, () => Has(GameMembers.LandTax));                  // 1.9.0 B: optional, only a log line
            _ = Run("map input members", log, () => Has(GameMembers.MapInput));               // 2.2.1: optional, only a log line
            _ = Run("bus guide members", log, () => Has(GameMembers.BusGuide));               // 2.3.0: optional, only a log line
            _ = Run("yearly paper members", log, () => Has(GameMembers.YearlyPaper));         // 2.5.0: optional, only a log line
            // 2.6.0: optional, only a log line here. The flags below turn off the zone button and the park list only.
            bool zoneMap = Run("zone map members", log, () => Has(GameMembers.ZoneMap));
            bool parkScores = Run("park score members", log, () => Has(GameMembers.ParkScores));

            return new ContractState { Alerts = alerts, Fleet = fleet, Menus = menus, Wealth = wealth, Classes = classes, LotCheck = lotCheck, Widening = widening, Growth = growth, Story = story, ZoneMap = zoneMap, ParkScores = parkScores };
        }

        /// <summary>True when the game has every member of the list; otherwise their names are kept for the log line.</summary>
        private static bool Has(IReadOnlyList<GameMember> members)
        {
            IReadOnlyList<string> missing = GameMembers.Missing(members, name => typeof(Economy).Assembly.GetType(name));
            detail = string.Join(", ", missing);
            return missing.Count == 0;
        }

        /// <summary>The pulse reads the snapshot of the stats by position (69 values or more). Tested at the first scan that has it.</summary>
        public static bool? PulseMatches()
        {
            try
            {
                float[] snapshot = StatsUI._?.currentSnapshot;
                return snapshot == null ? null : snapshot.Length >= 69;
            }
            catch (Exception)
            {
                return false;
            }
        }

        private static bool AlertsMatch()
        {
            string[] game = Enum.GetNames(typeof(Alert));
            string[] mod = Enum.GetNames(typeof(GameAlert));
            if (!ContractCheck.SameNames(game, mod))
            {
                return false;
            }

            MainInterface ui = MainInterface._;
            return ui != null && ui.alertCounts != null && ui.alertCounts.Length == game.Length
                && typeof(MainInterface).GetField("alerts", BindingFlags.NonPublic | BindingFlags.Instance) != null;
        }

        private static bool Run(string name, Action<string> log, Func<bool> test)
        {
            bool ok;
            detail = null;
            try
            {
                ok = test();
            }
            catch (Exception e)
            {
                ok = false;
                detail = e.GetType().Name + ": " + e.Message;
            }

            if (!ok)
            {
                log?.Invoke("Game check failed: " + name + (withNames && !string.IsNullOrEmpty(detail) ? ": " + detail : string.Empty));
            }
            return ok;
        }
    }
}
