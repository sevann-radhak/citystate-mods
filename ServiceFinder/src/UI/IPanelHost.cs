using System.Collections.Generic;
using ServiceFinder.src.Core.Analysis;
using ServiceFinder.src.Core.Coverage;
using ServiceFinder.src.Core.Domain;
using ServiceFinder.src.Core.Localization;
using UnityEngine;

namespace ServiceFinder.src.UI
{
    /// <summary>The proposal of one coverage card: its lines, or only the "no site" line when none is free.</summary>
    public sealed class PlanCard
    {
        public PlanCard(string key, IReadOnlyList<string> lines, SitePlan site, bool hasSite)
        {
            Key = key;
            Lines = lines;
            Site = site;
            HasSite = hasSite;
        }

        /// <summary>The coverage card's key.</summary>
        public string Key { get; }

        public IReadOnlyList<string> Lines { get; }

        public SitePlan Site { get; }

        /// <summary>False when no admissible site exists: the card then shows only the "no site" line.</summary>
        public bool HasSite { get; }
    }

    /// <summary>What the panel needs from the mod. The panel never reaches into the mod directly.</summary>
    public interface IPanelHost
    {
        CityReport Report { get; }

        /// <summary>The one filter of the panel: category, sub-types and status. Counts and lists use it.</summary>
        ViewFilter View { get; }

        /// <summary>The category filter (card highlight). Null for all services.</summary>
        Category? Filter { get; }

        /// <summary>Sub-type chips of the chosen category. Empty when the category has none or no category is chosen.</summary>
        IReadOnlyList<ServiceKind> ChipKinds { get; }

        /// <summary>True when the chip is on (no sub-type filter counts as all chips on).</summary>
        bool IsKindChosen(ServiceKind kind);

        /// <summary>Chip click: toggles one sub-type. The last one off selects all again.</summary>
        void ToggleKind(ServiceKind kind);

        /// <summary>Chip text of a sub-type, in the game's own words.</summary>
        string KindName(ServiceKind kind);

        /// <summary>Chip text: the game's name with the number of the kind's buildings in the city, e.g. "Primary (7)".</summary>
        string KindChip(ServiceKind kind);

        /// <summary>Chip text: the game's name with the number of buildings of the kind in the city, e.g. "Primary (7)".</summary>

        /// <summary>Colour of a sub-type chip and of its building.</summary>
        Color KindColour(ServiceKind kind);

        int SelectedLot { get; }
        ProblemTexts Texts { get; }
        TextFormatter Text { get; }
        CoverageTexts CoverageTexts { get; }
        PlanTexts Plans { get; }

        /// <summary>The proposal open on the map, or null when none is open.</summary>
        PlanCard ActivePlan { get; }

        /// <summary>True when the 400 m rings are shown.</summary>
        bool ShowRings { get; }

        /// <summary>The game icon of a category. Can be null.</summary>
        Sprite IconFor(Category category);

        /// <summary>The game's own picture of a building type (by its native service type id). Null when not found.</summary>
        Sprite BuildingIcon(int nativeType);

        /// <summary>Card click. The same card again clears the filter.</summary>
        void ToggleFilter(Category category);

        /// <summary>Clears the category filter.</summary>
        void ClearFilter();

        /// <summary>Selects a building. With fly = true the camera moves there. The selected row again clears it.</summary>
        void Select(int lotIndex, bool fly);

        /// <summary>Service area of a building. Null when it has no service area.</summary>
        Catchment CatchmentOf(BuildingReport report);

        /// <summary>"Plan": opens or closes the proposal of a coverage card. One at a time.</summary>
        void TogglePlan(ServiceCoverage coverage);

        /// <summary>Shows or hides the 400 m rings.</summary>
        void ToggleRings();

        /// <summary>The panel was closed (by any way): clears the active plan and the selection.</summary>
        void PanelClosed();

        /// <summary>The gear of the panel: the options window (language, icon position, ring strength).</summary>
        void OpenSettings();

        /// <summary>Trend, cost and sort/filter texts.</summary>
        InsightTexts Insight { get; }

        /// <summary>Sort of the Buildings tab.</summary>
        BuildingSort Sort { get; }

        /// <summary>Status filter of the Buildings tab (part of the view).</summary>
        BuildingFilter StatusFilter { get; }

        /// <summary>The game's money text of a value.</summary>
        string Money(float value);

        /// <summary>Sort chip click. Saved with the settings.</summary>
        void SetSort(BuildingSort sort);

        /// <summary>Status chip click. Saved with the settings.</summary>
        void SetStatusFilter(BuildingFilter filter);
    }
}
