using System;
using System.Collections.Generic;
using System.Linq;
using CityChallenges.Logic;

namespace CityChallenges.Core
{
    /// <summary>
    /// The rows of the status slot (1.7): the mod, the level, the path with its money, each monument and landmark, and the medals.
    /// Only known values have a key. The money of a monument is not given: no split of the payment exists yet.
    /// </summary>
    public static class StatusRules
    {
        public const string ModId = "city-challenges";

        public static IList<IDictionary<string, object>> Rows(RewardsState rewards, CityState medals, WonderCatalog wonders,
            LevelTable levels, TextTable texts, string modName, bool benefitsOn, int pathPercent = 0, int now = -1)
        {
            var rows = new List<IDictionary<string, object>>();
            if (rewards == null || medals == null || texts == null) return rows;

            var mod = new Dictionary<string, object>();
            mod["id"] = ModId;
            mod["kind"] = "mod";
            mod["name"] = modName ?? string.Empty;
            rows.Add(mod);

            if (levels != null && rewards.HighestLevel >= 1 && rewards.HighestLevel <= levels.Top.Number)
            {
                var level = new Dictionary<string, object>();
                level["id"] = "level";
                level["kind"] = "level";
                level["name"] = texts.Get(TextKeys.LevelTitle(levels.Get(rewards.HighestLevel).Id));
                level["level"] = rewards.HighestLevel;
                rows.Add(level);
            }

            if (rewards.Path != null)
            {
                var path = new Dictionary<string, object>();
                path["id"] = "path";
                path["kind"] = "path";
                path["name"] = texts.Get(TextKeys.PathName(rewards.Path));
                // The percent of the path now (with the landmark point). No benefit text at 0 or with the option off.
                if (benefitsOn && pathPercent > 0) path["benefit"] = texts.Get(TextKeys.PathEffect(rewards.Path), pathPercent);
                if (rewards.PathMonth >= 0) path["month"] = rewards.PathMonth;
                // The last real payment: the path with its interest. No key when the benefits are off.
                if (benefitsOn) path["money"] = (float)(rewards.LastPath + rewards.LastInterest);
                rows.Add(path);
            }

            if (wonders != null)
            {
                foreach (WonderRecord record in rewards.Wonders)
                {
                    WonderDefinition def = wonders.Find(record.Id);
                    if (def == null) continue;

                    var row = new Dictionary<string, object>();
                    row["id"] = "wonder." + record.Id;
                    row["kind"] = def.IsLandmark ? "landmark" : "monument";
                    row["name"] = texts.Get(TextKeys.WonderName(record.Id));
                    // 1.7: a monument still being built is "building". No state key when the game month is unknown.
                    if (now >= 0) row["state"] = WonderRules.Complete(def, record, now) ? "done" : "building";
                    if (record.StartMonth >= 0) row["month"] = record.StartMonth;
                    if (def.IsLandmark && record.Lot != null)
                    {
                        row["x"] = (float)record.Lot.X;
                        row["z"] = (float)record.Lot.Z;
                    }
                    rows.Add(row);
                }
            }

            int gold = 0, silver = 0, bronze = 0;
            foreach (MedalRecord record in medals.Medals.Values)
            {
                if (record.Level == MedalLevel.Gold) gold++;
                else if (record.Level == MedalLevel.Silver) silver++;
                else if (record.Level == MedalLevel.Bronze) bronze++;
            }
            var medal = new Dictionary<string, object>();
            medal["id"] = "medals";
            medal["kind"] = "medal";
            medal["name"] = texts.Get(TextKeys.WindowMedals, gold, silver, bronze);
            rows.Add(medal);
            return rows;
        }
    }
}
