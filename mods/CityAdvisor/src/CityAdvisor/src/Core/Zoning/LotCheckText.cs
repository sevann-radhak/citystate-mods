using System.Collections.Generic;
using CityAdvisor.src.Core.Domain;
using CityAdvisor.src.Core.Localization;

namespace CityAdvisor.src.Core.Zoning
{
    /// <summary>One line of the list, as the card shows it.</summary>
    public sealed class LotListLine
    {
        public string Text;
        public bool Met;
        public bool Gray;           // After the first line not met: its text is muted and it has no action. Its mark still says if it is met
        public bool Unknown;        // A gray line whose answer depends on the lines before it: a gray mark
    }

    /// <summary>The whole list of a lot, as the card shows it. Advice is the action of the first line not met, or the "ready" text.</summary>
    public sealed class LotListView
    {
        public string Title;
        public IReadOnlyList<LotListLine> Lines;
        public string Advice;       // Null: the first line not met has no action of its own (the brake of the card)
        public string Note;         // Null: no note
        public string Productivity; // 1.7.0 C3: a built business: the productivity block under the list. Null: none
        public IReadOnlyList<string> Event; // 1.8.0: what happened on the lot (another mod's fire). Null: none
    }

    /// <summary>Turns a <see cref="LotCheckResult"/> into the lines and the action of the card (design 4.2, 4.4, 4.9.4, 4.9.5). Pure.</summary>
    public static class LotCheckText
    {
        /// <summary>1.7.2: passes in a row that the lot was missing from the game's queue, before the text says a mod may hold it.</summary>
        public const int HeldPasses = 2;

        /// <summary>Null when the lot has no list. The note is only the one of a business at its tallest height (1.7.0 C4).</summary>
        public static LotListView Build(LotCheckResult result, TextFormatter text)
        {
            return Build(result, text, 0, null);
        }

        /// <summary>
        /// 1.7.2: as <see cref="Build(LotCheckResult, TextFormatter)"/>. When every line is met but the lot was missing from the game's queue
        /// for <see cref="HeldPasses"/> passes in a row, the advice names the mods that may hold it (none named: the unnamed text).
        /// </summary>
        /// <param name="missedPasses">Passes in a row that the lot was missing from the queue (0 when it is not known).</param>
        /// <param name="mods">The names of the mods that patch the game's queue. Empty when none is named.</param>
        public static LotListView Build(LotCheckResult result, TextFormatter text, int missedPasses, IReadOnlyList<string> mods)
        {
            if (result != null && result.MaxHeight)
            {
                // 1.7.0 C2: a business at the tallest height of its sector has no list. The card says why.
                return new LotListView { Title = text.Get(LotCheckKeys.TitleGrow), Lines = new List<LotListLine>(), Advice = null, Note = text.Get(LotCheckKeys.MaxHeight) };
            }
            if (result == null || !result.HasList)
            {
                return null;
            }

            List<LotListLine> lines = new();
            int first = result.FirstFailing;
            string advice = null;
            for (int i = 0; i < result.Rows.Count; i++)
            {
                LotCheckRow row = result.Rows[i];
                lines.Add(new LotListLine { Text = LineText(row, result.Empty, text), Met = row.Met, Gray = first >= 0 && i > first,
                    Unknown = first >= 0 && i > first && row.Step == LotCheckStep.HalfKept });
                if (i == first)
                {
                    advice = ActionText(row, result.Empty, text);
                }
            }

            return new LotListView
            {
                Title = text.Get(result.Empty ? LotCheckKeys.TitleEmpty : result.Growth ? LotCheckKeys.TitleGrow : LotCheckKeys.TitleUp),
                Lines = lines,
                Advice = first < 0 ? ReadyText(missedPasses, mods, text) : advice,
                Note = null,
            };
        }

        /// <summary>The text of a list with every line met: "ready", or (1.7.2) the lot held out of the queue by a mod.</summary>
        private static string ReadyText(int missedPasses, IReadOnlyList<string> mods, TextFormatter text)
        {
            if (missedPasses < HeldPasses)
            {
                return text.Get(LotCheckKeys.Ok);
            }
            return mods != null && mods.Count > 0
                ? text.Get(LotCheckKeys.Held, string.Join(", ", mods))
                : text.Get(LotCheckKeys.HeldUnnamed);
        }

        /// <summary>The name of a class in the texts; the code itself when the game's name is unknown.</summary>
        public static string ClassName(string estate, TextFormatter text)
        {
            string key = LotCheckKeys.ClassName(estate);
            return key == null ? estate ?? string.Empty : text.Get(key);
        }

