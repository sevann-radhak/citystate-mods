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

        /// <summary>Every key, for the language files.</summary>
        public static IEnumerable<string> Keys => typeof(FerryKeys).GetFields(BindingFlags.Public | BindingFlags.Static).Select(f => (string)f.GetValue(null));
    }

    /// <summary>The words of a ferry line in the panel and on the map. A number that the mod does not give is left out.</summary>
    public sealed class FerryText
    {
        private readonly TextFormatter text;
        private readonly Func<double, string> money;

        public FerryText(TextFormatter text, Func<double, string> money)
        {
            this.text = text;
            this.money = money;
        }

        /// <summary>The name of a line for a card: the player's name, or its number in the player's language.</summary>
        public static object NameOf(OutsideLine line) => line.Name ?? (object)new TextRef(FerryKeys.Line, line.Shape.Number);

        public string Name(OutsideLine line) => line.Name ?? text.Get(FerryKeys.Line, line.Shape.Number);

        /// <summary>The state when the line does not run. Null when it runs.</summary>
        public string State(OutsideLine line)
        {
            return line.Closing ? text.Get(FerryKeys.Closing)
                : line.State == OutsideLineState.NoRoute ? text.Get(FerryKeys.NoRoute)
                : line.State == OutsideLineState.Paused ? text.Get(FerryKeys.Paused)
                : null;
        }

        /// <summary>True for a state that needs the player.</summary>
        public static bool NeedsAction(OutsideLine line) => !line.Closing
            && (line.State == OutsideLineState.NoRoute || line.Stops.Any(s => s.Connected == false));

        /// <summary>"no route · 120 riders · boats: 1 · piers: 2 · 1.4 km". The riders are "…" until the first count of the month.</summary>
        public string Numbers(OutsideLine line)
        {
            var parts = new List<string>();
            Add(parts, State(line));
            parts.Add(text.Get(FerryKeys.Riders, line.Riders ?? (object)"…"));
            Add(parts, FerryKeys.Boats, line.Vehicles);
            Add(parts, FerryKeys.Places, line.Capacity);
            Add(parts, FerryKeys.Piers, line.Stops.Count);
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
            Add(parts, FerryKeys.Interval, Minutes(line.IntervalSeconds));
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

        /// <summary>The text of a pier under the mouse: its name, its line, and that it is closed.</summary>
        public IReadOnlyList<string> Pier(OutsideLine line, OutsideStop stop)
        {
            var rows = new List<string> { stop.Name ?? text.Get(FerryKeys.Pier), Name(line) + " · " + Numbers(line) };
            if (stop.Open == false)
            {
                rows.Add(text.Get(FerryKeys.PierClosed));
            }
            return rows;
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
