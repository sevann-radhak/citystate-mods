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

        // 2.5.0: the yearly paper. The file version stays 5, so 2.3.0 still reads the file (it ignores these and leaves them out at its next save).
        /// <summary>What the event watch knows. Null: it has not looked yet.</summary>
        public HistoryWatch watch;

        public List<HistoryEvent> events = new();

        public List<HistoryPaper> papers = new();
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

        /// <summary>2.5.0: the level of each service in the check of the month. Null when there was none.</summary>
        public List<int> levels;
    }

    /// <summary>2.5.0: the notes of the event watch. Buildings: lot, type, floors, x and z, one after the other.</summary>
    public sealed class HistoryWatch
    {
        public int? month;
        public int? mark;
        public bool debt;
        public bool bankrupt;
        public int red;
        public List<int> buildings;
        public List<int> types;
        public List<int> lines;

        /// <summary>The keys of the ferry lines of another mod. Null: no such mod.</summary>
        public List<string> ferries;

        /// <summary>2.5.1: the source of the ferry list (OutsideTransit.Source). Optional: a file without it reads as not known. No version change.</summary>
        public string ferrySource;
    }

    /// <summary>2.5.0: one event of the city.</summary>
    public sealed class HistoryEvent
    {
        public int month;
        public int kind;
        public int subject;
        public double value;
        public string text;

        /// <summary>2.7.0: the kind another mod gives (for example "fire"). Optional: null in a file from before 2.7.0.</summary>
        public string tag;

        /// <summary>2.7.0: the topic another mod says it repeats (for example "star"). Optional.</summary>
        public string same;
    }

    /// <summary>2.7.0: one year figure of another mod. Optional list: a file from before 2.7.0 has none.</summary>
    public sealed class HistoryOther
    {
        public string id;
        public string name;
        public double value;
        public string unit;
        public bool good;
    }

    /// <summary>2.5.0: one edition of the yearly paper. Values: topic, start and end, one after the other.</summary>
    public sealed class HistoryPaper
    {
        public int year;
        public bool read;
        public bool bankrupt;
        public List<double?> values = new();
        public List<double?> residents = new();
        public double? cashStart;
        public double? cashEnd;
        public double? flow;
        public int flowMonths;
        public int redMonths;
        public int checks;
        public List<int> problems = new();
        public List<int> critical = new();
        public List<HistoryEvent> events = new();

        /// <summary>2.7.0: the year figures of other mods. Optional.</summary>
        public List<HistoryOther> other = new();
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
