using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Xunit;
using Xunit.Abstractions;

namespace FireDepartment.ContractTests
{
    /// <summary>
    /// The mod looks at the names of the game's code for its own fires (GameFireCode in the mod). When the installed game has such a
    /// name, the random fires of the mod pause and the player is asked. These checks tell when a game update brings fires of its own.
    /// </summary>
    public class GameFiresContractTests
    {
        private readonly ITestOutputHelper output;

        public GameFiresContractTests(ITestOutputHelper output)
        {
            this.output = output;
        }

        [Fact]
        public void TheInstalledGameShowsNoFiresOfItsOwn()
        {
            Assembly game = GameAssembly.Get();
            if (game == null)
            {
                output.WriteLine(GameAssembly.SkipMessage());
                return;
            }
            string dll = typeof(BuiltModTests).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>().First(a => a.Key == "ModDll").Value;
            Assert.True(File.Exists(dll), "Build the mod first: " + dll);

            Type signs = Assembly.LoadFrom(dll).GetType("FireDepartment.Core.FireSigns", throwOnError: true);
            MethodInfo find = signs.GetMethod("Find", new[] { typeof(IEnumerable<string>) });
            var found = ((IEnumerable)find.Invoke(null, new object[] { GameNames(game) })).Cast<object>().ToList();

            Assert.True(found.Count == 0, "The game may have its own fires now: " + string.Join(", ", found));
        }

        [Fact]
        public void LotStateAlertAndIndicatorExistAsEnums()
        {
            if (GameAssembly.Get() == null)
            {
                output.WriteLine(GameAssembly.SkipMessage());
                return;
            }
            foreach (string name in new[] { "LotState", "Alert", "Indicator" })
            {
                Type type = GameAssembly.TypeOf(name);
                Assert.True(type != null && type.IsEnum, name + " is not an enum of the installed game");
            }
        }

        // The same names as GameFireCode.ReadNames in the mod: the types, the nested types, and the values of three enums.
        private static List<string> GameNames(Assembly game)
        {
            var names = new List<string>();
            IEnumerable<Type> types;
            try
            {
                types = game.GetTypes();
            }
            catch (ReflectionTypeLoadException ex)
            {
                types = ex.Types.Where(t => t != null);
            }
            foreach (Type type in types) AddType(type, names);

            foreach (string name in new[] { "LotState", "Alert", "Indicator" })
            {
                Type type = game.GetType(name);
                if (type == null || !type.IsEnum) continue;
                foreach (string value in Enum.GetNames(type)) names.Add(name + "." + value);
            }
            return names;
        }

        private static void AddType(Type type, List<string> names)
        {
            if (type.Name.IndexOf('<') < 0) names.Add(type.Name);
            foreach (Type nested in type.GetNestedTypes(BindingFlags.Public | BindingFlags.NonPublic)) AddType(nested, names);
        }
    }
}
