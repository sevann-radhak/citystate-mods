using System.Collections.Generic;
using ServiceFinder.src.Core.Domain;
using ServiceFinder.src.Core.Localization;

namespace ServiceFinder.Tests
{
    /// <summary>Builders and a fake text source shared by the tests.</summary>
    internal static class TestData
    {
        public static BuildingSnapshot Open(Category category = Category.Education, float users = 50f, float capacity = 100f)
        {
            return new BuildingSnapshot
            {
                Category = category,
                TypeName = "School",
                IsBuilt = true,
                IsOpen = true,
                Users = users,
                Capacity = capacity,
                Workers = 10f,
                Jobs = 10f,
                FundingPercent = 100f,
                Floors = 1,
                MaxFloors = 3,
            };
        }

        public static CityState Calm() => new CityState();

        /// <summary>A text source backed by a dictionary. Missing keys are not found.</summary>
        public sealed class DictionarySource : ITextSource
        {
            private readonly Dictionary<string, string> values;

            public DictionarySource(Dictionary<string, string> values)
            {
                this.values = values;
            }

            public bool TryGet(string key, out string text) => values.TryGetValue(key, out text);
        }
    }
}
