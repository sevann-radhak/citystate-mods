using CityAdvisor.src.Core.Fleet;
using System.Collections.Generic;
using CityAdvisor.src.Core.Advising;
using CityAdvisor.src.Core.Analysis;
using CityAdvisor.src.Core.Coverage;
using CityAdvisor.src.Core.Domain;
using CityAdvisor.src.Core.Localization;
using CityAdvisor.src.Core.City;
using CityAdvisor.src.Core.Transit;
using UnityEngine;

namespace CityAdvisor.src.UI
{
    /// <summary>What the panel needs from the mod. The panel never reaches into the mod directly.</summary>
    public interface IPanelHost
    {
        CityReport Report { get; }

        /// <summary>The transit lines of the last scan, every mode.</summary>
        IReadOnlyList<TransitLine> TransitLines { get; }

        /// <summary>The ferry lines of another mod, from the last scan. Empty without that mod: the panel shows nothing about ferries.</summary>
        IReadOnlyList<OutsideLine> Ferries { get; }

        /// <summary>2.7.0 C1: the status rows of another mod (City Challenges), from the last scan. Empty without that mod: no card.</summary>
        IReadOnlyList<CityAdvisor.src.Core.Outside.StatusRow> CityStatus { get; }

        /// <summary>The words of a ferry line.</summary>
        FerryText FerryText { get; }

        /// <summary>2.5.1: the camera goes to a stop of the chosen line. The line stays chosen.</summary>
        void ShowStop(CityAdvisor.src.Core.Transit.MapPoint at);

        /// <summary>1.6.0 §1.9.3: the last scan had bus lines and read the traffic before its first 20 passes. The list says so.</summary>
        bool TrafficSettling { get; }

        /// <summary>1.6.0 §3.2: the "before → after" cards that show now (a line, a service or a tax). Empty when none.</summary>
        IReadOnlyList<CityAdvisor.src.Core.Results.ResultCard> Results { get; }

        /// <summary>1.6.0 §3.2 rule 6: the player closed the card. A tax still waits for its 6-month reading.</summary>
        void DismissResult(CityAdvisor.src.Core.Results.FollowUpKind kind, string key);

        /// <summary>The line drawn thicker on the map. -1 = none.</summary>
        int HighlightLine { get; }

        /// <summary>A legend row click: the camera goes to the line and the line is drawn thicker. Again: back to normal.</summary>
        void FocusLine(int lineId);

        /// <summary>The cards of all the advisors, from the last scan.</summary>
        IReadOnlyList<Advice> Advice { get; }

        /// <summary>The id of the card whose homes are the only layer on the map (focus mode). Null when not in focus.</summary>
        string FocusedCard { get; }

        /// <summary>Leaves the focus mode: the map is as it was before.</summary>
        void ExitFocus();

        /// <summary>True while the map shows the homes of all the city alerts (focus "all").</summary>
        bool FocusIsAll { get; }

        /// <summary>Number of homes drawn in the focus "all".</summary>
        int FocusAllCount { get; }

        /// <summary>2.1.0: the place in Palette.AlertColours of a card in the focus "all". The same on the map, in the legend and in the list.</summary>
        int AlertColour(string cardId);

        /// <summary>1.6.0 §1.4: the focus waits while its line settles after an edit ("Reading the line again"). False otherwise.</summary>
        bool FocusReading { get; }

        /// <summary>1.6.0 §1.4: the notice of a focus that closed (the line is done, or the advice is no longer needed). Null when none.</summary>
        string FocusNotice { get; }

        /// <summary>1.7.0 B6.2: what is in the way of the wider streets of this card. Empty when the card has no such line (or not yet).</summary>
        string WideningLine(string cardId);

        /// <summary>1.7.0 B6.3: the note of the card that goes with that line. Null: the card keeps its own note.</summary>
        string WideningNote(string cardId);

        /// <summary>The homes of all the city alerts, one colour per alert; a second call goes back to the normal map.</summary>
        void FocusAllAlerts();

        /// <summary>What the goal plans of the City mode read, from the last scan. Null before the first scan.</summary>
        CityAdvisor.src.Core.City.CoachInputs CoachInputs { get; }

