using System;
using System.Collections.Generic;
using System.Linq;

namespace CityChallenges.Core
{
    /// <summary>
    /// The rows of the year slot (1.7): the path and monument money of a year, and the medals won in it.
    /// A year with a month missing from the payments history gives no money row. Medals of the history are not counted.
    /// </summary>
    public static class YearRules
    {
        public const string PathId = "path-money";
        public const string MonumentId = "monument-money";
        public const string MedalsId = "medals";

        public static IList<IDictionary<string, object>> Rows(RewardsState rewards, CityState medals, TextTable texts, int first, int last)
        {
            var rows = new List<IDictionary<string, object>>();
            if (rewards == null || medals == null || texts == null || first < 0 || last < first) return rows;

            double path;
            double monuments;
            if (Complete(rewards, first, last, out path, out monuments))
            {
                // A sum of 0 gives no row: no row for it, not 0 (design section 5).
                if (path > 0) rows.Add(MoneyRow(PathId, texts.Get(TextKeys.YearPath), path));
                if (monuments > 0) rows.Add(MoneyRow(MonumentId, texts.Get(TextKeys.YearMonuments), monuments));
            }

            var count = new Dictionary<string, object>();
            count["id"] = MedalsId;
            count["name"] = texts.Get(TextKeys.YearMedals);
            count["value"] = (float)MedalsWon(medals, first, last);
            count["unit"] = "count";
            count["good"] = "up";
            rows.Add(count);
            return rows;
        }

        /// <summary>True when every month of the window has its row. The sums are the money of the window.</summary>
        private static bool Complete(RewardsState rewards, int first, int last, out double path, out double monuments)
        {
            path = 0;
            monuments = 0;
            for (int month = first; month <= last; month++)
            {
                PaymentRecord record = rewards.Payments.FirstOrDefault(p => p.Month == month);
                if (record == null) return false;
                path += record.Path;
                monuments += record.Monuments;
            }
            return true;
        }

        private static int MedalsWon(CityState medals, int first, int last)
        {
            int count = 0;
            foreach (MedalRecord record in medals.Medals.Values)
            {
                if (record.Steps.Count > 0)
                {
                    count += record.Steps.Values.Count(s => !s.FromHistory && s.Month >= first && s.Month <= last);
                }
                else if (record.Level != MedalLevel.None && !record.FromHistory && record.Month >= first && record.Month <= last)
                {
                    count++;
                }
            }
            return count;
        }

        private static IDictionary<string, object> MoneyRow(string id, string name, double value)
        {
            var row = new Dictionary<string, object>();
            row["id"] = id;
            row["name"] = name;
            row["value"] = (float)value;
            row["unit"] = "money";
            row["good"] = "up";
            return row;
        }
    }
}
