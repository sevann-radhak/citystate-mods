using ServiceFinder.src.Core.Coverage;
using System;

namespace ServiceFinder.src.Core.Localization
{
    /// <summary>Texts of the coverage cards, built from keys. Pure logic, so the tests cover it.</summary>
    public sealed class CoverageTexts
    {
        private readonly TextFormatter text;
        private readonly Func<CoverageService, string> nameOf;

        /// <param name="text">Formatter with the current language.</param>
        /// <param name="nameOf">The game's name of a service, e.g. "Elementary School".</param>
        public CoverageTexts(TextFormatter text, Func<CoverageService, string> nameOf)
        {
            this.text = text ?? throw new ArgumentNullException(nameof(text));
            this.nameOf = nameOf;
        }

        /// <summary>Card title with the number of lots and the service name, e.g. "5 homes without Elementary School".</summary>
        public string Title(ServiceCoverage coverage)
        {
            string key = coverage.Gap == CoverageGap.Uncovered
                ? coverage.IsResidential ? CoverageKeys.UncoveredHomesTitle : CoverageKeys.UncoveredBusinessesTitle
                : coverage.IsResidential ? CoverageKeys.FarHomesTitle : CoverageKeys.FarBusinessesTitle;
            return text.Get(key, coverage.Lots.Count, ServiceName(coverage.Service));
        }

        public string Cause(ServiceCoverage coverage)
        {
            return text.Get(coverage.Gap == CoverageGap.Uncovered ? CoverageKeys.UncoveredCause : CoverageKeys.FarCause);
        }

        public string Fix(ServiceCoverage coverage)
        {
            return text.Get(coverage.Gap == CoverageGap.Uncovered ? CoverageKeys.UncoveredFix : CoverageKeys.FarFix);
        }

        /// <summary>Marker label of a suggested place, e.g. "Build Elementary School here".</summary>
        public string BuildHere(CoverageService service)
        {
            return text.Get(CoverageKeys.BuildHere, ServiceName(service));
        }

        /// <summary>Button of a suggested place.</summary>
        public string ShowSuggested()
        {
            return text.Get(CoverageKeys.ShowSuggested);
        }

        private string ServiceName(CoverageService service)
        {
            string name = nameOf != null ? nameOf(service) : null;
            return string.IsNullOrEmpty(name) ? service.ToString() : name;
        }
    }
}
