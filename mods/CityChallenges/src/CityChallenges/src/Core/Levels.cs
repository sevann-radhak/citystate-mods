using System;
using System.Collections.Generic;

namespace CityChallenges.Core
{
    /// <summary>One mayor level of levels.json.</summary>
    public sealed class LevelDefinition
    {
        public LevelDefinition(int number, string id, int points, int yearlyStars)
        {
            Number = number;
            Id = id;
            Points = points;
            YearlyStars = yearlyStars;
        }

        /// <summary>Place in the list, from 1.</summary>
        public int Number { get; }
        public string Id { get; }
        /// <summary>Medal points that give this level.</summary>
        public int Points { get; }
        /// <summary>Stars of the fireworks at each new city year. 0 means none.</summary>
        public int YearlyStars { get; }
    }

    /// <summary>The mayor levels, lowest first. Level 0 (no points) is not in the list.</summary>
    public sealed class LevelTable
    {
        private const string Format = "city-levels";
        private const int Version = 1;
        private const int MaxStars = 5;

        private readonly List<LevelDefinition> _levels;

        private LevelTable(List<LevelDefinition> levels)
        {
            _levels = levels;
        }

        /// <summary>The highest level.</summary>
        public LevelDefinition Top
        {
            get { return _levels[_levels.Count - 1]; }
        }

        /// <summary>The level of a number from 1 to Top.Number.</summary>
        public LevelDefinition Get(int number)
        {
            if (number < 1 || number > _levels.Count) throw new ArgumentOutOfRangeException("number");
            return _levels[number - 1];
        }

        /// <summary>The number of the highest level whose points are reached; 0 when none is.</summary>
        public int LevelAt(int points)
        {
            int number = 0;
            foreach (LevelDefinition level in _levels)
            {
                if (points >= level.Points) number = level.Number;
            }
            return number;
        }

        /// <summary>Reads levels.json. Throws FormatException on any bad content.</summary>
        public static LevelTable Parse(string json)
        {
            var root = Json.Parse(json) as Dictionary<string, object>;
            if (root == null) throw new FormatException("Levels must be one JSON object.");

            object raw;
            if (!root.TryGetValue("format", out raw) || raw as string != Format)
                throw new FormatException("Levels must have the format '" + Format + "'.");
            if (!root.TryGetValue("version", out raw) || !(raw is double) || (double)raw != Version)
                throw new FormatException("Levels must have version " + Version + ".");

            var list = root.TryGetValue("levels", out raw) ? raw as List<object> : null;
            if (list == null || list.Count == 0) throw new FormatException("Levels must have a list of levels.");

            var levels = new List<LevelDefinition>();
            var ids = new HashSet<string>(StringComparer.Ordinal);
            int previous = 0;
            foreach (object item in list)
            {
                var entry = item as Dictionary<string, object>;
                if (entry == null) throw new FormatException("Each level must be an object.");

                string id = entry.TryGetValue("id", out raw) ? raw as string : null;
                if (string.IsNullOrEmpty(id)) throw new FormatException("A level has no id.");
                if (!ids.Add(id)) throw new FormatException("Level '" + id + "' is given twice.");

                int points = Whole(entry, "points", id);
                if (points <= previous) throw new FormatException("The points of level '" + id + "' must rise.");
                previous = points;

                int stars = Whole(entry, "yearlyStars", id);
                if (stars < 0 || stars > MaxStars)
                    throw new FormatException("The stars of level '" + id + "' must be 0 to " + MaxStars + ".");

                levels.Add(new LevelDefinition(levels.Count + 1, id, points, stars));
            }
            return new LevelTable(levels);
        }

        private static int Whole(Dictionary<string, object> entry, string key, string id)
        {
            object raw;
            if (entry.TryGetValue(key, out raw) && raw is double)
            {
                double value = (double)raw;
                if (Math.Floor(value) == value && value >= int.MinValue && value <= int.MaxValue) return (int)value;
            }
            throw new FormatException("Level '" + id + "' has no whole number '" + key + "'.");
        }
    }

    /// <summary>The level of one city now.</summary>
    public sealed class LevelStatus
    {
        public int Points { get; set; }

        /// <summary>0 when the city has no points.</summary>
        public int Level { get; set; }

        /// <summary>True when the level would be lower without the medals won with help.</summary>
        public bool WithHelp { get; set; }

        /// <summary>The level after this one; null at the top.</summary>
        public LevelDefinition Next { get; set; }

        /// <summary>The points that give the next level; 0 at the top.</summary>
        public int PointsForNext { get; set; }
    }

    public static class Levels
    {
        /// <summary>
        /// Points are the best medal of each challenge of the pack: bronze 1, silver 2, gold 3.
        /// The level is calculated from the medals only, so nothing new is saved.
        /// </summary>
        public static LevelStatus StatusOf(LevelTable table, ChallengeCatalog catalog, CityState state)
        {
            if (table == null) throw new ArgumentNullException("table");
            if (catalog == null) throw new ArgumentNullException("catalog");
            if (state == null) throw new ArgumentNullException("state");

            int points = 0;
            int clean = 0;
            foreach (ChallengeDefinition def in catalog.Challenges)
            {
                MedalRecord record;
                if (!state.Medals.TryGetValue(def.Id, out record)) continue;
                points += (int)record.Level;
                if (!record.WithHelp) clean += (int)record.Level;
            }

            int level = table.LevelAt(points);
            LevelDefinition next = level < table.Top.Number ? table.Get(level + 1) : null;
            return new LevelStatus
            {
                Points = points,
                Level = level,
                WithHelp = table.LevelAt(clean) < level,
                Next = next,
                PointsForNext = next == null ? 0 : next.Points
            };
        }
    }
}
