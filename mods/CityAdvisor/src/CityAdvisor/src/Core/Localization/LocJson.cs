using System;
using System.Collections.Generic;

namespace CityAdvisor.src.Core.Localization
{
    /// <summary>
    /// Reads a mod Loc file: {"entries":[{"key":"...","text":"..."}, ...]}. Pure code without Unity,
    /// so it is tested. Other properties are ignored. A damaged file throws <see cref="FormatException"/>.
    /// </summary>
    public static class LocJson
    {
        public static Dictionary<string, string> Parse(string json)
        {
            var result = new Dictionary<string, string>(StringComparer.Ordinal);
            var reader = new JsonReader(json ?? throw new ArgumentNullException(nameof(json)));
            object root = reader.ReadValue();
            reader.SkipSpace();
            if (!reader.AtEnd)
            {
                throw new FormatException("Text after the JSON value at " + reader.Position);
            }

            if (!(root is Dictionary<string, object> obj) || !obj.TryGetValue("entries", out object entries))
            {
                throw new FormatException("No \"entries\" list in the Loc file.");
            }

            if (!(entries is List<object> list))
            {
                throw new FormatException("\"entries\" is not a list.");
            }

            foreach (object item in list)
            {
                if (item is Dictionary<string, object> entry
                    && entry.TryGetValue("key", out object key) && key is string k
                    && entry.TryGetValue("text", out object text) && text is string t)
                {
                    result[k] = t;
                }
            }
            return result;
        }
    }
}
