using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using CityAdvisor.src.Core.Localization;
using Xunit;

namespace CityAdvisor.Tests
{
    /// <summary>
    /// The text rules of 1.3.0 (DESIGN-v1.3.0.md, section 1), checked on the keys that 1.3.0 adds or changes:
    /// no sentence of the English or the Spanish text has more than 25 words (T1), and no text has an internal
    /// unit or word (T6: " 400 s", "pasada", "update", "pass "). A spec text that breaks a rule on purpose is listed
    /// in <see cref="Exceptions"/> with the rule it keeps; nothing else is weakened.
    /// </summary>
    public class TextRulesTests
    {
        private const int MaxWordsPerSentence = 25;

        /// <summary>The keys added or changed in 1.3.0 (Parts A, B and C2 and the moved land note), without the prefix.</summary>
        private static readonly string[] ChangedKeys =
        {
            // 1.3.0: the singular texts ("1 point") and the note of the rings
            "health.fix.weakHospitalFund.one", "coach.tax.points.one", "coach.class.health.one", "coach.class.commute.one", "coach.class.tax.one",
            "coach.class.housing.one", "coach.health.cause.one", "coach.do.taxPoints.one", "coach.effect.health.one",
            // Part A (approved texts)
            "coach.class.tax", "coach.tax.cost", "coach.cost.taxes", "coach.cost.taxesPerPoint", "alert.jobs.fixTax",
            "coach.debt.months", "help.pulse.productivity",
            // Part B
            "status.networkExpenses", "coach.tax.sources", "coach.do.cutWaste",
            "help.city.reserves", "help.city.inflation", "help.city.interest", "help.city.repayment", "help.city.tax",
            "help.city.taxes", "help.city.costs", "help.pulse.qol",
            "coach.edu.slow", "coach.class.commute", "alert.land.cause", "gameAlert.cause", "coach.jobs", "coach.pop",
            "coach.jobs.none", "coach.pop.none", "health.cause",
            // Part C2: the "If you do nothing" line and the land note that became a consequence
            "detail.consequence", "consequence.full", "consequence.full.education", "consequence.full.health",
            "consequence.full.security", "consequence.fillingSoon", "consequence.fewWorkers", "consequence.noWorkers",
            "consequence.network", "consequence.expenses", "consequence.busFleetShort", "consequence.finance.negative",
            "consequence.finance.debt", "consequence.alert.jobs", "consequence.alert.workers", "consequence.alert.parking",
            "consequence.alert.access", "consequence.alert.flood", "consequence.crime", "consequence.health",
            "alert.land.note",
            // 1.3.0, C4 (demand) and section 5 (What's new)
            "help.city.demand", "consequence.demand.abandon", "consequence.demand.max", "city.demand.title",
            "city.demand.homes", "city.demand.business", "demand.homes.risk", "demand.homes.surplus",
            "demand.homes.max", "demand.homes.need", "demand.jobs.risk", "demand.jobs.surplus", "demand.jobs.max",
            "demand.jobs.need", "demand.balance", "demand.rising", "demand.falling", "demand.toward",
            "demand.joined", "demand.lines", "demand.abandon.title", "demand.abandon.fixHomes",
            "demand.abandon.fixJobs", "demand.surplus.title", "demand.surplus.fix", "demand.max.title",
            "demand.max.fix", "whatsnew.v130.money.title", "whatsnew.v130.money.body", "whatsnew.v130.value.title",
            "whatsnew.v130.value.body", "whatsnew.v160.result.title", "whatsnew.v160.result.body", "whatsnew.v160.lot.title", "whatsnew.v160.lot.body",
            // The money advice: how much and its impact
            "finance.bankrupt.fixTax", "finance.bankrupt.fixTaxPart", "finance.bankrupt.fixWait", "finance.negative.fixDebtRate",
            "finance.negative.fixDebtStop", "finance.negative.fixTax", "finance.negative.fixTaxPart", "finance.debt.fixRate",
            "demand.abandon.fixJobsTax", "insight.expensiveSave", "fix.lowBuildingBudgetCost", "fix.lowBuildingBudgetGroup",
            "advice.oversupply.fixSave", "health.fix.weakHospitalFund", "coach.class.upperTaxCost", "coach.jobs.noneTax",
            "coach.do.cutWasteTen", "coach.effect.cutWasteTen", "coach.effect.debtRateStop", "coach.effect.debtSoonerZero",
            "coach.effect.partJobs", "coach.do.debtRateDown", "coach.do.debtRateUp", "coach.effect.debtRateDown",
            "coach.effect.debtSooner", "coach.debt.rate",
        };

