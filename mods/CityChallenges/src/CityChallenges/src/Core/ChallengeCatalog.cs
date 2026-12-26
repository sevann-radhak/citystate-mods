using System;
using System.Collections.Generic;

namespace CityChallenges.Core
{
    /// <summary>
    /// The challenge pack read from JSON. A challenge that is invalid is skipped and
    /// explained in <see cref="Problems"/>. The other challenges keep working.
    /// </summary>
    public sealed class ChallengeCatalog
    {
        private readonly List<ChallengeDefinition> _challenges;
        private readonly List<string> _problems;
        private readonly Dictionary<string, ChallengeDefinition> _byId;

        private ChallengeCatalog(List<ChallengeDefinition> challenges, List<string> problems)
        {
            _challenges = challenges;
            _problems = problems;
            _byId = new Dictionary<string, ChallengeDefinition>();
            foreach (ChallengeDefinition def in challenges) _byId[def.Id] = def;
        }

        public IReadOnlyList<ChallengeDefinition> Challenges { get { return _challenges; } }

        public IReadOnlyList<string> Problems { get { return _problems; } }

        public ChallengeDefinition Find(string id)
        {
            ChallengeDefinition def;
            return _byId.TryGetValue(id, out def) ? def : null;
        }

        /// <summary>
        /// Reads a pack: { "challenges": [ ... ] }. Never throws for bad content; see Problems.
        /// </summary>
        /// <param name="json">Pack text.</param>
        /// <param name="knownMetrics">Metric names the game fills (normally <see cref="Metric.All"/>).</param>
        public static ChallengeCatalog Parse(string json, IEnumerable<string> knownMetrics)
        {
            var known = new HashSet<string>(knownMetrics ?? new string[0]);
            var challenges = new List<ChallengeDefinition>();
            var problems = new List<string>();

            object root;
            try
            {
                root = Json.Parse(json ?? string.Empty);
            }
            catch (FormatException e)
            {
                problems.Add("Pack is not readable JSON: " + e.Message);
                return new ChallengeCatalog(challenges, problems);
            }

            var rootObject = root as Dictionary<string, object>;

            object versionValue;
            if (rootObject != null && rootObject.TryGetValue("version", out versionValue)
                && !(versionValue is double && (double)versionValue == 1))
            {
                problems.Add("Pack version is not 1; this mod cannot read it.");
                return new ChallengeCatalog(challenges, problems);
            }

            object listValue;
            var items = (rootObject != null && rootObject.TryGetValue("challenges", out listValue))
                ? listValue as List<object>
                : null;
            if (items == null)
            {
                problems.Add("Pack needs an object with a \"challenges\" list.");
                return new ChallengeCatalog(challenges, problems);
            }

            var ids = new HashSet<string>();
            foreach (object item in items)
            {
                string id = PeekId(item);
                try
                {
                    ChallengeDefinition def = ParseChallenge(item, known);
                    if (!ids.Add(def.Id)) throw new FormatException("duplicate id");
                    challenges.Add(def);
                }
                catch (FormatException e)
                {
                    problems.Add("Challenge '" + id + "' skipped: " + e.Message);
                }
            }

            return new ChallengeCatalog(challenges, problems);
        }

        private static string PeekId(object item)
        {
            var d = item as Dictionary<string, object>;
            object value;
            if (d != null && d.TryGetValue("id", out value) && value is string) return (string)value;
            return "?";
        }

        private static ChallengeDefinition ParseChallenge(object raw, ISet<string> known)
        {
            var d = raw as Dictionary<string, object>;
            if (d == null) throw new FormatException("must be an object");

            var def = new ChallengeDefinition();
            def.Id = Text(d, "id");
            if (def.Id.Length == 0) throw new FormatException("id is empty");
            def.Chapter = Text(d, "chapter");
            if (def.Chapter.Length == 0) throw new FormatException("chapter is empty");
            def.Kind = ParseKind(Text(d, "kind"));
            def.Metric = KnownMetric(d, "metric", known);
            def.Op = Operators.Parse(Text(d, "op"));

            def.MinPopulation = IntOr(d, "minPop", 0);
            if (def.MinPopulation < 0) throw new FormatException("minPop is negative");
            def.MaxPopulation = OptionalInt(d, "maxPop");
            if (def.MaxPopulation.HasValue && def.MaxPopulation.Value < def.MinPopulation)
                throw new FormatException("maxPop is below minPop");

            def.Also = ParseAlso(d, known);
            if (def.Also != null && def.Also.Metric == def.Metric)
                throw new FormatException("'also' repeats the main metric");

            def.Bronze = ParseTier(d, "bronze");
            def.Silver = ParseTier(d, "silver");
            def.Gold = ParseTier(d, "gold");

            CheckKind(def);
            CheckStep(def, def.Bronze, def.Silver, "silver");
            CheckStep(def, def.Silver, def.Gold, "gold");
            return def;
        }

