using System;
using System.IO;
using System.Linq;
using System.Reflection;

namespace CityAdvisor.ContractTests
{
    /// <summary>Loads the game's Assembly-CSharp.dll by path, for reflection only. Nothing of the game runs.</summary>
    internal static class GameAssembly
    {
        private static readonly object Gate = new();
        private static bool tried;
        private static Assembly assembly;
        private static string managedDir;

        public const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;

        public static string ManagedDir
        {
            get
            {
                Load();
                return managedDir;
            }
        }

        /// <summary>The built mod: CITYADVISOR_DLL, or the Release build of this repository.</summary>
        public static string ModDll
        {
            get
            {
                string other = Environment.GetEnvironmentVariable("CITYADVISOR_DLL");
                return !string.IsNullOrEmpty(other) ? other : typeof(GameAssembly).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
                    .FirstOrDefault(a => a.Key == "ModDll")?.Value ?? string.Empty;
            }
        }

        /// <summary>The game's assembly, or null when the DLL is not there (the tests then pass with a message).</summary>
        public static Assembly Get()
        {
            Load();
            return assembly;
        }

        public static string SkipMessage()
        {
            return "Skipped: Assembly-CSharp.dll not found in '" + ManagedDir + "'. Pass -p:GameDir=\"...\\Citystate Metropolis\" to run the contract checks.";
        }

        private static void Load()
        {
            lock (Gate)
            {
                if (tried)
                {
                    return;
                }
                tried = true;

                managedDir = typeof(GameAssembly).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
                    .FirstOrDefault(a => a.Key == "ManagedDir")?.Value ?? string.Empty;
                string path = Path.Combine(managedDir, "Assembly-CSharp.dll");
                if (!File.Exists(path))
                {
                    return;
                }

                // The game's own references (UnityEngine, mscorlib of Unity...) are found in the same folder.
                AppDomain.CurrentDomain.AssemblyResolve += (sender, args) =>
                {
                    string candidate = Path.Combine(managedDir, new AssemblyName(args.Name).Name + ".dll");
                    return File.Exists(candidate) ? Assembly.LoadFrom(candidate) : null;
                };
                assembly = Assembly.LoadFrom(path);
            }
        }

        /// <summary>A type of the game (all in the global namespace). Null when missing.</summary>
        public static Type TypeOf(string name)
        {
            return Get()?.GetType(name, throwOnError: false);
        }

        public static bool HasMember(Type type, string name)
        {
            for (Type t = type; t != null; t = t.BaseType)
            {
                if (t.GetField(name, Any) != null || t.GetProperty(name, Any) != null || t.GetMethods(Any).Any(m => m.Name == name) || t.GetEvent(name, Any) != null)
                {
                    return true;
                }
            }
            return false;
        }

        public static FieldInfo FieldOf(Type type, string name)
        {
            for (Type t = type; t != null; t = t.BaseType)
            {
                FieldInfo field = t.GetField(name, Any);
                if (field != null)
                {
                    return field;
                }
            }
            return null;
        }
    }
}
