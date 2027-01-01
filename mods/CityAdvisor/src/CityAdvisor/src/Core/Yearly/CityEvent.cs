namespace CityAdvisor.src.Core.Yearly
{
    /// <summary>What happened in the city. The numbers are saved in history.json: add new kinds at the end.</summary>
    public enum CityEventKind
    {
        /// <summary>A star was won. Value: the stars now.</summary>
        Star = 0,

        /// <summary>The city is this many years old. Value: the years.</summary>
        Anniversary = 1,

        /// <summary>The residents passed a round number for the first time. Value: that number.</summary>
        Residents = 2,

        /// <summary>The first building of its type. Subject: the game's service type.</summary>
        FirstBuilding = 3,

        /// <summary>A new service building. Subject: the game's service type.</summary>
        NewBuilding = 4,

        /// <summary>A service building with more floors. Subject: the game's service type.</summary>
        Expanded = 5,

        /// <summary>A service building is gone. Subject: the game's service type.</summary>
        Removed = 6,

        /// <summary>A new bus line. Subject: its number.</summary>
        NewLine = 7,

        /// <summary>The city paid all its debt.</summary>
        DebtPaid = 8,

        /// <summary>The monthly balance is positive again after three months or more below zero.</summary>
        BackInBlack = 9,

        /// <summary>The city became bankrupt.</summary>
        Bankrupt = 10,

        /// <summary>The best value of all the history of the city. Subject: the YearTopic. Value: the score.</summary>
        Record = 11,

        /// <summary>An event that another mod tells (OutsideEvents). Value: its weight, 1 to 3. Text: its sentence.</summary>
        OtherMod = 12,

        /// <summary>A new ferry line of another mod (OutsideTransit). Subject: its number. Text: its name, or null.</summary>
        NewFerry = 13,

        /// <summary>2.5.1: a new cable car line of another mod (OutsideTransit). Subject: its number. Text: its name, or null. A build of 2.5.0 drops it.</summary>
        NewCableCar = 14,

        /// <summary>2.5.1: a new line of another mod of a kind this version does not know. Subject: its number. Text: its name, or null.</summary>
        NewOtherLine = 15,
    }

    /// <summary>One event of the city, in one game month (World.totalMonths). Numbers only, so the paper follows the language.
    /// 2.7.0: Tag is the kind another mod gives (for example "fire"); Same is the topic it says it repeats (for example "star"), so the paper
    /// does not print the same news twice. Both are null for the news of this mod.
    /// </summary>
    public sealed record CityEvent(int Month, CityEventKind Kind, int Subject = 0, double Value = 0.0, string Text = null, string Tag = null, string Same = null);
}
