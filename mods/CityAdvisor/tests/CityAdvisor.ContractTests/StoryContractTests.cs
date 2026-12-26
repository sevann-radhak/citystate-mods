using System;
using System.Linq;
using System.Reflection;
using CityAdvisor.src.Core.Robustness;
using Xunit;
using Xunit.Abstractions;

namespace CityAdvisor.ContractTests
{
    /// <summary>2.2.0 block 1: the game members and enum values that the story reader depends on.</summary>
    public class StoryContractTests
    {
        private readonly ITestOutputHelper output;

        public StoryContractTests(ITestOutputHelper output)
        {
            this.output = output;
        }

        [Fact]
        public void TheGameHasEveryStoryMember()
        {
            if (GameAssembly.Get() == null)
            {
                output.WriteLine(GameAssembly.SkipMessage());
                return;
            }

            var missing = GameMembers.Missing(StoryMembers.All, GameAssembly.TypeOf);
            Assert.True(missing.Count == 0, "The game does not have: " + string.Join(", ", missing));
        }

        [Fact]
        public void TheEnumValuesMatchWhatTheReaderAssumes()
        {
            if (GameAssembly.Get() == null)
            {
                output.WriteLine(GameAssembly.SkipMessage());
                return;
            }

            Assert.Equal(1, EnumValue("ServiceType", "Elementary"));
            Assert.Equal(2, EnumValue("ServiceType", "HighSchool"));
            Assert.Equal(0, EnumValue("Commute", "Car"));
            Assert.Equal(1, EnumValue("Commute", "Walker"));
            Assert.Equal(0, EnumValue("Activity", "None"));   // 2.2.0 block 3: the "Now" line reads no activity as "none"
        }

        [Fact]
        public void TheAgentsAreANativeArrayOfTrafficAgent()
        {
            if (GameAssembly.Get() == null)
            {
                output.WriteLine(GameAssembly.SkipMessage());
                return;
            }

            // 2.2.0 block 3: the "Now" line copies one agent from TrafficManager.allAgents at TrafficUpdated.
            FieldInfo field = GameAssembly.TypeOf("TrafficManager")?.GetField("allAgents", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance);
            Assert.NotNull(field);
            Assert.True(field.FieldType.IsGenericType, "allAgents is not generic: " + field.FieldType.FullName);
            Assert.Equal("NativeArray`1", field.FieldType.GetGenericTypeDefinition().Name);
            Assert.Equal("TrafficAgent", field.FieldType.GetGenericArguments()[0].Name);
        }

        [Fact]
        public void TheNamesUsedAsText()
        {
            if (GameAssembly.Get() == null)
            {
                output.WriteLine(GameAssembly.SkipMessage());
                return;
            }

            Assert.True(HasName("AgentState", "Parked"), "AgentState.Parked");
            Assert.True(HasName("AgentState", "Local"), "AgentState.Local");
            Assert.True(HasName("AgentState", "WaitingAtStop"), "AgentState.WaitingAtStop");

            foreach (string estate in new[] { "BR", "AR", "BO", "AO", "BI", "AI", "POL" })
            {
                Assert.True(HasName("EstateType", estate), "EstateType." + estate);
            }

            foreach (string service in new[] { "None", "Elementary", "HighSchool", "University", "PrivateElementary", "PrivateHighSchool", "Hospital", "Police", "Fire", "Prison" })
            {
                Assert.True(HasName("ServiceType", service), "ServiceType." + service);
            }
        }

        private static Type Need(string name)
        {
            Type type = GameAssembly.TypeOf(name);
            Assert.True(type != null, "The game has no type '" + name + "'");
            return type;
        }

        private static bool HasName(string typeName, string name)
        {
            return Enum.GetNames(Need(typeName)).Contains(name);
        }

        private static int EnumValue(string typeName, string name)
        {
            Type type = Need(typeName);
            Assert.True(HasName(typeName, name), typeName + "." + name + " is missing");
            return Convert.ToInt32(Enum.Parse(type, name));
        }
    }
}
