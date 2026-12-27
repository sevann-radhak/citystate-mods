using System;

namespace CityChallenges.Core
{
    /// <summary>
    /// The five city paths of 1.2. The ids are the words saved in city-rewards.json and the part of the text keys.
    /// </summary>
    public static class PathIds
    {
        public const string Industry = "industry";
        public const string Commerce = "commerce";
        public const string Middle = "middle";
        public const string Education = "education";
        public const string Traffic = "traffic";

        /// <summary>The paths in the order of the path window.</summary>
        public static readonly string[] All = { Industry, Commerce, Middle, Education, Traffic };

        /// <summary>True for one of the five ids.</summary>
        public static bool IsKnown(string path)
        {
            return path != null && Array.IndexOf(All, path) >= 0;
        }

        /// <summary>The challenges of the pack that "fit your city" for each path. Ids of base.json.</summary>
        public static string[] ChallengesOf(string path)
        {
            switch (path)
            {
                case Industry: return new[] { "jobs", "surplus", "smallrich" };
                case Commerce: return new[] { "income", "treasury", "taxes" };
                case Middle: return new[] { "middle", "qol", "health" };
                case Education: return new[] { "education", "hdi" };
                case Traffic: return new[] { "cars", "traffic", "air" };
                default: return new string[0];
            }
        }
    }
}
