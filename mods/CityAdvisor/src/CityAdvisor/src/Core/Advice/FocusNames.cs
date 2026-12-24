using CityAdvisor.src.Core.Coverage;
using CityAdvisor.src.Core.Domain;
using CityAdvisor.src.Core.Localization;
using System;

namespace CityAdvisor.src.Core.Advising
{
    /// <summary>Short names of the cards that can be on the map, for the focus band and its legend ("unsafe area").</summary>
    public static class FocusNames
    {
        /// <summary>The short name of a card, or null when the caller should use the card title.</summary>
        public static TextRef NameOf(Advice a, Func<Category, TextRef> categoryName)
        {
            if (a == null)
            {
                return null;
            }

            if (a.Group?.Problem is ProblemId.Expenses or ProblemId.NetworkExpenses)
            {
                return a.Group.IsFire   // 1.7.1: the game's name of the service, not "Security"
                    ? new TextRef(FireKeys.Of(TextKeys.FocusNameExpenses, true), CoverageService.Fire)
                    : new TextRef(TextKeys.FocusNameExpenses, categoryName(a.Group.Category));
            }

            string id = a.Id ?? string.Empty;
            if (id.StartsWith("crime|", StringComparison.Ordinal))
            {
                return new TextRef(TextKeys.FocusNameCrime);
            }

            return id switch
            {
                "outcomes|health" => new TextRef(TextKeys.FocusNameHealth),
                CityAdvisor.src.Core.Zoning.ZoneGuide.CardId => new TextRef(TextKeys.FocusNameJobs),
                "alert|jobs" => new TextRef(TextKeys.FocusNameJobs),
                "alert|workers" => new TextRef(TextKeys.FocusNameWorkers),
                "alert|land" => new TextRef(TextKeys.FocusNameLand),
                "alert|parking" => new TextRef(TextKeys.FocusNameParking),
                "alert|access" => new TextRef(TextKeys.FocusNameAccess),
                "alert|flood" => new TextRef(TextKeys.FocusNameFlood),
                _ => null,
            };
        }
    }
}
