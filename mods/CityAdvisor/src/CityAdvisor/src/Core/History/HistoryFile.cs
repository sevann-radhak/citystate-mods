using System.Collections.Generic;

namespace CityAdvisor.src.Core.History
{
    /// <summary>
    /// The content of history.json. The field names are the names in the file. Written and read by <see cref="HistoryJson"/>: Unity's
    /// JsonUtility leaves out every list of a class that comes from a mod DLL (up to 1.5.0 the file only held its version).
    /// </summary>
    public sealed class HistoryFile
    {
        /// <summary>
        /// 5 (1.6.0 §3.3): adds the follow-ups and the last month. 4 (1.2.1): each lot also has its rounded position, and the network
        /// history is saved. Older files load as they are. A file of a newer version is kept as it is (<see cref="HistoryVault"/>).
        /// </summary>
        public const int CurrentVersion = 5;

        public int version = CurrentVersion;

        /// <summary>Version 5: the game month of the last monthly sample. Null when unknown.</summary>
        public int? lastMonth;

        public List<HistoryLot> lots = new();

        /// <summary>Version 4: the monthly load of each utility network (users = load x 100, capacity = the critical mark x 100).</summary>
        public List<HistoryNetwork> networks = new();

        /// <summary>Version 3: one sample of the city per month (residents and money).</summary>
        public List<CityHistorySample> city = new();

        /// <summary>Version 5 (1.6.0 §3.3): the follow-ups of the "before → after" results.</summary>
        public List<HistoryFollowUp> followUps = new();
    }

    /// <summary>One saved follow-up. The numbers are checked with HistoryValidation.IsValidFollowUp.</summary>
    public sealed class HistoryFollowUp
    {
        public int kind;
        public string key;
        public int startMonth;
        public double before;
        public double beforeAux;
        public double after;
        public int state;
        public int readMonth;      // the game month of the last reading shown (decision 1, 1.6.0)
        public bool dismissed;     // the player closed the card
        public double? starGoal;   // the star's tax goal seen since the change (rule 8). Left out when none
    }

    public sealed class CityHistorySample
    {
        /// <summary>2.1.0: the game month of the sample. Null in a file from before 2.1.0; the file version does not change.</summary>
        public int? month;

        public int population;
        public double tax;
        public double costs;
        public double flow;
        public double balance;
    }

    public sealed class HistoryLot
    {
        public int lot;
        public int category;       // Category as int: a lot index reused by another category starts over
        public bool hasPosition;   // Version 4: x and z are the lot's rounded position. False in older files.
        public int x;
        public int z;
        public List<HistorySample> samples = new();
    }

    public sealed class HistoryNetwork
    {
        public int category;
        public List<HistorySample> samples = new();
    }

    public sealed class HistorySample
    {
        public float users;
        public float capacity;
    }
}
