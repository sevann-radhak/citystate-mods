using System;
using System.Collections.Generic;

namespace CityAdvisor.src.Core.Transit
{
    /// <summary>
    /// The crossing a step starts with, as NodeRule.crossingCost of the node it leaves: 0 a joint of two streets, 1 a junction of three
    /// or more, 2 a junction of three or more with lights.
    /// </summary>
    public enum CrossingKind
    {
        None = 0,
        Junction = 1,
        JunctionLights = 2,
    }

    /// <summary>
    /// 1.6.0 M1: one step of a bus pass, from one lane node to the next: the metres, the speed limit of the road it arrives on, whether
    /// it arrives on a car lane (the game's commute 0), the crossing it leaves from (only when the road changes), and whether the lane
    /// slot changes on the same road. The game counts the crossing or the lane change, never both.
    /// </summary>
    public sealed record PassStep(double Meters, double SpeedLimit, bool CarLane, CrossingKind Crossing, bool LaneChange);

    /// <summary>The game's pathfinder costs in seconds: TrafficManager.junctionSeconds, junctionLightSeconds and laneChangeSeconds.</summary>
    public sealed record PassCosts(double JunctionSeconds, double JunctionLightSeconds, double LaneChangeSeconds)
    {
        /// <summary>The defaults of the game (2, 6 and 2 seconds). The game's own values replace them when read.</summary>
        public static PassCosts Default { get; } = new(2.0, 6.0, 2.0);
    }

    /// <summary>
    /// 1.6.0 M1 core: the time a bus pass takes with the game's bus-line pathfinder (as DetourFinder, mode BusLine: length over
    /// the speed limit, car lanes times 1.25, no congestion), and the cause of a missed bus lane (<see cref="MissedLaneReason"/>).
    /// Pure: nothing here touches the game.
    /// </summary>
    public static class BusLanePass
    {
        /// <summary>The game's factor for a car lane (the bus lane is not multiplied).</summary>
        public const double CarLaneFactor = 1.25;

        /// <summary>
        /// The least saving, in seconds, that makes a route old. A choice of the mod, not a rule of the game: the game adds floats, so two
        /// equal routes can differ by a rounding error.
        /// </summary>
        public const double MinSavingSeconds = 0.5;

        /// <summary>The seconds of a pass: the sum of its steps. Null steps count as nothing. An empty pass is zero.</summary>
        public static double Seconds(IReadOnlyList<PassStep> steps, PassCosts costs)
        {
            costs ??= PassCosts.Default;
            if (steps == null)
            {
                return 0.0;
            }

            double total = 0.0;
            foreach (PassStep step in steps)
            {
                if (step == null)
                {
                    continue;
                }
                total += StepSeconds(step, costs);
            }
            return total;
        }

        /// <summary>
        /// 1.6.0 §1.9.6 item 1: the step from lane node <paramref name="fromNode"/> to <paramref name="toNode"/> (node = road × 20 + slot).
        /// A step between streets pays the crossing of the node it leaves (<paramref name="crossingFrom"/>: NodeRule.crossingCost, 0 none,
        /// 1 junction, 2 junction with lights). A step inside one street pays a lane change when the slot (mod 10) changes. The
        /// speed limit is that of the street the step arrives on, and the car-lane factor depends on the commute of the node it arrives at.
        /// </summary>
        public static PassStep Step(double meters, double limit, byte commuteTo, byte crossingFrom, int fromNode, int toNode)
        {
            bool carLane = commuteTo == 0;
            if (fromNode / 20 == toNode / 20)
            {
                return new PassStep(meters, limit, carLane, CrossingKind.None, fromNode % 10 != toNode % 10);
            }

            CrossingKind crossing = crossingFrom switch
            {
                1 => CrossingKind.Junction,
                2 => CrossingKind.JunctionLights,
                _ => CrossingKind.None,
            };
            return new PassStep(meters, limit, carLane, crossing, false);
        }

