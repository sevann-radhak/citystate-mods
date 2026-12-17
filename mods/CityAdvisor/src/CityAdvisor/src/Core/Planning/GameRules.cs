namespace CityAdvisor.src.Core.Planning
{
    /// <summary>Limits of the game's own alerts and of its service assignment. Source: GAME-MECHANICS-services.md.</summary>
    public static class GameRules
    {
        /// <summary>Expenses alert: users + one block below this share of the expected capacity (§6, rule 2).</summary>
        public const float ExpensesShare = 0.25f;

        /// <summary>OverloadWarning alert: users above this multiple of the capacity (§6, rule 6).</summary>
        public const float OverloadWarning = 1.5f;

        /// <summary>Load part of the assignment score: users / capacity times this value (§2).</summary>
        public const float LoadWeight = 1000f;

        /// <summary>A lot changes building only when the new score is below this share of the current one (§2).</summary>
        public const float SwitchBelow = 0.85f;

        /// <summary>The Expenses alert for one building (§6, rule 2), without its "has subscribers" condition.</summary>
        public static bool IsOversized(float users, float blockCapacity, float expectedCapacity)
        {
            return users + blockCapacity < ExpensesShare * expectedCapacity;
        }

        /// <summary>
        /// True when EXPAND would not make the game mark the building as wasted money: its users plus one block still
        /// reach a quarter of the capacity after EXPAND.
        /// </summary>
        public static bool ExpandIsSafe(CityAdvisor.src.Core.Domain.BuildingSnapshot b)
        {
            return !IsOversized(b.Users, b.BlockCapacity, b.ExpandCapacity);
        }

        /// <summary>The OverloadWarning alert for one building (§6, rule 6).</summary>
        public static bool IsOverloaded(float users, float capacity)
        {
            return users > OverloadWarning * capacity;
        }
    }
}