        private static ChallengeKind ParseKind(string text)
        {
            if (text == "race") return ChallengeKind.Race;
            if (text == "level") return ChallengeKind.Level;
            throw new FormatException("kind must be 'race' or 'level'");
        }

        private static Condition ParseAlso(Dictionary<string, object> d, ISet<string> known)
        {
            object raw;
            if (!d.TryGetValue("also", out raw)) return null;
            var a = raw as Dictionary<string, object>;
            if (a == null) throw new FormatException("'also' must be an object");
            return new Condition
            {
                Metric = KnownMetric(a, "metric", known),
                Op = Operators.Parse(Text(a, "op")),
                Goal = Number(a, "goal")
            };
        }

        private static Tier ParseTier(Dictionary<string, object> d, string name)
        {
            object raw;
            var t = (d.TryGetValue(name, out raw) ? raw as Dictionary<string, object> : null);
            if (t == null) throw new FormatException("needs a '" + name + "' object");

            var tier = new Tier();
            tier.Goal = Number(t, "goal");
            tier.Hold = IntOr(t, "hold", 12);
            if (tier.Hold < 1) throw new FormatException(name + ".hold must be 1 or more");
            tier.BeforeYear = OptionalInt(t, "before");
            if (tier.BeforeYear.HasValue && tier.BeforeYear.Value < 1)
                throw new FormatException(name + ".before must be 1 or more");
            return tier;
        }

        private static void CheckKind(ChallengeDefinition def)
        {
            if (def.Kind == ChallengeKind.Race)
            {
                if (def.Bronze.BeforeYear.HasValue)
                    throw new FormatException("race bronze has no year limit");
                if (!def.Silver.BeforeYear.HasValue || !def.Gold.BeforeYear.HasValue)
                    throw new FormatException("race silver and gold need 'before'");
                if (def.Silver.Goal != def.Bronze.Goal || def.Gold.Goal != def.Bronze.Goal)
                    throw new FormatException("race tiers share one goal");
            }
            else if (def.Bronze.BeforeYear.HasValue || def.Silver.BeforeYear.HasValue || def.Gold.BeforeYear.HasValue)
            {
                throw new FormatException("level challenges have no year limit");
            }
        }

        /// <summary>The harder tier must be at least as hard in every way and harder in one.</summary>
        private static void CheckStep(ChallengeDefinition def, Tier easier, Tier harder, string name)
        {
            double sign = (def.Op == Comparison.GreaterOrEqual || def.Op == Comparison.Greater) ? 1 : -1;
            double goalStep = (harder.Goal - easier.Goal) * sign;
            int holdStep = harder.Hold - easier.Hold;
            int beforeStep = (easier.BeforeYear ?? int.MaxValue) - (harder.BeforeYear ?? int.MaxValue);

            if (goalStep < 0 || holdStep < 0 || beforeStep < 0)
                throw new FormatException(name + " is easier than the tier before it");
            if (goalStep == 0 && holdStep == 0 && beforeStep == 0)
                throw new FormatException(name + " is not harder than the tier before it");
        }

        private static string Text(Dictionary<string, object> d, string key)
        {
            object value;
            var s = d.TryGetValue(key, out value) ? value as string : null;
            if (s == null) throw new FormatException("missing text '" + key + "'");
            return s;
        }

        private static string KnownMetric(Dictionary<string, object> d, string key, ISet<string> known)
        {
            string name = Text(d, key);
            if (!known.Contains(name)) throw new FormatException("unknown metric '" + name + "'");
            return name;
        }

        private static double Number(Dictionary<string, object> d, string key)
        {
            object value;
            if (!d.TryGetValue(key, out value) || !(value is double)) throw new FormatException("missing number '" + key + "'");
            return (double)value;
        }

        private static int? OptionalInt(Dictionary<string, object> d, string key)
        {
            object value;
            if (!d.TryGetValue(key, out value)) return null;
            if (!(value is double)) throw new FormatException("'" + key + "' must be a number");
            double v = (double)value;
            if (Math.Floor(v) != v || v > int.MaxValue || v < int.MinValue) throw new FormatException("'" + key + "' must be a whole number");
            return (int)v;
        }

        private static int IntOr(Dictionary<string, object> d, string key, int fallback)
        {
            int? value = OptionalInt(d, key);
            return value.HasValue ? value.Value : fallback;
        }
    }
}
