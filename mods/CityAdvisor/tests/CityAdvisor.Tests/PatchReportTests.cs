using System.Collections.Generic;
using System.Linq;
using CityAdvisor.src.Core.Robustness;
using Xunit;

namespace CityAdvisor.Tests
{
    /// <summary>Design 2.2 and 2.7 (tests 1, 3 and the decisions of 2.2 rules 2 to 5): the patch report is data, decided here, never in the game.</summary>
    public class PatchReportTests
    {
        [Fact]
        public void CleanNameRemovesRichTextTags()
        {
            Assert.Equal("Budget Assistant", PatchReport.CleanName("<b>Budget</b> <i>Assistant</i>"));
        }

        [Fact]
        public void CleanNameCollapsesSpacesAndTrims()
        {
            Assert.Equal("A B", PatchReport.CleanName("   A \n\t  B  "));
        }

        [Fact]
        public void CleanNameCutsLongNamesToFortyCharacters()
        {
            string raw = new string('x', 200);

            string clean = PatchReport.CleanName(raw);

            Assert.Equal(PatchReport.MaxNameLength, clean.Length);
        }

        [Fact]
        public void CleanNameGivesNullWhenNothingIsLeft()
        {
            Assert.Null(PatchReport.CleanName(null));
            Assert.Null(PatchReport.CleanName("   "));
            Assert.Null(PatchReport.CleanName("<b></b>"));
        }

        [Fact]
        public void NamesKeepOrderDropEmptyAndRepeat()
        {
            IReadOnlyList<string> names = PatchReport.Names(new[] { "Beta", null, "<b>Alpha</b>", "Beta", "" });

            Assert.Equal(new[] { "Beta", "Alpha" }, names);
        }

        [Fact]
        public void NoPatchMeansNoNotice()
        {
            Assert.Equal(PartNotice.None, PatchReport.Decide(patched: false, hasSelfTest: false, selfTestPass: null, namesKnown: false));
            Assert.Equal(PartNotice.None, PatchReport.Decide(patched: false, hasSelfTest: true, selfTestPass: true, namesKnown: false));
        }

        [Fact]
        public void PatchedPartWithoutSelfTestIsOnlyListed()
        {
            Assert.Equal(PartNotice.Listed, PatchReport.Decide(patched: true, hasSelfTest: false, selfTestPass: null, namesKnown: true));
        }

        [Fact]
        public void PatchedPartWhoseSelfTestDidNotRunIsListed()
        {
            Assert.Equal(PartNotice.Listed, PatchReport.Decide(patched: true, hasSelfTest: true, selfTestPass: null, namesKnown: true));
        }

        [Fact]
        public void PassingSelfTestIsQuietEvenWithAPatch()
        {
            Assert.Equal(PartNotice.Quiet, PatchReport.Decide(patched: true, hasSelfTest: true, selfTestPass: true, namesKnown: true));
        }

        [Fact]
        public void FailingSelfTestWithANamedPatchIsNamed()
        {
            Assert.Equal(PartNotice.Named, PatchReport.Decide(patched: true, hasSelfTest: true, selfTestPass: false, namesKnown: true));
        }

        [Fact]
        public void FailingSelfTestWithoutPatchesIsUnnamed()
        {
            Assert.Equal(PartNotice.Unnamed, PatchReport.Decide(patched: false, hasSelfTest: true, selfTestPass: false, namesKnown: false));
        }

        [Fact]
        public void FailingSelfTestWithAPatchWhoseNameIsUnknownIsUnnamed()
        {
            Assert.Equal(PartNotice.Unnamed, PatchReport.Decide(patched: true, hasSelfTest: true, selfTestPass: false, namesKnown: false));
        }

        [Fact]
        public void ModsOfCountsEachNameOnce()
        {
            var hits = new List<PatchHit>
            {
                new PatchHit("wealth", "GetWealthClassShares", new[] { "Mod A" }),
                new PatchHit("money", "WageIndex", new[] { "Mod A", "Mod B" }),
                new PatchHit("build", "DevelopLot", new string[0]),
            };

            Assert.Equal(new[] { "Mod A", "Mod B" }, PatchReport.ModsOf(hits));
        }

        [Fact]
        public void CleanNameLeavesNoOpenTag()
        {
            Assert.Equal("Mod color=red", PatchReport.CleanName("Mod <color=red"));
        }

        [Fact]
        public void SettingsListOnlyMethodsWithoutATestOrWithAFailedOne()
        {
            var hits = new List<PatchHit>
            {
                new PatchHit("services", "LotData.GetServiceCost", new[] { "Services" }),
                new PatchHit("wealth", "LotUtils.GetIncomeData", new[] { "Wealth" }, PatchGuard.Wealth),
                new PatchHit("classes", "Economy.SectorInvestment", new[] { "Taxes" }, PatchGuard.Investment),
                new PatchHit("build", "Economy.DevelopLot", new[] { "Build" }, PatchGuard.NotUsed),
            };

            Assert.Equal(new[] { "Services" }, (ContractState.Ok with { Patches = hits }).RuleMods);
            Assert.Equal(new[] { "Services", "Wealth" }, (ContractState.Ok with { Patches = hits, Wealth = false }).RuleMods);
            Assert.Equal(new[] { "Services", "Taxes" }, (ContractState.Ok with { Patches = hits, Investment = false }).RuleMods);
        }

        [Fact]
        public void SharesMatchWithinTheGap()
        {
            var pairs = new List<(float Game, float Mod)> { (0.30f, 0.302f), (0.50f, 0.5f) };

            Assert.True(PatchReport.SharesMatch(pairs));
        }

        [Fact]
        public void SharesDifferingByMoreThanTheGapFail()
        {
            var pairs = new List<(float Game, float Mod)> { (0.30f, 0.30f), (0.40f, 0.5f) };

            Assert.False(PatchReport.SharesMatch(pairs));
        }

        [Fact]
        public void SharesWithNoValuesOrNaNGiveNoDecision()
        {
            Assert.Null(PatchReport.SharesMatch(new List<(float Game, float Mod)>()));
            Assert.Null(PatchReport.SharesMatch(new List<(float Game, float Mod)> { (float.NaN, 0.5f) }));
            Assert.Null(PatchReport.SharesMatch(null));
        }

        [Fact]
        public void ContractStateDefaultsToNoRuleMods()
        {
            Assert.Empty(CityAdvisor.src.Core.Robustness.ContractState.Ok.RuleMods);
        }

        [Fact]
        public void ModsOnFindsAMethodAndTheMoveNextOfACoroutine()
        {
            // 1.7.2: a coroutine such as Economy.DevelopLot is patched on its MoveNext, whose class is "<DevelopLot>d__N".
            var hits = new[]
            {
                new PatchHit("wealth", "LotUtils.UpdateRealtimeStats", new[] { "Fire Department" }),
                new PatchHit("build", "<DevelopLot>d__5.MoveNext", new string[0]),
            };

            Assert.True(PatchReport.ModsOn(hits, "Economy.DevelopLot"));
            Assert.True(PatchReport.ModsOn(hits, "LotUtils.UpdateRealtimeStats"));
            Assert.False(PatchReport.ModsOn(hits, "Economy.FloorsToBuild"));
            Assert.False(PatchReport.ModsOn(null, "Economy.DevelopLot"));

            Assert.Equal(new[] { "Fire Department" }, PatchReport.NamesOn(hits, "LotUtils.UpdateRealtimeStats").ToArray());
            Assert.Empty(PatchReport.NamesOn(hits, "Economy.DevelopLot"));   // Patched, but no name known
        }
    }
}
