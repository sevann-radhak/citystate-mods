using System.Collections.Generic;
using System.Text.RegularExpressions;
using CityAdvisor.src.Core.Localization;
using Xunit;

namespace CityAdvisor.Tests
{
    /// <summary>T-02: Spanish.json follows the Spanish glossary. One word for one thing; no old words.</summary>
    public class SpanishGlossaryTests
    {
        private const string StoryWordPattern = @"\b[Hh]ogar(es)?\b";

        /// <summary>Forbidden Spanish terms (regex) and the word to use instead.</summary>
        private static readonly (string Pattern, string Use)[] Forbidden =
        {
            (@"[Aa]utob[uú]s", "bus / buses"),
            (@"\b[Cc]asas?\b", "vivienda(s)"),
            (StoryWordPattern, "vivienda(s)"),
            (@"\b[Oo]brer[oa]s?\b", "trabajador(es)"),
            (@"\bParo\b", "Desempleo"),
            (@"\b[Cc]ostos?\b", "coste(s)"),
            (@"\b[Gg]astos de servicio", "costes de servicios"),
            (@"\b[Gg]astos por servicio", "costes por servicio"),
            (@"baja gastos", "baja costes"),
            (@"Planificar", "Plan (el botón)"),
            (@"El personal no llega", "Los trabajadores no llegan"),
            (@"\bConstruye una? \{", "Construye otro edificio: {0}"),
            (@"unos \{\d\}% menos crimen", "un {0}% menos de crimen"),
            (@"\d [%]", "12% sin espacio"),
            (@"\bSobra\b", "Sobredimensionado"),
        };

        [Fact]
        public void SpanishHasNoForbiddenTerm()
        {
            Dictionary<string, string> spanish = LocFiles.Load("Spanish.json");
            foreach (var (pattern, use) in Forbidden)
            {
                var rx = new Regex(pattern);
                foreach (var pair in spanish)
                {
                    // "hogar" is the word of the home story only (2.2.0): the story keys say "hogar" on purpose, and so do the
                    // story's news title and its part name in the Story switch.
                    if (pattern == StoryWordPattern && (pair.Key.StartsWith("cityadvisor.story.", System.StringComparison.Ordinal)
                        || pair.Key.StartsWith("cityadvisor.whatsnew.v220.story.", System.StringComparison.Ordinal)
                        || pair.Key == "cityadvisor.contract.story"))
                    {
                        continue;
                    }
                    Assert.False(rx.IsMatch(pair.Value), pair.Key + ": \"" + pair.Value + "\" has a forbidden term (" + pattern + "). Use: " + use);
                }
            }
        }

        [Fact]
        public void TheGlossaryTermsAreUsedWhereTheyBelong()
        {
            Dictionary<string, string> spanish = LocFiles.Load("Spanish.json");
            Assert.Equal("Sobredimensionado", spanish["cityadvisor.status.expenses"]);
            Assert.Equal("Sobredimensionado", spanish["cityadvisor.status.networkExpenses"]);
            Assert.Equal("Plan", spanish["cityadvisor.plan.show"]);
            Assert.Contains("un {0}% menos de crimen", spanish["cityadvisor.crime.cut"]);
            Assert.Contains("Desempleo", spanish["cityadvisor.alert.jobs.title"]);
            Assert.Contains("poca gente puede ocupar estos puestos", spanish["cityadvisor.fix.noWorkers"]);
            Assert.Contains("Construye otro edificio: {0}", spanish["cityadvisor.advice.fix.relief"]);
        }

        [Fact]
        public void EveryProblemTitleOfSpanishIsPluralOrInvariable()
        {
            Dictionary<string, string> spanish = LocFiles.Load("Spanish.json");
            Regex singular = new Regex(@"\{0\} de \{1\}: (abandonado|cerrado|inundado|apagado|saturado|lleno|casi lleno|cochera sin uso|red demasiado grande)\s*$");
            foreach (var pair in spanish)
            {
                if (pair.Key.StartsWith("cityadvisor.problem.") && pair.Key.EndsWith(".title"))
                {
                    Assert.False(singular.IsMatch(pair.Value), pair.Key + ": " + pair.Value);
                }
            }
        }

        [Fact]
        public void EveryEnglishFixTextHasAnActionVerb()
        {
            // T-03: a fix line says what to do. The few lines that are only a note (suffixes) are listed.
            string[] notes =
            {
                "cityadvisor.fix.mixedMax", "cityadvisor.fix.expandGain", "cityadvisor.fix.expandNoCash", "cityadvisor.fix.expandLoan",
                "cityadvisor.fix.depotFull", "cityadvisor.fix.fundingSuffix", "cityadvisor.crime.fix", "cityadvisor.fix.expandFinal", "cityadvisor.health.fix.improveWhy",
            };
            string verbs = "Use|Build|Raise|Check|Connect|Protect|Dry|Switch|Plan|Fill|Zone|Add|Lower|Move|Place|Put|Look|Pay|Improve|Replace|Take|Make|Wait|Give|Do not|Nothing|First|Normal|It is|Already|Not a problem|Open|Fund|Help|Keep|Bulldoze|Delete|Sell";
            Regex action = new Regex("^(" + verbs + ")\\b|: (use|build|zone|add|raise|lower|plan)");
            Dictionary<string, string> english = LocFiles.Load("English.json");
            foreach (var pair in english)
            {
                if (!Regex.IsMatch(pair.Key, @"^cityadvisor\.(fix\.|[a-z]+\.fix\.|[a-z]+\.fix$|health\.fix|gameAlert\.fix)") || System.Array.IndexOf(notes, pair.Key) >= 0)
                {
                    continue;
                }
                Assert.True(action.IsMatch(pair.Value), pair.Key + " gives no action: " + pair.Value);
            }
        }
    }
}
