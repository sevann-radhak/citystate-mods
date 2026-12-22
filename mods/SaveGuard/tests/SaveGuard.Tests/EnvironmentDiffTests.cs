using System.Collections.Generic;
using System.Linq;
using SaveGuard.Core;
using Xunit;

namespace SaveGuard.Tests
{
    public class EnvironmentDiffTests
    {
        [Fact]
        public void Lines_list_removed_then_changed_then_added_mods()
        {
            var before = new List<ModEntry> { TestWorld.Mod("alpha", "Alpha", "1.0"), TestWorld.Mod("gamma", "Gamma", "2.0") };
            var now = new List<ModEntry> { TestWorld.Mod("beta", "Beta", "1.0"), TestWorld.Mod("gamma", "Gamma", "2.1") };
            var lines = EnvironmentDiff.Lines(before, now);
            Assert.Equal(new List<string> { "- Alpha", "Gamma 2.0 > 2.1", "+ Beta 1.0" }, lines);
        }

        [Fact]
        public void Lines_are_empty_when_the_mods_are_the_same()
        {
            var before = new List<ModEntry> { TestWorld.Mod("alpha", "Alpha", "1.0") };
            var now = new List<ModEntry> { TestWorld.Mod("alpha", "Alpha", "1.0") };
            Assert.Empty(EnvironmentDiff.Lines(before, now));
        }

        [Fact]
        public void Lines_are_at_most_ten()
        {
            var before = new List<ModEntry>();
            var now = Enumerable.Range(1, 15).Select(i => TestWorld.Mod("m" + i, "Mod " + i, "1.0")).ToList();
            var lines = EnvironmentDiff.Lines(before, now);
            Assert.True(lines.Count <= 10, "at most 10 lines, got " + lines.Count);
            Assert.True(lines.Count > 0, "a change must give at least one line");
        }

        [Fact]
        public void Lines_inside_a_group_are_sorted_by_title()
        {
            var before = new List<ModEntry>();
            var now = new List<ModEntry> { TestWorld.Mod("z", "Zeta", "1.0"), TestWorld.Mod("a", "Alpha", "1.0") };
            var lines = EnvironmentDiff.Lines(before, now);
            Assert.Equal(new List<string> { "+ Alpha 1.0", "+ Zeta 1.0" }, lines);
        }

        [Fact]
        public void Lines_show_a_version_change_only_when_the_version_differs()
        {
            var before = new List<ModEntry> { TestWorld.Mod("alpha", "Alpha", "1.0") };
            var now = new List<ModEntry> { TestWorld.Mod("alpha", "Alpha", "1.1") };
            Assert.Equal(new List<string> { "Alpha 1.0 > 1.1" }, EnvironmentDiff.Lines(before, now));
        }
    }
}
