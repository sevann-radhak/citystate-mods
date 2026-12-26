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

namespace FireDepartment.ContractTests
{
    /// <summary>
    /// Checks the DLL of the mod, not a list of names: each type, field and method that the DLL uses must exist in the installed game.
    /// After a game update, run it with the DLL that the players have:
    ///   dotnet test -c Release -p:ModDll="...\Mods\Fire Department\FireDepartment.dll"
    /// </summary>
    public class BuiltModTests
    {
        // A member of a generic method of the mod has an open type: any type closes it.
        private static readonly Type[] AnyType = { typeof(Delegate) };

        private readonly ITestOutputHelper output;

        public BuiltModTests(ITestOutputHelper output)
        {
            this.output = output;
        }

        [Fact]
        public void EveryMemberThatTheModUsesExistsInTheGame()
        {
            string dll = typeof(BuiltModTests).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>().First(a => a.Key == "ModDll").Value;
            if (GameAssembly.Get() == null)
            {
                output.WriteLine(GameAssembly.SkipMessage());
                return;
            }
            Assert.True(File.Exists(dll), "Build the mod first: " + dll);

            Module mod = Assembly.LoadFrom(dll).ManifestModule;
            var missing = new List<string>();
            int count = 0;
            using (var file = new PEReader(File.OpenRead(dll)))
            {
                MetadataReader reader = file.GetMetadataReader();
                foreach (EntityHandle handle in reader.TypeReferences.Select(h => (EntityHandle)h).Concat(reader.MemberReferences.Select(h => (EntityHandle)h)))
                {
                    count++;
                    try
                    {
                        mod.ResolveMember(MetadataTokens.GetToken(handle), null, AnyType);
                    }
                    catch (Exception)
                    {
                        missing.Add(NameOf(reader, handle));
                    }
                }
            }

            output.WriteLine(count + " types and members used by " + dll);
            Assert.True(missing.Count == 0, missing.Count + " of " + count + " are not in the installed game: " + string.Join(", ", missing));
        }

        // The card of the fire safety map must show the building of the game's panel. A click that the mod reads on its own can miss
        // one that the game takes: the player then sees the panel of the game and no card.
        [Fact]
        public void TheSafetyMapFollowsTheBuildingPanelOfTheGame()
        {
            string dll = typeof(BuiltModTests).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>().First(a => a.Key == "ModDll").Value;
            Assert.True(File.Exists(dll), "Build the mod first: " + dll);

            using (var file = new PEReader(File.OpenRead(dll)))
            {
                MetadataReader reader = file.GetMetadataReader();
                var used = reader.MemberReferences.Select(h => NameOf(reader, h)).ToList();
                Assert.Contains("Census.GetCurrentCensusLot", used);
            }
        }

        private static string NameOf(MetadataReader reader, EntityHandle handle)
        {
            if (handle.Kind == HandleKind.TypeReference) return reader.GetString(reader.GetTypeReference((TypeReferenceHandle)handle).Name);
            MemberReference member = reader.GetMemberReference((MemberReferenceHandle)handle);
            string name = reader.GetString(member.Name);
            return member.Parent.Kind == HandleKind.TypeReference ? NameOf(reader, member.Parent) + "." + name : name;
        }
    }
}
