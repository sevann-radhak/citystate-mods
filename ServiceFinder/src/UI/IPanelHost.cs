using ServiceFinder.src.Core.Analysis;
using ServiceFinder.src.Core.Coverage;
using ServiceFinder.src.Core.Domain;
using ServiceFinder.src.Core.Localization;
using UnityEngine;

namespace ServiceFinder.src.UI
{
    /// <summary>What the panel needs from the mod. The panel never reaches into the mod directly.</summary>
    public interface IPanelHost
    {
        CityReport Report { get; }
        Category? Filter { get; }
        int SelectedLot { get; }
        ProblemTexts Texts { get; }
        TextFormatter Text { get; }
        CoverageTexts CoverageTexts { get; }

        /// <summary>Key of the coverage card whose lots are drawn on the map. Null when none.</summary>
        string ActiveGapKey { get; }

        /// <summary>True when the 400 m rings are shown.</summary>
        bool ShowRings { get; }

        /// <summary>The game icon of a category. Can be null.</summary>
        Sprite IconFor(Category category);

        /// <summary>Card click. The same card again clears the filter.</summary>
        void ToggleFilter(Category category);

        /// <summary>Clears the category filter.</summary>
        void ClearFilter();

        /// <summary>Selects a building. With fly = true the camera moves there. The selected row again clears it.</summary>
        void Select(int lotIndex, bool fly);

        /// <summary>Service area of a building. Null when it has no service area.</summary>
        Catchment CatchmentOf(BuildingReport report);

        /// <summary>Shows the lots of a coverage card on the map, or hides them when it is the active one.</summary>
        void ToggleGap(ServiceCoverage coverage);

        /// <summary>Shows or hides the 400 m rings.</summary>
        void ToggleRings();

        /// <summary>The panel was closed (by any way): clears the active card and the selection.</summary>
        void PanelClosed();

        /// <summary>Trend, cost and sort/filter texts.</summary>
        InsightTexts Insight { get; }

        /// <summary>Sort of the Buildings tab.</summary>
        BuildingSort Sort { get; }

        /// <summary>Filter of the Buildings tab.</summary>
        BuildingFilter StatusFilter { get; }

        /// <summary>The game's money text of a value.</summary>
        string Money(float value);

        /// <summary>Sort chip click. Saved with the settings.</summary>
        void SetSort(BuildingSort sort);

        /// <summary>Filter chip click. Saved with the settings.</summary>
        void SetStatusFilter(BuildingFilter filter);

        /// <summary>Suggested place of a coverage card. False when there is none.</summary>
        bool TryGetSuggestion(ServiceCoverage coverage, out SuggestedSite site);

        /// <summary>Shows the card's lots and the suggested place on the map, and moves the camera there.</summary>
        void ShowSuggestedPlace(ServiceCoverage coverage);
    }
}
