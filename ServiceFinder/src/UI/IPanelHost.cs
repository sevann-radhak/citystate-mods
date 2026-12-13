using ServiceFinder.src.Core.Analysis;
using ServiceFinder.src.Core.Domain;
using ServiceFinder.src.Core.Localization;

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

        /// <summary>Card click. The same card again clears the filter.</summary>
        void ToggleFilter(Category category);

        /// <summary>Clears the category filter.</summary>
        void ClearFilter();

        /// <summary>Selects a building. With fly = true the camera moves there.</summary>
        void Select(int lotIndex, bool fly);
    }
}
