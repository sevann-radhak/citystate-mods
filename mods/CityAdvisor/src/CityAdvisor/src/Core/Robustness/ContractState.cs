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

        /// <summary>The game's build rules match the list "why nothing is built" (design 4.9.6). False: the list is hidden.</summary>
        public bool LotCheck { get; init; } = true;

        /// <summary>The investment rule of the taxes is the one of the base game (design 2.3). False: the tax advice shows no jobs or investment.</summary>
        public bool Investment { get; init; } = true;

        /// <summary>The corridor's widening reader (1.7.0 B5.7) matches the game's box query. False: the card keeps the general note of 1.6.0.</summary>
        public bool Widening { get; init; } = true;

        /// <summary>The growth list of a business (1.7.0 C6) matches the game's functions. False: no list for businesses.</summary>
        public bool Growth { get; init; } = true;

        /// <summary>The household story (2.2.0) matches the game's household, traffic and agent members. False: the card has no Story tab.</summary>
        public bool Story { get; init; } = true;

        /// <summary>2.6.0: the game's build matches the "where to zone" reader. False: no "Ver dónde" button. Not in OffKeys: no alarm.</summary>
        public bool ZoneMap { get; init; } = true;

        /// <summary>2.6.0: the game's build matches the park reader. False: the Nature service stays as in 2.5.0. Not in OffKeys: no alarm.</summary>
        public bool ParkScores { get; init; } = true;

        /// <summary>The watched game methods that other mods patch (design 2.2). Empty when none.</summary>
        public IReadOnlyList<PatchHit> Patches { get; init; } = new PatchHit[0];

        /// <summary>Names of the other mods for the settings line (design 2.2). Empty when none.</summary>
        public IReadOnlyList<string> RuleMods => PatchReport.RuleMods(Patches, Wealth, Investment);

        /// <summary>Names of the mods that patch the wealth formula (design 2.2). Shown on the hidden home card. Empty: none named.</summary>
        public IReadOnlyList<string> WealthMods { get; init; } = new string[0];

        public static ContractState Ok { get; } = new ContractState();

        /// <summary>This state with every part that <paramref name="found"/> has off switched off too. A part already off stays off.</summary>
        public ContractState And(ContractState found)
        {
            return this with
            {
                Alerts = Alerts && found.Alerts,
                Pulse = Pulse && found.Pulse,
                Fleet = Fleet && found.Fleet,
                Expenses = Expenses && found.Expenses,
                Crime = Crime && found.Crime,
                Menus = Menus && found.Menus,
                Wealth = Wealth && found.Wealth,
                Classes = Classes && found.Classes,
                LotCheck = LotCheck && found.LotCheck,
                Investment = Investment && found.Investment,
                Widening = Widening && found.Widening,
                Growth = Growth && found.Growth,
                Story = Story && found.Story,
                ZoneMap = ZoneMap && found.ZoneMap,
                ParkScores = ParkScores && found.ParkScores,
            };
        }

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
            if (!LotCheck) { keys.Add("cityadvisor.contract.lotCheck"); }
            if (!Story) { keys.Add(CityAdvisor.src.Core.Localization.TextKeys.ContractStory); }
            return keys;
        }
    }
}
