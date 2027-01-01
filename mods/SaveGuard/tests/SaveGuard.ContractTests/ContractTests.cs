using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;
using Xunit;
using Xunit.Abstractions;

namespace SaveGuard.ContractTests
{
    /// <summary>
    /// Reads the member references of the built SaveGuard.dll and looks for each one in the installed game: name, type and signature.
    /// So the list is always complete, and after a game update this test says what is missing.
    /// </summary>
    public class ContractTests
    {
        // A member of a generic type or method of the mod has an open type, also the types that the compiler makes for "new { A, B }".
        // Any type closes it. Without this, the test says "missing" about members that are in the mod itself.
        private static readonly Type[] AnyType = Enumerable.Repeat(typeof(object), 8).ToArray();

        private readonly ITestOutputHelper output;

        public ContractTests(ITestOutputHelper output)
        {
            this.output = output;
        }

        [Fact]
        public void Every_member_that_the_mod_uses_exists_in_the_installed_game()
        {
            string managed = Setting("ManagedDir");
            string mod = Setting("ModDll");
            if (!File.Exists(Path.Combine(managed, "Assembly-CSharp.dll")) || !File.Exists(mod))
            {
                output.WriteLine("Skipped. Game: " + managed + ". Mod: " + mod);
                return;
            }

            AppDomain.CurrentDomain.AssemblyResolve += (sender, args) =>
            {
                string path = Path.Combine(managed, new AssemblyName(args.Name).Name + ".dll");
                return File.Exists(path) ? Assembly.LoadFrom(path) : null;
            };
            Module module = Assembly.LoadFrom(mod).ManifestModule;

            var missing = new List<string>();
            int count = 0;
            using (var file = new PEReader(File.OpenRead(mod)))
            {
                MetadataReader reader = file.GetMetadataReader();
                foreach (MemberReferenceHandle handle in reader.MemberReferences)
                {
                    count++;
                    string name = reader.GetString(reader.GetMemberReference(handle).Name);
                    try
                    {
                        module.ResolveMember(MetadataTokens.GetToken(handle), AnyType, AnyType);
                    }
                    catch (Exception e)
                    {
                        missing.Add(name + ": " + e.Message);
                    }
                }
            }

            output.WriteLine(count + " members checked");
            Assert.True(count > 50, "Only " + count + " members found: the test does not read the mod");
            Assert.True(missing.Count == 0, "The installed game does not have:\n" + string.Join("\n", missing));
        }

        private static string Setting(string key)
        {
            return typeof(ContractTests).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>().First(a => a.Key == key).Value;
        }
    }
}