        /// <summary>The text of the line, with the numbers it shows.</summary>
        public static string LineText(LotCheckRow row, bool empty, TextFormatter text)
        {
            switch (row.Step)
            {
                case LotCheckStep.Access:
                    return text.Get(LotCheckKeys.Access);
                case LotCheckStep.Utilities:
                    return text.Get(LotCheckKeys.Utilities);
                case LotCheckStep.Wait:
                    return row.Met ? text.Get(LotCheckKeys.WaitOk) : text.Get(LotCheckKeys.Wait, (int)(row.Needed - row.Now));
                case LotCheckStep.ZoneFloors:
                    return text.Get(LotCheckKeys.ZoneFloors, (int)row.Now, (int)row.Needed);
                case LotCheckStep.Wealth:
                    return text.Get(LotCheckKeys.Wealth, Rounding.Whole((float)row.Now), Rounding.Whole((float)row.Needed));
                case LotCheckStep.ClassAllowed:
                    return empty ? text.Get(LotCheckKeys.AllowedAny) : text.Get(LotCheckKeys.Allowed, ClassName(row.Estate, text));
                case LotCheckStep.Demand:
                    return text.Get(LotCheckKeys.Demand, ClassName(row.Estate, text), Rounding.Whole((float)row.Now), Rounding.Whole((float)row.Needed));
                case LotCheckStep.LandMin:
                    return row.ZoneTooLow
                        ? text.Get(LotCheckKeys.LandZone)
                        : text.Get(LotCheckKeys.LandMin, Rounding.Whole((float)row.Now), Rounding.Whole((float)row.Needed));
                case LotCheckStep.LandFit:
                    return text.Get(LotCheckKeys.LandFit, ClassName(row.Estate, text), row.Fit);
                case LotCheckStep.HalfKept:
                    return text.Get(LotCheckKeys.Half);
                default:
                    return string.Empty;
            }
        }

        /// <summary>The action of the first line not met. Null when it has none of its own.</summary>
        public static string ActionText(LotCheckRow row, bool empty, TextFormatter text)
        {
            switch (row.Step)
            {
                case LotCheckStep.Access:
                    return text.Get((row.Missing & LotMissing.Road) != 0 ? LotCheckKeys.FixRoad : LotCheckKeys.FixFlood);
                case LotCheckStep.Utilities:
                    return text.Get(LotCheckKeys.FixUtilities, UtilityNames(row.Missing, text));
                case LotCheckStep.Wait:
                    return text.Get(LotCheckKeys.FixWait);
                case LotCheckStep.ZoneFloors:
                    return text.Get(LotCheckKeys.FixFloors);
                case LotCheckStep.Wealth:
                    return null;   // The brake of the card says it
                case LotCheckStep.ClassAllowed:
                    return empty ? text.Get(LotCheckKeys.FixAllowAny) : text.Get(LotCheckKeys.FixAllow, ClassName(row.Estate, text));
                case LotCheckStep.Demand:
                    if (row.TooLarge)
                    {
                        return text.Get(LotCheckKeys.FixSmaller);
                    }
                    return text.Get(empty ? LotCheckKeys.FixDemand : LotCheckKeys.FixDemandWait, ClassName(row.Estate, text));
                case LotCheckStep.LandMin:
                    if (row.ZoneTooLow)
                    {
                        return text.Get(LotCheckKeys.FixFloors);
                    }
                    return text.Get(empty ? LotCheckKeys.FixLand : LotCheckKeys.FixLandHome);
                case LotCheckStep.LandFit:
                    if (row.Growth && row.FitSide > 0)
                    {
                        return row.ZoneCanRise ? text.Get(LotCheckKeys.FixFloors) : null;   // A built business never changes class
                    }
                    if (empty)
                    {
                        return text.Get(row.FitSide > 0 ? LotCheckKeys.FixLandDear : LotCheckKeys.FixLandCheap, ClassName(row.Estate, text));
                    }
                    return row.FitSide > 0
                        ? text.Get(LotCheckKeys.FixLandDear, ClassName(row.Estate, text))
                        : text.Get(LotCheckKeys.FixLandHome);
                case LotCheckStep.HalfKept:
                    switch (row.HalfLimit)
                    {
                        case HalfLimit.Demand: return text.Get(LotCheckKeys.FixDemandWait, ClassName(row.Estate, text));
                        case HalfLimit.Zone: return text.Get(LotCheckKeys.FixFloors);
                        case HalfLimit.Land: return text.Get(LotCheckKeys.FixLandHome);
                        default: return null;
                    }
                default:
                    return null;
            }
        }

        /// <summary>"Energy", "water" or both, in the words of the card's categories.</summary>
        public static string UtilityNames(LotMissing missing, TextFormatter text)
        {
            List<string> names = new();
            if ((missing & LotMissing.Power) != 0)
            {
                names.Add(text.Get(LotCheckKeys.Energy));
            }
            if ((missing & LotMissing.Water) != 0)
            {
                names.Add(text.Get(LotCheckKeys.Water));
            }
            return string.Join(", ", names);
        }
    }
}
