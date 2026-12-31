using System;
using System.Linq;

namespace CityAdvisor.src.Core.Nature
{
    /// <summary>The text keys of the park list and of the park gap (2.6.0 D). Pure.</summary>
    public static class ParkKeys
    {
        public const string Prefix = "cityadvisor.parks.";

        public const string Tab = Prefix + "tab";                       // "Parks (N)" on the Nature button
        public const string BackProblems = Prefix + "backProblems";     // "Problems (N)" back from the park list
        public const string Title = Prefix + "title";
        public const string Average = Prefix + "average";
        public const string None = Prefix + "none";
        public const string Row = Prefix + "row";                       // "Park N: score S, M m²"
        public const string Gain = Prefix + "gain";                     // "Work: +P"
        public const string Pending = Prefix + "pending";               // The score is not read yet
        public const string Gap = Prefix + "gap";                       // Residents with no park near
        public const string More = Prefix + "more";                     // Parks not shown (CD3g: not drawn any more; the button says it)
        public const string AverageLabel = Prefix + "averageLabel";    // CD3g: "Average score of your parks", next to the big number
        public const string AverageNote = Prefix + "averageNote";      // CD3g: "The score is the game's. Big parks count more."
        public const string GapTitle = Prefix + "gapTitle";             // CD3g: "Where a park is missing"
        public const string Footnote = Prefix + "footnote";             // CD3g: "The points are for today's visits. Visits only go up."
        public const string ListOrder = Prefix + "listOrder";           // CD3g: "From the lowest score to the highest"

        public const string WorkSeats = Prefix + "work.seats";
        public const string WorkLights = Prefix + "work.lights";
        public const string WorkGreenery = Prefix + "work.greenery";
        public const string WorkMonument = Prefix + "work.monument";
        public const string WorkWater = Prefix + "work.water";
        public const string WorkTrees = Prefix + "work.trees";
        public const string WorkEntrances = Prefix + "work.entrances";
        public const string WorkDeadEnds = Prefix + "work.deadEnds";

        /// <summary>Every key of the park list (the Loc files must have them).</summary>
        public static readonly string[] Keys =
        {
            Tab, BackProblems, Title, Average, None, Row, Gain, Pending, Gap, More, AverageLabel, AverageNote, GapTitle, Footnote, ListOrder,
            WorkSeats, WorkLights, WorkGreenery, WorkMonument, WorkWater, WorkTrees, WorkEntrances, WorkDeadEnds,
        };

        /// <summary>The name of one improvement in the list.</summary>
        public static string WorkKey(ParkWork work)
        {
            switch (work)
            {
                case ParkWork.Seats: return WorkSeats;
                case ParkWork.Lights: return WorkLights;
                case ParkWork.Greenery: return WorkGreenery;
                case ParkWork.Monument: return WorkMonument;
                case ParkWork.Water: return WorkWater;
                case ParkWork.Trees: return WorkTrees;
                case ParkWork.Entrances: return WorkEntrances;
                case ParkWork.DeadEnds: return WorkDeadEnds;
                default: throw new ArgumentOutOfRangeException(nameof(work));
            }
        }
    }
}
