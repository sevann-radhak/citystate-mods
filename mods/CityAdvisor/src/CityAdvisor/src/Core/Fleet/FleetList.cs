using CityAdvisor.src.Core.Localization;
using System;
using System.Collections.Generic;
using System.Linq;

namespace CityAdvisor.src.Core.Fleet
{
    /// <summary>One row of the vehicle list of a building: state, speed and one more fact that is not the same for all.</summary>
    public sealed record FleetListRow(int AgentIndex, ChipKind Chip, string State, string Speed, string Info, int Kmh);

    /// <summary>
    /// The active vehicles of one building, for the list under its row in the Buildings tab (SPEC v8.8, 6). Only
    /// vehicles on the road. The third column is the fact that tells them apart: the line of a bus (or "going back to
    /// the depot"), the distance to the destination for the other fleets. The owner and the vehicle type are left out:
    /// the building row above already says them. Pure logic.
    /// </summary>
    public static class FleetList
    {
        /// <summary>Most rows shown; the rest is one line "and 4 more".</summary>
        public const int MaxRows = 12;

        /// <param name="lineNumberOf">Line number of a bus (1, 2...); 0 when it drives no line.</param>
        /// <param name="destinationMetersOf">Ground distance to the end of the route; null when unknown.</param>
        public static IReadOnlyList<FleetListRow> Of(IEnumerable<VehicleSnapshot> vehicles, Func<VehicleSnapshot, int> lineNumberOf,
            Func<VehicleSnapshot, float?> destinationMetersOf, TextFormatter text)
        {
            if (vehicles == null || text == null)
            {
                throw new ArgumentNullException(vehicles == null ? nameof(vehicles) : nameof(text));
            }

            var rows = new List<(int Line, FleetListRow Row)>();
            foreach (VehicleSnapshot v in vehicles)
            {
                if (!v.Exists || !v.OnRoad)
                {
                    continue;
                }

                ChipKind chip = VehicleCardModel.ChipOf(v.State);
                string info;
                int line = 0;
                if (v.Kind == FleetKind.Bus)
                {
                    line = Math.Max(0, lineNumberOf?.Invoke(v) ?? 0);
                    info = line > 0 ? text.Get(TextKeys.FleetLine, line) : text.Get(TextKeys.CardReturning);
                }
                else
                {
                    // 1.8.0: another mod's truck: "returning" on the way back, nothing at the fire.
                    float? meters = destinationMetersOf?.Invoke(v);
                    if (v.State == VehicleState.OnScene)
                    {
                        info = string.Empty;
                    }
                    else if (v.Outside?.Returning == true)
                    {
                        info = text.Get(TextKeys.FleetReturning);
                    }
                    else
                    {
                        info = meters.HasValue
                        ? text.Get(TextKeys.FleetListDestination, 10 * (int)Math.Round(Math.Max(0f, meters.Value) / 10f))
                        : string.Empty;
                    }
                }

                int kmh = FleetTexts.Kmh(v.Speed);
                rows.Add((line, new FleetListRow(v.AgentIndex, chip, text.Get(ChipKey(chip)), text.Get(TextKeys.CardKmh, kmh), info, kmh)));
            }

            // Buses by line (those going back last), then the moving ones first; the agent index keeps the order stable.
            return rows
                .OrderBy(r => r.Line > 0 ? r.Line : int.MaxValue)
                .ThenBy(r => (int)r.Row.Chip)
                .ThenBy(r => r.Row.AgentIndex)
                .Select(r => r.Row)
                .ToList();
        }

        /// <summary>A short key of the rows, to draw the list again only when it changes. Speeds in steps of 10 km/h.</summary>
        public static string Key(IReadOnlyList<FleetListRow> rows)
        {
            if (rows == null)
            {
                return string.Empty;
            }

            var key = new System.Text.StringBuilder();
            foreach (FleetListRow r in rows.Take(MaxRows))
            {
                _ = key.Append(r.AgentIndex).Append(':').Append((int)r.Chip).Append(':').Append(r.Kmh / 10)
                    .Append(':').Append(r.Info).Append('|');
            }
            return key.Append(rows.Count).ToString();
        }

        private static string ChipKey(ChipKind kind)
        {
            switch (kind)
            {
                case ChipKind.OnRoad: return TextKeys.ChipOnRoad;
                case ChipKind.Stopped: return TextKeys.ChipStopped;
                case ChipKind.AtStop: return TextKeys.ChipAtStop;
                case ChipKind.OnScene: return TextKeys.ChipOnScene;
                default: return TextKeys.ChipParked;
            }
        }
    }
}