        /// <summary>1.6.0 §4.3: where to zone for jobs, for the goal plans. Null when not known.</summary>
        CityAdvisor.src.Core.Zoning.ZoneGuide Zone { get; }

        /// <summary>Which parts of the mod match the game (version check). A part that is off is not drawn.</summary>
        CityAdvisor.src.Core.Robustness.ContractState Contract { get; }

        /// <summary>2.6.0 C: the "Where to zone" answer of a class, from the zone reader. Null until it is read.</summary>
        CityAdvisor.src.Core.Zoning.ZoneAnswer ZoneOf(TaxClass c);

        /// <summary>2.6.0 C: the class whose places are open. One at a time. Null: none.</summary>
        TaxClass? OpenZone { get; }

        /// <summary>2.6.0 C: opens or closes the places of a class. Opening another class closes the first.</summary>
        void ToggleZone(TaxClass c);

        /// <summary>CD3i: turns the markers on, as the vehicle follow does, when the panel asks for something that is drawn with them.</summary>
        void ShowMarkers();

        /// <summary>CD3m: the zone read waits for the game (its simulation must run): the block says so.</summary>
        bool ZoneWaitsForGame { get; }

        /// <summary>2.6.0 C: the camera goes to place 1 to 5 of the open class.</summary>
        void GoToZone(int place);

        /// <summary>The short names of the keys the player set: markers (F6 by default) and panel (F9 by default).</summary>
        (string Markers, string Panel) KeyLabels { get; }

        /// <summary>Design 2.4: the service buildings of other mods, from the last scan. Listed only: no level, advice or network sum.</summary>
        IReadOnlyList<OtherModBuilding> OtherModBuildings { get; }

        /// <summary>2.1.0: the private schools of the base game, from the last scan. Listed only: no level, advice or network sum.</summary>
        IReadOnlyList<CityAdvisor.src.Core.Domain.PrivateSchool> PrivateSchools { get; }

        /// <summary>2.1.0: the city's monthly samples (residents and money), oldest first. Charts of the City tab.</summary>
        IReadOnlyList<CityAdvisor.src.Core.City.CitySample> CitySamples { get; }

        /// <summary>2.1.0: the game month of the newest sample; null when none.</summary>
        int? CitySamplesMonth { get; }

        /// <summary>2.5.0: the headline of the new yearly paper, while the player has not read it. Null: no strip.</summary>
        string NewPaperHeadline { get; }

        /// <summary>2.5.0: the option of the yearly paper is on: the City tab has its button.</summary>
        bool PaperOn { get; }

        /// <summary>2.5.0: opens the yearly paper at the newest edition.</summary>
        void OpenPaper();

        /// <summary>A notice for the panel header, e.g. the old mod folder. Null when there is none.</summary>
        string Notice { get; }

        /// <summary>The one filter of the panel: category, sub-types and status. Counts and lists use it.</summary>
        ViewFilter View { get; }

        /// <summary>The chosen categories (marked cards). Empty for all services.</summary>
        IReadOnlyCollection<Category> Filter { get; }

        /// <summary>Sub-type chips of the chosen category. Empty when the category has none, or when not exactly one is chosen.</summary>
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
        AdviceTexts AdviceTexts { get; }
        PlanTexts Plans { get; }

        /// <summary>The advice whose proposal is open on the map, or null when none is open.</summary>
        Advice ActivePlan { get; }

        /// <summary>True when the 400 m rings are shown.</summary>
        bool ShowRings { get; }

        /// <summary>The game icon of a category. Can be null.</summary>
        Sprite IconFor(Category category);

        /// <summary>1.7.1: the icon of one building: a fire station has its own.</summary>
        Sprite IconFor(Category category, ServiceKind kind);

        /// <summary>The game's own picture of a building type (by its native service type id). Null when not found.</summary>
        Sprite BuildingIcon(int nativeType);

        /// <summary>Card click: adds the category to the filter, or takes it out.</summary>
        void ToggleFilter(Category category);

        /// <summary>Clears the category filter, also the one kept for F6.</summary>
        void ClearFilter();

