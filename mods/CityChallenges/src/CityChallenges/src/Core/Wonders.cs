using System;
using System.Collections.Generic;

namespace CityChallenges.Core
{
    /// <summary>One monument or world wonder of wonders.json.</summary>
    public sealed class WonderDefinition
    {
        public WonderDefinition(string id, int level, int priceMonths, int minPrice, int[] stageMonths,
            bool isMonument = false, bool needsPath = true)
        {
            Id = id;
            Level = level;
            PriceMonths = priceMonths;
            MinPrice = minPrice;
            StageMonths = stageMonths;
            IsMonument = isMonument;
            NeedsPath = needsPath;
        }

        /// <summary>The id of the wonder. Also the part of its texts' keys and its picture's name.</summary>
        public string Id { get; }

        /// <summary>True for a monument (kind "monument"): no stages, no done notice, no fireworks.</summary>
        public bool IsMonument { get; }

        /// <summary>True when a path must be chosen before the wonder can be built (needsPath in the file).</summary>
        public bool NeedsPath { get; }

        /// <summary>The mayor level that unlocks the wonder.</summary>
        public int Level { get; }

        /// <summary>The price in months of tax income.</summary>
        public int PriceMonths { get; }

        /// <summary>The lowest price.</summary>
        public int MinPrice { get; }

        /// <summary>The months at which stages 2, 3 and 4 start. The last one is the building time.</summary>
        public int[] StageMonths { get; }

        /// <summary>The months from the start to the complete wonder. 0 when there are no stages (a monument).</summary>
        public int BuildMonths
        {
            get { return StageMonths.Length == 0 ? 0 : StageMonths[StageMonths.Length - 1]; }
        }

        /// <summary>The number of stages: one more than the stage months. The last stage is the complete wonder.</summary>
        public int StageCount
        {
            get { return StageMonths.Length + 1; }
        }
    }

    /// <summary>The monuments and world wonders of the mod, from wonders.json. Pure code: no game types.</summary>
    public sealed class WonderCatalog
    {
        private const string Format = "city-wonders";
        private const int Version = 1;

        private readonly List<WonderDefinition> _wonders;

        private WonderCatalog(List<WonderDefinition> wonders)
        {
            _wonders = wonders;
        }

        /// <summary>The wonders, in the order of the file.</summary>
        public IReadOnlyList<WonderDefinition> Wonders
        {
            get { return _wonders; }
        }

        /// <summary>The wonder of an id, or null when the catalog does not know it.</summary>
        public WonderDefinition Find(string id)
        {
            foreach (WonderDefinition wonder in _wonders)
            {
                if (wonder.Id == id) return wonder;
            }
            return null;
        }

        /// <summary>Reads wonders.json. Throws FormatException on any bad content.</summary>
        public static WonderCatalog Parse(string json)
        {
            var root = Json.Parse(json) as Dictionary<string, object>;
            if (root == null) throw new FormatException("Wonders must be one JSON object.");

            object raw;
            if (!root.TryGetValue("format", out raw) || raw as string != Format)
                throw new FormatException("Wonders must have the format '" + Format + "'.");
            if (!root.TryGetValue("version", out raw) || !(raw is double) || (double)raw != Version)
                throw new FormatException("Wonders must have version " + Version + ".");

            var list = root.TryGetValue("wonders", out raw) ? raw as List<object> : null;
            if (list == null || list.Count == 0) throw new FormatException("Wonders must have a list of wonders.");

            var wonders = new List<WonderDefinition>();
            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (object item in list)
            {
                var entry = item as Dictionary<string, object>;
                if (entry == null) throw new FormatException("Each wonder must be an object.");

                string id = entry.TryGetValue("id", out raw) ? raw as string : null;
                if (string.IsNullOrEmpty(id)) throw new FormatException("A wonder has no id.");
                if (!ids.Add(id)) throw new FormatException("Wonder '" + id + "' is given twice.");

                string kind = entry.TryGetValue("kind", out raw) ? raw as string : null;
                if (kind != "monument" && kind != "wonder")
                    throw new FormatException("Wonder '" + id + "' must have kind 'monument' or 'wonder'.");
                bool needsPath = Flag(entry, "needsPath", id);

                int level = Whole(entry, "level", 0, id);
                int priceMonths = Whole(entry, "priceMonths", 0, id);
                int minPrice = Whole(entry, "minPrice", 0, id);
                int[] stages = StageList(entry, id);
                wonders.Add(new WonderDefinition(id, level, priceMonths, minPrice, stages, kind == "monument", needsPath));
            }
            return new WonderCatalog(wonders);
        }

        /// <summary>A true or false value that the entry must have.</summary>
        private static bool Flag(Dictionary<string, object> entry, string key, string id)
        {
            object raw;
            if (!entry.TryGetValue(key, out raw) || !(raw is bool))
                throw new FormatException("Wonder '" + id + "' must have '" + key + "' true or false.");
            return (bool)raw;
        }

        /// <summary>The stage months. The list may be empty (a monument has no stages).</summary>
        private static int[] StageList(Dictionary<string, object> entry, string id)
        {
            object raw;
            var list = entry.TryGetValue("stageMonths", out raw) ? raw as List<object> : null;
            if (list == null)
                throw new FormatException("Wonder '" + id + "' must have a list 'stageMonths'.");

            var months = new int[list.Count];
            int previous = 0;
            for (int i = 0; i < list.Count; i++)
            {
                int month = WholeValue(list[i], 1);
                if (month < 0 || month <= previous)
                    throw new FormatException("The 'stageMonths' of wonder '" + id + "' must rise and be 1 or more.");
                months[i] = month;
                previous = month;
            }
            return months;
        }

        private static int Whole(Dictionary<string, object> entry, string key, int min, string id)
        {
            object raw;
            if (!entry.TryGetValue(key, out raw)) throw new FormatException("Wonder '" + id + "' has no '" + key + "'.");
            int value = WholeValue(raw, min);
            if (value < 0) throw new FormatException("Wonder '" + id + "' has no whole number '" + key + "' of " + min + " or more.");
            return value;
        }

        /// <summary>A whole number from min to int.MaxValue, or -1 when the value is not one.</summary>
        private static int WholeValue(object raw, int min)
        {
            if (!(raw is double)) return -1;
            double value = (double)raw;
            if (Math.Floor(value) != value || value < min || value > int.MaxValue) return -1;
            return (int)value;
        }
    }
}
