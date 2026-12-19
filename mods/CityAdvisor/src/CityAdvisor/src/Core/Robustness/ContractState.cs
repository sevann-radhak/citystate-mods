using System.Collections.Generic;

namespace CityAdvisor.src.Core.Robustness
{
    /// <summary>Which parts of the mod still match the game. All true by default; a false one is switched off.</summary>
    public sealed record ContractState
    {
        public bool Alerts { get; init; } = true;
        public bool Pulse { get; init; } = true;
        public bool Fleet { get; init; } = true;
        public bool Expenses { get; init; } = true;
        public bool Crime { get; init; } = true;
        public bool Menus { get; init; } = true;
        public bool Wealth { get; init; } = true;
        public bool Classes { get; init; } = true;

        public static ContractState Ok { get; } = new ContractState();

        /// <summary>The text keys of the parts that are off.</summary>
        public IReadOnlyList<string> OffKeys()
        {
            var keys = new List<string>();
            if (!Alerts) { keys.Add("cityadvisor.contract.alerts"); }
            if (!Pulse) { keys.Add("cityadvisor.contract.pulse"); }
            if (!Fleet) { keys.Add("cityadvisor.contract.fleet"); }
            if (!Expenses) { keys.Add("cityadvisor.contract.expenses"); }
            if (!Crime) { keys.Add("cityadvisor.contract.crime"); }
            if (!Menus) { keys.Add("cityadvisor.contract.menus"); }
            if (!Wealth) { keys.Add("cityadvisor.contract.wealth"); }
            if (!Classes) { keys.Add("cityadvisor.contract.classes"); }
            return keys;
        }
    }
}