        /// <summary>True when the filter also applies to the map with the panel closed (F6).</summary>
        bool KeepsFilter { get; }

        /// <summary>Keeps the filter for F6, or stops keeping it. Later filter changes are followed.</summary>
        void ToggleKeepFilter();

        /// <summary>True while the map icons are shown (the same state as F6).</summary>
        bool IconsShown { get; }

        /// <summary>The "Map icons" button: the same as F6.</summary>
        void ToggleIcons();

        /// <summary>Id of the problem card the bottom box shows; null when none (SPEC v8.5).</summary>
        string SelectedProblem { get; }

        /// <summary>A click on a problem card: the bottom box shows it. The selected card again clears it.</summary>
        void SelectProblem(string adviceId);

        /// <summary>Selects a building. With fly = true the camera moves there. The selected row again clears it.</summary>
        void Select(int lotIndex, bool fly);

        /// <summary>Service area of a building. Null when it has no service area.</summary>
        Catchment CatchmentOf(BuildingReport report);

        /// <summary>Closes the open proposal, if any (the panel changed what it shows).</summary>
        void ClosePlan();

        /// <summary>
        /// The panel changed what it shows (mode, tab, category, sub-type, status): closes the detail (the selected
        /// building or problem) and the open proposal.
        /// </summary>
        void ClearSelection();

        /// <summary>Shows the places of a card on the map (its category filter) and moves the camera to them.</summary>
        void ShowPlaces(Advice advice);

        /// <summary>The outlook of the three home classes (P2), or null. Null also when Contract.Classes is false.</summary>
        IReadOnlyList<CityAdvisor.src.Core.City.ClassLine> Classes { get; }

        /// <summary>Moves the camera to a home, opens the game's panel on it and shows the home card (also with the option off).</summary>
        void OpenHome(int lotIndex);

        /// <summary>The fleet row of a building ("Vehicles: 5 (3 on the road, 2 parked)"); null when it has no vehicles.</summary>
        string FleetRow(int lotIndex);

        /// <summary>The active vehicles of a building for the list under its row (SPEC v8.8, 6). Null when it has no vehicles.</summary>
        IReadOnlyList<FleetListRow> VehicleList(int lotIndex);

        /// <summary>A row of the vehicle list: the camera goes to the vehicle and its card opens.</summary>
        void OpenVehicle(int agentIndex);

        /// <summary>"Plan": opens or closes the proposal of an advice. One at a time.</summary>
        void TogglePlan(Advice advice);

        /// <summary>Shows or hides the 400 m rings.</summary>
        void ToggleRings();

        /// <summary>The panel was closed (by any way): clears the active plan and the selection.</summary>
        void PanelClosed();

        /// <summary>The gear of the panel: the options window (language, icon position, ring strength).</summary>
        void OpenSettings();

        /// <summary>The moon or sun of the panel: the other theme, saved, as in the options window.</summary>
        void ToggleTheme();

        /// <summary>Trend, cost and sort/filter texts.</summary>
        InsightTexts Insight { get; }

        /// <summary>Sort of the Buildings tab.</summary>
        BuildingSort Sort { get; }

        /// <summary>Status filter of the Buildings tab (part of the view).</summary>
        BuildingFilter StatusFilter { get; }

        /// <summary>The game's money text of a value.</summary>
        string Money(float value);

        /// <summary>The game's money text with cents, e.g. "₼0.50", the format of a rate per lot tile.</summary>
        string MoneyCents(float value);

        /// <summary>A text of the game by its key (its own language). The key itself when the game has none.</summary>
        string GameText(string key);

        /// <summary>Sort chip click. Saved with the settings.</summary>
        void SetSort(BuildingSort sort);

        /// <summary>Status chip click. Saved with the settings.</summary>
        void SetStatusFilter(BuildingFilter filter);

        /// <summary>True while the NEW chip of this id is shown (not clicked yet, and fewer than three city loads since the update).</summary>
        bool IsNewChipVisible(string id);

        /// <summary>The first click on a NEW element: its chip goes away for good.</summary>
        void DismissNewChip(string id);
    }
}
