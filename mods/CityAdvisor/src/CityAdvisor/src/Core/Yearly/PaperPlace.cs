using System;

namespace CityAdvisor.src.Core.Yearly
{
    /// <summary>Where the newspaper window goes, so the City Advisor panel does not cover its close buttons. Pure: the window reads it.</summary>
    public static class PaperPlace
    {
        /// <summary>The space between the two windows, and between a window and the edge of the screen.</summary>
        public const float Gap = 24f;

        /// <summary>
        /// The centre of the paper, from the left of the screen: the middle, or the middle of the free side when the panel is in the way.
        /// With no room on that side the paper stays at the edge of the screen. All in canvas units; no panel: null edges.
        /// </summary>
        public static float CentreX(float screen, float paper, float? panelLeft, float? panelRight)
        {
            float middle = screen / 2f, half = paper / 2f;
            if (panelLeft is not float left || panelRight is not float right || left >= middle + half + Gap || right <= middle - half - Gap)
            {
                return middle;
            }
            float roomRight = screen - right;
            return left >= roomRight
                ? Math.Max(half + Gap, left / 2f)
                : Math.Min(screen - half - Gap, right + (roomRight / 2f));
        }
    }
}
