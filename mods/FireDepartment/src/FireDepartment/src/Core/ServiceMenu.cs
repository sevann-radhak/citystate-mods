using System;
using System.Collections.Generic;
using System.Linq;

namespace FireDepartment.Core
{
    /// <summary>
    /// The rules of the Services menu: our fire button must not share its place with another button, and a player who sees
    /// no fire button gets one short reason when another mod already adds the fire stations.
    /// </summary>
    public static class ServiceMenu
    {
        /// <summary>True when two buttons take the same place: each one covers at least half of the other.</summary>
        /// <param name="ax">Horizontal place of the first button.</param>
        /// <param name="ay">Vertical place of the first button.</param>
        /// <param name="bx">Horizontal place of the second button.</param>
        /// <param name="by">Vertical place of the second button.</param>
        /// <param name="step">Distance from one button to the next one in the row.</param>
        public static bool Overlaps(float ax, float ay, float bx, float by, float step) =>
            Math.Abs(ax - bx) < step / 2f && Math.Abs(ay - by) < step / 2f;

        /// <summary>The horizontal place for our button: the right end of the row, one step after the last button.</summary>
        /// <param name="xs">Horizontal places of the buttons in the row, ours not counted.</param>
        /// <param name="step">Distance from one button to the next one.</param>
        public static float FreePlaceRight(IReadOnlyList<float> xs, float step) => xs.Count == 0 ? 0f : xs.Max() + step;

        /// <summary>
        /// True when the reason of the other source is due: no fire button of ours, and the fire stations come from another mod,
        /// not from the game. Shown once for each game session.
        /// </summary>
        public static bool ReasonDue(bool otherSource, bool hasOwnButton, bool shownThisSession) =>
            otherSource && !hasOwnButton && !shownThisSession;
    }
}
