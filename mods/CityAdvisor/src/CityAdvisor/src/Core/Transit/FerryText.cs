using CityAdvisor.src.Core.Advising;
using CityAdvisor.src.Core.Localization;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace CityAdvisor.src.Core.Transit
{
    /// <summary>The text keys of the ferry lines.</summary>
    public static class FerryKeys
    {
        private const string P = "cityadvisor.ferry.";
        public const string Title = P + "title";
        public const string Line = P + "line";
        public const string Riders = P + "riders";
        public const string Boats = P + "boats";
        public const string Piers = P + "piers";
        public const string Places = P + "places";
        public const string Length = P + "length";
        public const string Cost = P + "cost";
        public const string Free = P + "free";
        public const string Paused = P + "state.paused";
        public const string NoRoute = P + "state.noRoute";
        public const string Pier = P + "pier";
        public const string Help = P + "help";
        public const string LayerLines = P + "layer.lines";
        public const string LayerPiers = P + "layer.piers";
        public const string NoRouteTitle = P + "noRoute.title";
        public const string NoRouteCause = P + "noRoute.cause";
        public const string NoRouteFix = P + "noRoute.fix";
        public const string NoStreetTitle = P + "noStreet.title";
        public const string NoStreetCause = P + "noStreet.cause";
        public const string NoStreetFix = P + "noStreet.fix";
        public const string NoRidersTitle = P + "noRiders.title";
        public const string NoRidersCause = P + "noRiders.cause";
        public const string NoRidersFix = P + "noRiders.fix";
        public const string Interval = P + "interval";
        public const string WaitingNow = P + "waitingNow";
        public const string OnBoard = P + "onBoard";
        public const string Closing = P + "state.closing";
        public const string PierClosed = P + "pierClosed";

        /// <summary>The sentence of the home story (StoryKeys.TripBus for a ferry).</summary>
        public const string Story = P + "story";

        /// <summary>2.5.1: a pier that no street reaches, in a row of a list.</summary>
        public const string NoStreetShort = P + "noStreetShort";

        /// <summary>2.5.1: the home story when the city has both ferries and cable cars.</summary>
        public const string StoryEither = P + "storyEither";

        /// <summary>Every key, for the language files.</summary>
        public static IEnumerable<string> Keys => typeof(FerryKeys).GetFields(BindingFlags.Public | BindingFlags.Static).Select(f => (string)f.GetValue(null));
    }

    /// <summary>2.5.1: the text keys of the cable car lines (City Transit kind "cablecar").</summary>
    public static class CableKeys
    {
        private const string P = "cityadvisor.cable.";
        public const string Title = P + "title";
        public const string Line = P + "line";
        public const string Cabins = P + "cabins";
        public const string Stations = P + "stations";
        public const string Interval = P + "interval";
        public const string Station = P + "station";
        public const string StationClosed = P + "stationClosed";
        public const string LayerLines = P + "layer.lines";
        public const string LayerStations = P + "layer.stations";
        public const string StateNoRoute = P + "state.noRoute";
        public const string NoRouteTitle = P + "noRoute.title";
        public const string NoRouteCause = P + "noRoute.cause";
        public const string NoRouteFix = P + "noRoute.fix";
        public const string NoStreetTitle = P + "noStreet.title";
        public const string NoStreetCause = P + "noStreet.cause";
        public const string NoStreetFix = P + "noStreet.fix";
        public const string NoRidersFix = P + "noRiders.fix";
        public const string Story = P + "story";
        public const string Help = P + "help";

        /// <summary>Every key, for the language files.</summary>
        public static IEnumerable<string> Keys => typeof(CableKeys).GetFields(BindingFlags.Public | BindingFlags.Static).Select(f => (string)f.GetValue(null));
    }

    /// <summary>2.5.1: the text keys of a line of another mod of a kind this version does not know. Neutral words, no advice.</summary>
    public static class OtherLineKeys
    {
        private const string P = "cityadvisor.otherLine.";
        public const string Title = P + "title";
        public const string Line = P + "line";
        public const string Vehicles = P + "vehicles";
        public const string Stops = P + "stops";
        public const string Interval = P + "interval";
        public const string Stop = P + "stop";
        public const string StopClosed = P + "stopClosed";
        public const string LayerLines = P + "layer.lines";
        public const string LayerStops = P + "layer.stops";
        public const string Story = P + "story";
        public const string Help = P + "help";

        /// <summary>Every key, for the language files.</summary>
        public static IEnumerable<string> Keys => typeof(OtherLineKeys).GetFields(BindingFlags.Public | BindingFlags.Static).Select(f => (string)f.GetValue(null));
    }

    /// <summary>2.5.1: the words that differ by line kind. Everything else in a line text is the same for all kinds.</summary>
    public sealed record LineWords(string Title, string Line, string Vehicles, string Stops, string Interval, string Stop, string StopClosed,
        string Help, string LayerLines, string LayerStops, string NoRoute, string NoRouteTitle, string NoRouteCause, string NoRouteFix,
        string NoStreetTitle, string NoStreetCause, string NoStreetFix, string NoRidersFix);

    /// <summary>The words of a ferry, cable car or other line in the panel and on the map. A number that the mod does not give is left out.</summary>
    public sealed class FerryText
    {
        private readonly TextFormatter text;
        private readonly Func<double, string> money;

        public FerryText(TextFormatter text, Func<double, string> money)
        {
            this.text = text;
            this.money = money;
        }

        /// <summary>2.5.1: the one switch on the line kind. Ferries keep the 2.5.0 words; other lines get neutral words.</summary>
        public static LineWords WordsOf(TransitMode mode)
        {
            switch (mode)
            {
                case TransitMode.CableCar:
                    return new LineWords(CableKeys.Title, CableKeys.Line, CableKeys.Cabins, CableKeys.Stations, CableKeys.Interval,
                        CableKeys.Station, CableKeys.StationClosed, CableKeys.Help, CableKeys.LayerLines, CableKeys.LayerStations,
                        CableKeys.StateNoRoute, CableKeys.NoRouteTitle, CableKeys.NoRouteCause, CableKeys.NoRouteFix,
                        CableKeys.NoStreetTitle, CableKeys.NoStreetCause, CableKeys.NoStreetFix, CableKeys.NoRidersFix);
                case TransitMode.OtherLine:
                    // No advice is given for these lines, so the warning words are not shown: they are the neutral cable ones.
                    return new LineWords(OtherLineKeys.Title, OtherLineKeys.Line, OtherLineKeys.Vehicles, OtherLineKeys.Stops, OtherLineKeys.Interval,
                        OtherLineKeys.Stop, OtherLineKeys.StopClosed, OtherLineKeys.Help, OtherLineKeys.LayerLines, OtherLineKeys.LayerStops,
                        CableKeys.StateNoRoute, CableKeys.NoRouteTitle, CableKeys.NoRouteCause, CableKeys.NoRouteFix,
                        CableKeys.NoStreetTitle, CableKeys.NoStreetCause, CableKeys.NoStreetFix, CableKeys.NoRidersFix);
                default:
                    return new LineWords(FerryKeys.Title, FerryKeys.Line, FerryKeys.Boats, FerryKeys.Piers, FerryKeys.Interval,
                        FerryKeys.Pier, FerryKeys.PierClosed, FerryKeys.Help, FerryKeys.LayerLines, FerryKeys.LayerPiers,
                        FerryKeys.NoRoute, FerryKeys.NoRouteTitle, FerryKeys.NoRouteCause, FerryKeys.NoRouteFix,
                        FerryKeys.NoStreetTitle, FerryKeys.NoStreetCause, FerryKeys.NoStreetFix, FerryKeys.NoRidersFix);
            }
        }

        /// <summary>The name of a line for a card: the player's name, or its number in the player's language.</summary>
        public static object NameOf(OutsideLine line) => line.Name ?? (object)new TextRef(WordsOf(line.Shape.Mode).Line, line.Shape.Number);

        public string Name(OutsideLine line) => line.Name ?? text.Get(WordsOf(line.Shape.Mode).Line, line.Shape.Number);

        /// <summary>The state when the line does not run. Null when it runs.</summary>
        public string State(OutsideLine line)
        {
            return line.Closing ? text.Get(FerryKeys.Closing)
                : line.State == OutsideLineState.NoRoute ? text.Get(WordsOf(line.Shape.Mode).NoRoute)
                : line.State == OutsideLineState.Paused ? text.Get(FerryKeys.Paused)
                : null;
        }

        /// <summary>The reason the mod gives for a line that does not run, in its own words. Null when the mod gives none.</summary>
        public string Reason(OutsideLine line) => line.ReasonText;

        /// <summary>True for a state that needs the player.</summary>
        public static bool NeedsAction(OutsideLine line) => !line.Closing
            && (line.State == OutsideLineState.NoRoute || line.Stops.Any(s => s.Connected == false));

        /// <summary>"no route · 120 riders · boats: 1 · piers: 2 · 1.4 km". The riders are "…" until the first count of the month.</summary>
        public string Numbers(OutsideLine line)
        {
            LineWords words = WordsOf(line.Shape.Mode);
            var parts = new List<string>();
            Add(parts, State(line));
            Add(parts, line.StyleName);
            parts.Add(text.Get(FerryKeys.Riders, line.Riders ?? (object)"…"));
            Add(parts, words.Vehicles, line.Vehicles);
            Add(parts, FerryKeys.Places, line.Capacity);
            Add(parts, words.Stops, line.Stops.Count);
            if (line.LengthMeters is double meters)
            {
                parts.Add(text.Get(FerryKeys.Length, (meters / 1000.0).ToString("0.0", text.Culture)));
            }
            return string.Join(" · ", parts);
        }

        /// <summary>The second row: the boats, the people now and the money of a month. Empty when the mod gives none.</summary>
        public string TimesAndMoney(OutsideLine line)
        {
            var parts = new List<string>();
            Add(parts, WordsOf(line.Shape.Mode).Interval, Minutes(line.IntervalSeconds));
            Add(parts, FerryKeys.WaitingNow, line.Waiting);
            Add(parts, FerryKeys.OnBoard, line.OnBoard);
            if (line.Cost is double cost)
            {
                parts.Add(line.Free ? text.Get(FerryKeys.Free, money(cost))
                    : line.Income is double income ? text.Get(TextKeys.LegendMoney, money(income), money(cost), money(income - cost))
                    : text.Get(FerryKeys.Cost, money(cost)));
            }
            return string.Join(" · ", parts);
        }

        /// <summary>The text of a stop under the mouse: its name, its line, that it is closed, and what the mod says about its street and people.</summary>
        public IReadOnlyList<string> Pier(OutsideLine line, OutsideStop stop)
        {
            LineWords words = WordsOf(line.Shape.Mode);
            var rows = new List<string> { stop.Name ?? text.Get(words.Stop), Name(line) + " · " + Numbers(line) };
            if (stop.Open == false)
            {
                rows.Add(text.Get(words.StopClosed));
            }
            var extra = new List<string>();
            if (stop.Connected == false)
            {
                extra.Add(text.Get(FerryKeys.NoStreetShort));
            }
            if (stop.Waiting is int waiting)
            {
                extra.Add(text.Get(FerryKeys.WaitingNow, waiting));
            }
            if (extra.Count > 0)
            {
                rows.Add(string.Join(" · ", extra));
            }
            return rows;
        }

        /// <summary>2.5.1: one row of the stop list under a chosen line: its name or word and number (1, 2...), then what is wrong or known.</summary>
        public string StopRow(OutsideLine line, OutsideStop stop, int index)
        {
            LineWords words = WordsOf(line.Shape.Mode);
            // Two stops of one line with the same name get their order: "Centre (1)" and "Centre (2)"; they are told apart by Id.
            string name = stop.Name == null ? text.Get(words.Stop) + " " + (index + 1).ToString(text.Culture)
                : line.Stops.Count(s => s.Name == stop.Name) > 1 ? stop.Name + " (" + (index + 1).ToString(text.Culture) + ")"
                : stop.Name;
            var parts = new List<string> { name };
            if (stop.Connected == false)
            {
                parts.Add(text.Get(FerryKeys.NoStreetShort));
            }
            if (stop.Open == false)
            {
                parts.Add(text.Get(words.StopClosed));
            }
            if (stop.Waiting is int waiting)
            {
                parts.Add(text.Get(FerryKeys.WaitingNow, waiting));
            }
            return string.Join(" · ", parts);
        }

        /// <summary>Whole minutes, 1 as the smallest: "0 min" would read as no wait.</summary>
        private static int? Minutes(double? seconds) => seconds is double s && s > 0.0 && s < 360_000.0 ? Math.Max(1, (int)Math.Round(s / 60.0)) : (int?)null;

        private void Add(List<string> parts, string key, int? value)
        {
            if (value.HasValue)
            {
                parts.Add(text.Get(key, value.Value));
            }
        }

        private static void Add(List<string> parts, string words)
        {
            if (words != null)
            {
                parts.Add(words);
            }
        }
    }
}
