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
            return Parse(json, knownMetrics, null);
        }

        /// <summary>
        /// Same as <see cref="Parse(string, IEnumerable{string})"/>, and <paramref name="knownNeeds"/> lists the needs the game
        /// meets. A challenge with a need that is not listed is left out without a problem: it is not in this game.
        /// </summary>
        public static ChallengeCatalog Parse(string json, IEnumerable<string> knownMetrics, IEnumerable<string> knownNeeds)
        {
            var known = new HashSet<string>(knownMetrics ?? new string[0]);
            var needs = new HashSet<string>(knownNeeds ?? new string[0]);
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
                    if (def.Needs != null && !needs.Contains(def.Needs)) continue;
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

            object historyValue;
            if (d.TryGetValue("history", out historyValue))
            {
                if (!(historyValue is bool)) throw new FormatException("'history' must be true or false");
                def.History = (bool)historyValue;
            }
            object needValue;
            if (d.TryGetValue("needs", out needValue))
            {
                def.Needs = needValue as string;
                if (def.Needs == null || def.Needs.Length == 0) throw new FormatException("'needs' must be a text");
            }

            if (def.Kind == ChallengeKind.Comeback)
            {
                ParseComeback(d, def, known);
                return def;
            }
            if (d.ContainsKey("start") || d.ContainsKey("end") || d.ContainsKey("hold"))
                throw new FormatException("start, end and hold are for comeback challenges only");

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
            if (text == "comeback") return ChallengeKind.Comeback;
            throw new FormatException("kind must be 'race', 'level' or 'comeback'");
        }

        /// <summary>
        /// A comeback (1.7): "start" { op, goal, also? }, "end" (goal), "hold" (1 or more, for the start and the end),
        /// and "bronze" {}, "silver" { within }, "gold" { within }. Its metric and op are the crisis metric and the end op.
        /// </summary>
        private static void ParseComeback(Dictionary<string, object> d, ChallengeDefinition def, ISet<string> known)
        {
            if (d.ContainsKey("also")) throw new FormatException("a comeback has its start condition in 'start', not 'also'");
            if (def.MaxPopulation.HasValue) throw new FormatException("a comeback has no 'maxPop'");

            object startRaw;
            var s = d.TryGetValue("start", out startRaw) ? startRaw as Dictionary<string, object> : null;
            if (s == null) throw new FormatException("a comeback needs a 'start' object");

            var rule = new ComebackRule();
            rule.StartOp = Operators.Parse(Text(s, "op"));
            rule.StartGoal = Number(s, "goal");
            object alsoRaw;
            if (s.TryGetValue("also", out alsoRaw))
            {
                var a = alsoRaw as Dictionary<string, object>;
                if (a == null) throw new FormatException("'start.also' must be an object");
                rule.StartAlso = new Condition
                {
                    Metric = KnownMetric(a, "metric", known),
                    Op = Operators.Parse(Text(a, "op")),
                    Goal = Number(a, "goal")
                };
            }

            rule.EndGoal = Number(d, "end");
            if (!d.ContainsKey("hold")) throw new FormatException("a comeback needs 'hold'");
            rule.Hold = IntOr(d, "hold", 0);
            if (rule.Hold < 1) throw new FormatException("hold must be 1 or more");

            Dictionary<string, object> bronze = ObjectOf(d, "bronze");
            if (bronze.ContainsKey("within")) throw new FormatException("bronze has no 'within'");
            rule.SilverWithin = WithinOf(d, "silver");
            rule.GoldWithin = WithinOf(d, "gold");
            if (rule.GoldWithin.Value >= rule.SilverWithin.Value)
                throw new FormatException("gold 'within' must be less than silver 'within'");

            // The start and the end must never hold for the same value. An end rule and a start rule with the same
            // direction overlap; with opposite directions they must not reach each other.
            bool startUp = rule.StartOp == Comparison.GreaterOrEqual || rule.StartOp == Comparison.Greater;
            bool endUp = def.Op == Comparison.GreaterOrEqual || def.Op == Comparison.Greater;
            if (startUp == endUp) throw new FormatException("start and end can hold for the same value");
            if (startUp && rule.EndGoal >= rule.StartGoal) throw new FormatException("start and end can hold for the same value");
            if (!startUp && rule.EndGoal <= rule.StartGoal) throw new FormatException("start and end can hold for the same value");

            // Tiers of a comeback have no goal of their own: the rule above holds them. Hold keeps the counter's meaning.
            def.Bronze = new Tier { Goal = 0, Hold = rule.Hold };
            def.Silver = new Tier { Goal = 0, Hold = rule.Hold };
            def.Gold = new Tier { Goal = 0, Hold = rule.Hold };
            def.Comeback = rule;
        }

        private static Dictionary<string, object> ObjectOf(Dictionary<string, object> d, string name)
        {
            object raw;
            var o = d.TryGetValue(name, out raw) ? raw as Dictionary<string, object> : null;
            if (o == null) throw new FormatException("needs a '" + name + "' object");
            return o;
        }

        private static int? WithinOf(Dictionary<string, object> d, string name)
        {
            Dictionary<string, object> o = ObjectOf(d, name);
            int? within = OptionalInt(o, "within");
            if (!within.HasValue || within.Value < 1) throw new FormatException(name + " needs 'within' of 1 or more");
            return within;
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
