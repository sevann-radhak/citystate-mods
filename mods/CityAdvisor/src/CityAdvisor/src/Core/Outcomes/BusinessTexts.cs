using CityAdvisor.src.Core.Localization;

namespace CityAdvisor.src.Core.Outcomes
{
    /// <summary>The text keys of the productivity line of a business (1.7.0 C4, prefix cityadvisor.business.).</summary>
    public static class BusinessKeys
    {
        public const string Prefix = "cityadvisor.business.";

        public const string Productivity = Prefix + "productivity";     // "Productivity: {0} of 100"
        public const string Note = Prefix + "note";                     // It does not stop growth
        public const string Brake = Prefix + "brake";                   // "Main blocker: {0} (−{1} points)"
        public const string GameCause = Prefix + "gameCause";           // The game's panel names another cause: "{0} (−{1} points)"
        public const string NoWorkers = Prefix + "noWorkers";
        public const string Jobs = Prefix + "jobs";
        public const string FixJobs = Prefix + "fix.jobs";
        public const string Education = Prefix + "education";
        public const string FixEducation = Prefix + "fix.education";
        public const string Quality = Prefix + "quality";
        public const string FixQuality = Prefix + "fix.quality";
        public const string Taxes = Prefix + "taxes";
        public const string FixTaxes = Prefix + "fix.taxes";
        public const string Environment = Prefix + "environment";
        public const string FixEnvironment = Prefix + "fix.environment";
        public const string Rent = Prefix + "rent";
        public const string Security = Prefix + "security";
        public const string FixSecurity = Prefix + "fix.security";
        public const string Delivery = Prefix + "delivery";
        public const string FixDelivery = Prefix + "fix.delivery";
        public const string Utilities = Prefix + "utilities";
        public const string FixUtilities = Prefix + "fix.utilities";

        /// <summary>Every key of the productivity line (the Loc files must have them; LocalizationFilesTests checks it).</summary>
        public static readonly string[] All =
        {
            Productivity, Note, Brake, GameCause, NoWorkers, Jobs, FixJobs, Education, FixEducation, Quality, FixQuality, Taxes, FixTaxes,
            Environment, FixEnvironment, Rent, Security, FixSecurity, Delivery, FixDelivery, Utilities, FixUtilities,
        };
    }

    /// <summary>
    /// The productivity block of a business: the number out of 100, and the main brake with its fix. Pure. Lines are joined with new lines.
    /// The brake is left out when the self-check hid it (the number stays).
    /// </summary>
    public static class BusinessTexts
    {
        public static string Block(BusinessFacts facts, TextFormatter text, bool showBrake)
        {
            var lines = new System.Collections.Generic.List<string> { text.Get(BusinessKeys.Productivity, BusinessProductivity.Score(facts)) };
            BusinessLoss? main = showBrake ? BusinessProductivity.MainBrake(facts) : null;   // No brake with 2 points or more: the number only
            if (main != null)
            {
                BusinessBrake brake = main.Value.Brake;
                if (brake == BusinessBrake.NoWorkers)
                {
                    lines.Add(text.Get(BusinessKeys.NoWorkers));
                }
                else
                {
                    int points = (int)System.Math.Round(main.Value.Points, System.MidpointRounding.AwayFromZero);
                    lines.Add(text.Get(BusinessKeys.Brake, text.Get(NameKey(brake)), points));
                    string fix = FixKey(brake);
                    if (fix != null)
                    {
                        lines.Add(text.Get(fix));
                    }
                    BusinessLoss? game = BusinessProductivity.OtherGameCause(facts);
                    if (game != null)
                    {
                        lines.Add(text.Get(BusinessKeys.GameCause, text.Get(NameKey(game.Value.Brake)),
                            (int)System.Math.Round(game.Value.Points, System.MidpointRounding.AwayFromZero)));
                    }
                }
            }
            if (facts.Productivity >= 0)
            {
                lines.Add(text.Get(BusinessKeys.Note));   // It does not stop growth (C4). Below 0 it does: the game asks for 0 or more
            }
            return string.Join("\n", lines);
        }

        /// <summary>The name of each brake in the texts. Null for the brakes that have no name key (none).</summary>
        public static string NameKey(BusinessBrake brake)
        {
            switch (brake)
            {
                case BusinessBrake.Jobs: return BusinessKeys.Jobs;
                case BusinessBrake.Education: return BusinessKeys.Education;
                case BusinessBrake.Quality: return BusinessKeys.Quality;
                case BusinessBrake.Taxes: return BusinessKeys.Taxes;
                case BusinessBrake.Environment: return BusinessKeys.Environment;
                case BusinessBrake.Rent: return BusinessKeys.Rent;
                case BusinessBrake.Security: return BusinessKeys.Security;
                case BusinessBrake.Delivery: return BusinessKeys.Delivery;
                case BusinessBrake.Utilities: return BusinessKeys.Utilities;
                default: return BusinessKeys.Productivity;   // Not used: NoWorkers and None have no name line
            }
        }

        /// <summary>The fix of each brake. Null for rent: the design gives it no fix.</summary>
        public static string FixKey(BusinessBrake brake)
        {
            switch (brake)
            {
                case BusinessBrake.Jobs: return BusinessKeys.FixJobs;
                case BusinessBrake.Education: return BusinessKeys.FixEducation;
                case BusinessBrake.Quality: return BusinessKeys.FixQuality;
                case BusinessBrake.Taxes: return BusinessKeys.FixTaxes;
                case BusinessBrake.Environment: return BusinessKeys.FixEnvironment;
                case BusinessBrake.Security: return BusinessKeys.FixSecurity;
                case BusinessBrake.Delivery: return BusinessKeys.FixDelivery;
                case BusinessBrake.Utilities: return BusinessKeys.FixUtilities;
                default: return null;
            }
        }
    }
}