        /// <summary>
        /// The seconds of a chain of lane nodes (1.6.0 §1.9.6 item 1). <paramref name="stepOf"/> gives the step between two consecutive nodes,
        /// or null when the game has no link between them: then the chain is not valid and the result is null.
        /// </summary>
        public static double? ChainSeconds(IReadOnlyList<int> nodes, Func<int, int, PassStep> stepOf, PassCosts costs)
        {
            costs ??= PassCosts.Default;
            if (nodes == null || stepOf == null)
            {
                return null;
            }

            double total = 0.0;
            for (int i = 1; i < nodes.Count; i++)
            {
                PassStep step = stepOf(nodes[i - 1], nodes[i]);
                if (step == null)
                {
                    return null;
                }
                total += StepSeconds(step, costs);
            }
            return total;
        }

        /// <summary>
        /// The turn of a street into another one (1.6.0 §1.9.6 item 8): 0 straight or nearly, 2 left, 1 right. Headings in degrees, as
        /// NodeRule.heading: each is the direction from the junction outwards along its street. d = (exit − approach − 180) mod 360:
        /// straight when d is below 45 or from 315 (the game's bounds: exactly 45 is a left turn), left when d is below 180 (the game's TurnRank 3, backwards, turns left or right by
        /// the same rule), right otherwise.
        /// </summary>
        public static int TurnOf(double approachHeading, double exitHeading)
        {
            double d = ((exitHeading - approachHeading - 180.0) % 360.0 + 360.0) % 360.0;
            if (d < 45.0 || d >= 315.0)
            {
                return 0;
            }
            return d < 180.0 ? 2 : 1;
        }

        /// <summary>
        /// The node of a route at an index that may lie before its start or past its end. A bus line is a loop (its first node is also its
        /// last): the index goes round, so the street at the start of the path is judged with the streets around it. On an open path: −1.
        /// </summary>
        public static int NodeAt(IReadOnlyList<int> route, int index)
        {
            if (route == null || route.Count == 0)
            {
                return -1;
            }
            int loop = route.Count - 1;
            if (loop >= 2 && route[0] == route[loop])
            {
                return route[((index % loop) + loop) % loop];
            }
            return index >= 0 && index < route.Count ? route[index] : -1;
        }

        /// <summary>The seconds of one step. A road with no speed limit cannot be driven: the step never ends (infinity), as in the game.</summary>
        public static double StepSeconds(PassStep step, PassCosts costs)
        {
            costs ??= PassCosts.Default;
            if (!(step.SpeedLimit > 0.0))
            {
                return double.PositiveInfinity;
            }
            double seconds = step.Meters / step.SpeedLimit;
            if (step.CarLane)
            {
                seconds *= CarLaneFactor;
            }

            return seconds + step.Crossing switch
            {
                CrossingKind.Junction => costs.JunctionSeconds,
                CrossingKind.JunctionLights => costs.JunctionLightSeconds,
                _ => step.LaneChange ? costs.LaneChangeSeconds : 0.0,
            };
        }

        /// <summary>
        /// The old route rule (design §1.4): a pass through a street with a bus lane is replaced by an alternative that the game's
        /// links already allow when the alternative saves at least <see cref="MinSavingSeconds"/>. Both values in seconds, from the same
        /// first node to the same last node: else the lane change after the street is not counted.
        /// </summary>
        public static bool IsOldRoute(double currentSeconds, double alternativeSeconds) =>
            !double.IsInfinity(currentSeconds) && currentSeconds - alternativeSeconds >= MinSavingSeconds;

        /// <summary>
        /// The cause of a missed bus lane, in the design's order: no link at the exit end (Exit), no link into the bus lane at the entry
        /// end (Entry), a linked alternative that is cheaper (OldRoute), anything else (Other: no card).
        /// </summary>
        public static MissedLaneReason Classify(bool exitLinked, bool entryLinked, bool oldRouteCheaper)
        {
            if (!exitLinked)
            {
                return MissedLaneReason.Exit;
            }
            if (!entryLinked)
            {
                return MissedLaneReason.Entry;
            }
            return oldRouteCheaper ? MissedLaneReason.OldRoute : MissedLaneReason.Other;
        }
    }
}
