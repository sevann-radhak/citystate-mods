using System.Collections.Generic;

namespace CityAdvisor.src.Core.Transit
{
    /// <summary>Localisation keys of the bus line advice (1.2.1, phase A). Placeholders are in the comments.</summary>
    public static class BusAdviceKeys
    {
        private const string P = "cityadvisor.busadvice.";

        // A1 jammed streets. {0} streets, {1} the list of streets, {2} speed of the worst one in %
        public const string JamTitle = P + "jam.title";
        public const string JamCause = P + "jam.cause";
        public const string JamFix = P + "jam.fix";

        // One street of the list. {0} speed in %, {1} length m, {2} car lanes
        public const string JamItemOneWay = P + "jam.itemOneWay";
        public const string JamItemTwoWay = P + "jam.itemTwoWay";

        // End of a street of the list when a line runs there. {0} line number
        public const string JamItemLine = P + "jam.itemLine";

        // A2 few riders per bus. {0} line, {1} buses, {2} km, {3} riders, {4} money per rider, {5} metres per bus
        public const string RidersTitle = P + "riders.title";
        public const string RidersCause = P + "riders.cause";
        public const string RidersFix = P + "riders.fix";

        // Note shared by cards where a rider needs a stop at home and at work. No placeholders.
        public const string BothEnds = P + "bothEnds";

        /// <summary>1.4.1 B5: first step of the coverage card when the city has no bus depot.</summary>
        public const string DepotFirst = P + "depotFirst";

        // A2 slow line. {0} line, {1} speed in % of free speed, {2} speed in % of the worst street (note only)
        public const string SlowTitle = P + "slow.title";
        public const string SlowCause = P + "slow.cause";
        public const string SlowNote = P + "slow.note";

        /// <summary>1.5.0 P3: {3} the street's length (m), {4} its car lanes, {5} the share of the line's time it loses (%).</summary>
        public const string SlowLossNote = P + "slow.lossNote";
        public const string SlowFix = P + "slow.fix";
        public const string SlowFixMarked = P + "slow.fixMarked";   // 2.7.0 CA-4: no corridor card for this line; its streets are marked
        public const string SlowFixMove = P + "slow.fixMove";   // 2.7.0 CA-4: no corridor card and no marked street

        // 1.6.0 §1.9.4. The slow card's note and fix when the marked streets have no bus lane, or already have one (the lanes are the problem).
        public const string SlowLossNoteNoLane = P + "slow.lossNoteNoLane";
        public const string SlowFixHasLane = P + "slow.fixHasLane";

        // 1.6.0 §1.9.2 rule 1: a line with old traffic on bus-lane edges. {0} line, {1} seconds of old traffic, {2} live speed %, {3} game speed %.
        public const string FrozenTitle = P + "frozen.title";
        public const string FrozenCause = P + "frozen.cause";
        public const string FrozenNote = P + "frozen.note";
        public const string FrozenFix = P + "frozen.fix";

        // 1.5.0 P4 bus lane corridor (Transport, after the slow lines). {0} streets, {1} metres, {2} streets shared by several lines, {3} the lines (numbered steps)
        public const string CorridorTitle = P + "corridor.title";
        public const string CorridorCause = P + "corridor.cause";

        // One line of the list. {0} line, {1} speed now in %, {2} speed with the bus lanes in %
        public const string CorridorItem = P + "corridor.item";

        // The note of the card. No placeholders
        public const string CorridorNote = P + "corridor.note";
        public const string CorridorNoteShort = P + "corridor.noteShort";   // 1.7.0 B6.3: when the card says what is in the way

        // 1.7.0 B3: the line under the card's fix when a bus-lane street would widen. {0} services (3 at most), {1} more, {2} others
        public const string WidenServices = P + "widen.services";
        public const string WidenMore = P + "widen.more";
        public const string WidenOthers = P + "widen.others";
        public const string WidenNone = P + "widen.none";
        public const string WidenSameWidth = P + "widen.sameWidth";
        public const string WidenUnknown = P + "widen.unknown";
        public const string WidenTip = P + "widen.tip";

        // The fix of the card. No placeholders
        public const string CorridorFix = P + "corridor.fix";

        // 1.5.0: a line drives in the car lanes of a street with a bus lane. {0} line, {1} metres, {2} seconds lost per trip
        public const string MissedTitle = P + "missedLane.title";
        public const string MissedCauseExit = P + "missedLane.causeExit";
        public const string MissedCauseEntry = P + "missedLane.causeEntry";

        /// <summary>1.6.0: the links allow the bus lane, but the game's route is still the old one. {0} line, {2} seconds lost per trip.</summary>
        public const string MissedCauseOldRoute = P + "missedLane.causeOldRoute";
        public const string MissedFixExit = P + "missedLane.fixExit";
        public const string MissedFixEntry = P + "missedLane.fixEntry";
        public const string MissedFixOldRoute = P + "missedLane.fixOldRoute";

        /// <summary>2.3.0: the game does not let the player edit the lanes of this junction. {0} line.</summary>
        public const string MissedFixLocked = P + "missedLane.fixLocked";

        /// <summary>1.6.0: the links made by hand are kept only until a street changes. No placeholders.</summary>
        public const string MissedNote = P + "missedLane.note";

        /// <summary>1.6.0: other junctions with this problem. {4} their number.</summary>
        public const string MissedMore = P + "missedLane.more";

        /// <summary>1.6.0 §1.9.6 item 8: a street the line turns left out of. {0} line, {3} the game's lane tool.</summary>
        public const string MissedLeftTurn = P + "missedLane.leftTurn";

        /// <summary>1.6.0 §1.4: the focus closes because the line now uses the bus lane. {0} line.</summary>
        public const string MissedDone = P + "missedLane.done";

