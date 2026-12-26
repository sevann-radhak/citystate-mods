using System;
using System.Collections.Generic;
using CityChallenges.Core;
using Xunit;

namespace CityChallenges.Tests
{
    internal static class Fixtures
    {
        /// <summary>Metric names used by the inline test packs.</summary>
        public static readonly string[] Metrics = { "population", "value", "cash", "stars", "gdpRank" };

        public static ChallengeCatalog Catalog(params string[] challengeJson)
        {
            var catalog = ChallengeCatalog.Parse("{\"challenges\":[" + string.Join(",", challengeJson) + "]}", Metrics);
            Assert.Empty(catalog.Problems);
            return catalog;
        }

        public static CitySample Live(int month, double value, int pop = 10000, double cash = 1, bool withHelp = false)
        {
            return new CitySample(month, pop, Values(value, pop, cash), withHelp, false);
        }

        public static CitySample History(int month, double value, int pop = 10000)
        {
            return new CitySample(month, pop, Values(value, pop, 1), false, true);
        }

        public static ChallengeEngine Engine(ChallengeCatalog catalog, CityState state, List<string> log = null)
        {
            return new ChallengeEngine(catalog, state, log == null ? (Action<string>)null : line => log.Add(line));
        }

        private static IReadOnlyDictionary<string, double> Values(double value, int pop, double cash)
        {
            return new Dictionary<string, double>
            {
                { "value", value },
                { "population", pop },
                { "cash", cash },
                { "stars", 0 }
            };
        }

        // Race, goal 75, hold 12 by default. Silver before year 12, gold before year 5.
        public const string RaceJson =
            "{\"id\":\"race\",\"chapter\":\"c\",\"kind\":\"race\",\"metric\":\"value\",\"op\":\">=\"," +
            "\"bronze\":{\"goal\":75},\"silver\":{\"goal\":75,\"before\":12},\"gold\":{\"goal\":75,\"before\":5}}";

        // Race, hold 1 (once). Gold before year 6, silver before year 12.
        public const string OnceJson =
            "{\"id\":\"once\",\"chapter\":\"c\",\"kind\":\"race\",\"metric\":\"value\",\"op\":\">=\"," +
            "\"bronze\":{\"goal\":75,\"hold\":1},\"silver\":{\"goal\":75,\"hold\":1,\"before\":12},\"gold\":{\"goal\":75,\"hold\":1,\"before\":6}}";

        // Level, goal <= 5 for all tiers, holds 12 / 36 / 60 (like Work for everyone).
        public const string HoldLadderJson =
            "{\"id\":\"jobs\",\"chapter\":\"c\",\"kind\":\"level\",\"metric\":\"value\",\"op\":\"<=\"," +
            "\"bronze\":{\"goal\":5,\"hold\":12},\"silver\":{\"goal\":5,\"hold\":36},\"gold\":{\"goal\":5,\"hold\":60}}";

        // Level, goal >= 75 / 80 / 85.
        public const string LevelJson =
            "{\"id\":\"qol\",\"chapter\":\"c\",\"kind\":\"level\",\"metric\":\"value\",\"op\":\">=\"," +
            "\"bronze\":{\"goal\":75},\"silver\":{\"goal\":80},\"gold\":{\"goal\":85}}";
    }
}