        /// <summary>1.3.0 C1, C5 and the audit fixes: the keys that the audit added or changed (also in <see cref="ChangedKeys"/>).</summary>
        private static readonly string[] AuditKeys =
        {
            // 1.6.0 part 2 (design 2)
            "home.formulaChanged", "home.formulaChangedBy", "config.ruleMods", "config.ruleMods.tooltip", "config.keys", "config.keyClash",
            "otherMods.title", "otherMods.note", "otherMods.row", "coach.effect.fundingUnknown", "alert.jobs.fixTaxOnly",
            "finance.idleDebt.title", "finance.idleDebt.cause", "finance.idleDebt.consequence", "finance.idleDebt.fix",
            "finance.idleFund.title", "finance.idleFund.cause", "finance.idleFund.consequence", "finance.idleFund.fix",
            "finance.fundDebt.title", "finance.fundDebt.cause", "finance.fundDebt.fix",
            "jobs.growth.title", "jobs.stop.title", "jobs.note.small", "alert.jobs.cause",
            "finance.negative.causeNow", "consequence.finance.negativeNow", "finance.negative.note",
            "jobs.growth.fixZone", "jobs.growth.fixRoute", "alert.jobs.fixZone", "fix.abandonedLowDemand",
            "demand.homes.riskDown", "demand.towardSurplus", "demand.towardBalance", "demand.named", "demand.names.more",
            "demand.fixLines", "demand.abandon.fixHigh", "fix.expandFinal", "advice.fix.replace",
            "city.practices.title", "city.practices.protect", "city.practices.read", "city.practices.stop", "city.practices.check",
            // 2.3.0 (the bus guide, the stop numbers and the stop hint)
            "busadvice.detour.titleNoStops", "busadvice.stopHint", "guide.lanes", "guide.toStop", "guide.drag", "guide.done",
            "whatsnew.v250.paper.title", "whatsnew.v250.paper.body",
            "whatsnew.v230.guide.title", "whatsnew.v230.guide.body",
        };

        /// <summary>
        /// Spec texts that break a rule on purpose. The key and the rule it keeps. No exception left (P8): the " 400 s" rule
        /// looks for the unit "s" with no letter after it, so "400 segundos" is allowed.
        /// </summary>
        private static readonly HashSet<(string Key, string Rule)> Exceptions = new()
        {
        };

        /// <summary>T6: words and units that the game or the code uses, not the player.</summary>
        private static readonly string[] InternalWords = { " 400 s", "pasada", "update", "pass " };

        private static IEnumerable<string> FullKeys() => ChangedKeys.Concat(AuditKeys).Distinct().Select(k => "cityadvisor." + k).Concat(MonthKeys.Keys);

        [Fact]
        public void TheChangedKeysExistInEnglishAndSpanish()
        {
            Dictionary<string, string> english = LocFiles.Load("English.json");
            Dictionary<string, string> spanish = LocFiles.Load("Spanish.json");
            foreach (string key in FullKeys())
            {
                Assert.True(english.ContainsKey(key), "English has no " + key);
                Assert.True(spanish.ContainsKey(key), "Spanish has no " + key);
            }
        }

        [Fact]
        public void NoSentenceOfAChangedTextHasMoreThanTwentyFiveWords()
        {
            foreach (string file in new[] { "English.json", "Spanish.json" })
            {
                Dictionary<string, string> texts = LocFiles.Load(file);
                foreach (string key in FullKeys())
                {
                    foreach (string sentence in Sentences(texts[key]))
                    {
                        int words = Words(sentence);
                        Assert.True(words <= MaxWordsPerSentence,
                            file + " " + key + ": " + words + " words in one sentence: \"" + sentence + "\"");
                    }
                }
            }
        }

        [Fact]
        public void NoChangedTextHasAnInternalUnitOrWord()
        {
            foreach (string file in new[] { "English.json", "Spanish.json" })
            {
                Dictionary<string, string> texts = LocFiles.Load(file);
                foreach (string key in FullKeys())
                {
                    string text = texts[key].ToLowerInvariant();
                    foreach (string word in InternalWords)
                    {
                        if (Exceptions.Contains((key, word))) continue;
                        bool found = word == " 400 s"
                            ? Regex.IsMatch(text, @" 400 s(?!\p{L})")
                            : text.Contains(word.ToLowerInvariant(), StringComparison.Ordinal);
                        Assert.False(found, file + " " + key + " contains \"" + word + "\": " + texts[key]);
                    }
                }
            }
        }

        /// <summary>T13: no line of a text added or changed by the audit is longer than 160 characters, and no title longer than 60.</summary>
        [Fact]
        public void NoLineOfAChangedTextIsTooLong()
        {
            foreach (string file in new[] { "English.json", "Spanish.json" })
            {
                Dictionary<string, string> texts = LocFiles.Load(file);
                foreach (string key in AuditKeys.Select(k => "cityadvisor." + k))
                {
                    foreach (string line in texts[key].Split('\n'))
                    {
                        Assert.True(line.Length <= 160, file + " " + key + ": " + line.Length + " characters in one line: " + line);
                        if (key.EndsWith(".title", StringComparison.Ordinal))
                        {
                            Assert.True(line.Length <= 60, file + " " + key + ": a title of " + line.Length + " characters: " + line);
                        }
                    }
                }
            }
        }

        /// <summary>T-04: the changed Spanish texts say "puestos", not "empleos".</summary>
        [Fact]
        public void TheChangedSpanishTextsSayPuestos()
        {
            Dictionary<string, string> spanish = LocFiles.Load("Spanish.json");
            foreach (string key in FullKeys())
            {
                Assert.False(Regex.IsMatch(spanish[key], @"\bempleos\b"), key + " says \"empleos\": " + spanish[key]);
            }
        }

        /// <summary>The sentences of a text: a sentence ends at a full stop, !, ? or a line break. HTML tags do not count.</summary>
        private static IEnumerable<string> Sentences(string text)
        {
            string plain = Regex.Replace(text, "<[^>]+>", " ");
            return Regex.Split(plain, @"[.!?\n]+").Select(s => s.Trim()).Where(s => s.Length > 0);
        }

        /// <summary>The words of a sentence: space-separated tokens with a letter or a digit ("{0}%" counts, "·" does not).</summary>
        private static int Words(string sentence)
        {
            return sentence.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries)
                .Count(t => t.Any(char.IsLetterOrDigit));
        }
    }
}
