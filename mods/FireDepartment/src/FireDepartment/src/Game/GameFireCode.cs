using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using FireDepartment.Core;

namespace FireDepartment.Game
{
    /// <summary>
    /// Looks at the names of the game's code, once in each scene, for its own fires. Only names are read: no code of the game
    /// is copied. A game that brings fires has new names with fire words; then the random fires of the mod pause and the
    /// player is asked, see <see cref="FireGuard"/>.
    /// </summary>
    internal static class GameFireCode
    {
        /// <summary>True when the game's code has a name with a fire word. False after an error.</summary>
        internal static bool Found { get; private set; }

        /// <summary>Reads the names and writes one line of the log.</summary>
        internal static void Look()
        {
            Found = false;
            List<string> names = FireSigns.Find(ReadNames());
            Found = names.Count > 0;
            if (Found) ModLog.Warning("Fires of the game in its code: " + string.Join(", ", names));
            else ModLog.Info("Fires of the game in its code: none");
        }

        // Keep this name and form: the test mod adds a name here.
        private static List<string> ReadNames()
        {
            var names = new List<string>();
            Assembly assembly = typeof(LotManager).Assembly;
            IEnumerable<Type> types;
            try
            {
                types = assembly.GetTypes();
            }
            catch (ReflectionTypeLoadException ex)
            {
                types = ex.Types.Where(t => t != null);
            }
            foreach (Type type in types) AddType(type, names);

            foreach (string name in new[] { "LotState", "Alert", "Indicator" })
            {
                Type type = assembly.GetType(name);
                if (type == null || !type.IsEnum) continue;
                foreach (string value in Enum.GetNames(type)) names.Add(name + "." + value);
            }
            return names;
        }

        // A type and the types inside it, at any depth.
        private static void AddType(Type type, List<string> names)
        {
            if (type.Name.IndexOf('<') < 0) names.Add(type.Name);
            foreach (Type nested in type.GetNestedTypes(BindingFlags.Public | BindingFlags.NonPublic)) AddType(nested, names);
        }
    }
}