        /// <summary>1.5.0 P5: the detour card of a slow line (one per line): title, cause, note and fix.</summary>
        public const string DetourTitle = P + "detour.title";
        /// <summary>2.3.0 §6.3: the title when the two stops have no number (their streets do not give a clear pair).</summary>
        public const string DetourTitleNoStops = P + "detour.titleNoStops";
        public const string DetourCause = P + "detour.cause";
        public const string DetourNote = P + "detour.note";
        public const string DetourFix = P + "detour.fix";

        // A3 homes with no stop. {0} reach m, {1} residents here, {2} jobs here, {3} share of all residents in %, {4} all residents with no stop
        public const string CoverageTitle = P + "coverage.title";
        public const string CoverageCause = P + "coverage.cause";

        // The same with "in all" ({4} residents, {3} %) when the local group is not all of them. {5}: the stop block, or empty
        public const string CoverageCauseTotal = P + "coverage.causeTotal";

        // The same two without the jobs ("{1} residents here have none"): used when no job is in the group
        public const string CoverageCauseNoJobs = P + "coverage.causeNoJobs";
        public const string CoverageCauseTotalNoJobs = P + "coverage.causeTotalNoJobs";

        // The block of proposals. {0} the list, one proposal a line
        public const string CoverageStops = P + "coverage.stops";

        // One proposal of the block, a line each. {0} number (the number of the pins), {1} line, {2} metres of new route of an extension (km to the job
        // area for a new line), {3} residents reached, {4} stops of the proposal, {5} job pin label, {6} jobs the line reaches,
        // {7} the note of the line (PlanLineJobs or PlanLineFewJobs, or empty), {8} km to the job area
        public const string PlanAdd = P + "coverage.planAdd";
        public const string PlanAddMany = P + "coverage.planAddMany";
        public const string PlanExtend = P + "coverage.planExtend";
        public const string PlanExtendMany = P + "coverage.planExtendMany";
        public const string PlanNew = P + "coverage.planNew";
        public const string PlanNewMany = P + "coverage.planNewMany";
        public const string PlanNewNoJobs = P + "coverage.planNewNoJobs";

        // The notes after a proposal on an existing line (same placeholders)
        public const string PlanLineJobs = P + "coverage.planLineJobs";
        public const string PlanLineFewJobs = P + "coverage.planLineFewJobs";
        public const string CoverageFix = P + "coverage.fix";

        // The fix when there is no suggested stop: add a stop to a line that passes near, or a new line
        public const string CoverageFixNoStops = P + "coverage.fixNoStops";

        // A3 stop almost unused. {0} line, {1} reach m, {2} residents, {3} jobs, {4} monthly cost of a stop
        public const string EmptyStopTitle = P + "emptyStop.title";
        public const string EmptyStopCause = P + "emptyStop.cause";
        public const string EmptyStopFix = P + "emptyStop.fix";

        // A4 stops too close. {0} line, {1} pairs, {2} limit m, {3} nearest gap m, {4} monthly cost of a stop
        public const string CloseTitle = P + "close.title";
        public const string CloseCause = P + "close.cause";
        public const string CloseCauseOne = P + "close.causeOne";
        public const string CloseFix = P + "close.fix";

        // A4 stops too far apart. {0} line, {1} gaps, {2} limit m, {3} residents at the worst gap, {4} jobs there, {5} reach m
        public const string FarTitle = P + "far.title";
        public const string FarCause = P + "far.cause";
        public const string FarFix = P + "far.fix";

        // A4 one-way stops. {0} line, {1} stops, {2} reach m
        public const string OneWayTitle = P + "oneWay.title";
        public const string OneWayCause = P + "oneWay.cause";
        public const string OneWayFix = P + "oneWay.fix";
        /// <summary>2.3.0 §5: a short line after the fix of a one-way or an extension card: the game adds a stop only on the line's streets.</summary>
        public const string StopHint = P + "stopHint";

        /// <summary>Every key, for the language files and the key test.</summary>
        public static IEnumerable<string> Keys => new[]
        {
            JamTitle, JamCause, JamFix, JamItemOneWay, JamItemTwoWay, JamItemLine,
            RidersTitle, RidersCause, RidersFix, BothEnds, DepotFirst,
            SlowTitle, SlowCause, SlowNote, SlowLossNote, SlowFix, SlowFixMarked, SlowFixMove, SlowLossNoteNoLane, SlowFixHasLane,
            FrozenTitle, FrozenCause, FrozenNote, FrozenFix,
            CorridorTitle, CorridorCause, CorridorItem, CorridorNote, CorridorNoteShort, CorridorFix,
            WidenServices, WidenMore, WidenOthers, WidenNone, WidenSameWidth, WidenUnknown, WidenTip,
            MissedTitle, MissedCauseExit, MissedCauseEntry, MissedCauseOldRoute, MissedFixExit, MissedFixEntry, MissedFixOldRoute, MissedFixLocked,
            MissedNote, MissedMore, MissedLeftTurn, MissedDone,
            DetourTitle, DetourTitleNoStops, DetourCause, DetourNote, DetourFix,

            CoverageTitle, CoverageCause, CoverageCauseTotal, CoverageCauseNoJobs, CoverageCauseTotalNoJobs, CoverageStops, PlanAdd, PlanAddMany, PlanExtend, PlanExtendMany, PlanNew, PlanNewMany, PlanNewNoJobs, PlanLineJobs, PlanLineFewJobs,
            CoverageFix, CoverageFixNoStops,
            EmptyStopTitle, EmptyStopCause, EmptyStopFix,
            CloseTitle, CloseCause, CloseCauseOne, CloseFix,
            FarTitle, FarCause, FarFix,
            OneWayTitle, OneWayCause, OneWayFix, StopHint,
        };
    }
}
