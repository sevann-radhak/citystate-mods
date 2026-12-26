using CityAdvisor.src.Core.Localization;
using CityAdvisor.src.Core.Transit;
using System;
using System.Collections.Generic;

namespace CityAdvisor.src.Core.Fleet
{
    /// <summary>One row of the vehicle card: a small grey label over its value.</summary>
    public sealed record CardRow(string Label, string Value);

    /// <summary>The state chip of the vehicle card.</summary>
    public enum ChipKind
    {
        OnRoad,
        Stopped,
        AtStop,
        Parked,
        // 1.8.0: a fire truck at the fire
        OnScene,
    }

    /// <summary>What the card is given. Only game data; a missing value is null and its row is left out.</summary>
    public sealed class VehicleCardInput
    {
        public VehicleSnapshot Vehicle { get; init; }

        /// <summary>1.8.0: why the follow stopped by itself. A vehicle that is gone or back shows no old state, speed or destination.</summary>
        public FollowEnd Ended { get; init; }

        /// <summary>Name of the building that owns the vehicle. Empty when unknown.</summary>
        public string OwnerName { get; init; }

        /// <summary>Buses: number of the line the bus drives (1, 2...). 0 when it drives no line.</summary>
        public int LineNumber { get; init; }

        /// <summary>Buses: the game's numbers of that line. Null when the game gives none.</summary>
        public TransitLineStats LineStats { get; init; }

        /// <summary>1.6.0 §1.9.3: the game is warming up. The line's money is not shown yet (the riders are still 0).</summary>
        public bool WarmingUp { get; init; }

        /// <summary>Formats an amount of money (the game's own format). Null: the plain number.</summary>
        public Func<float, string> Money { get; init; }

        /// <summary>Ground distance to the end of the route, in metres (shown to 10 m). Null when the route is unknown.</summary>
        public float? DestinationMeters { get; init; }

        /// <summary>
        /// What is at the end of the route: the building name ("Landfill #2") or, for other lots, the game's name of
        /// the lot type. Null or empty when unknown: the row shows the distance only.
        /// </summary>
        public string DestinationName { get; init; }

        /// <summary>Garbage trucks: trash piles in the city (PowerWaterWaste.trashPileCount).</summary>
        public int? TrashPiles { get; init; }

        /// <summary>Garbage trucks: waste network load, 0 to 1 or more.</summary>
        public float? WasteLoad { get; init; }

        /// <summary>The game's own "on duty" text (agent_on_duty). Null: the mod's text is used.</summary>
        public string OnDutyText { get; init; }
    }

    /// <summary>The texts of the vehicle card (SPEC v8.5, 1 and 1c). Built by <see cref="VehicleCardModel.Of"/>. Pure logic.</summary>
    public sealed class VehicleCardModel
    {
        public string Title { get; private set; }

        /// <summary>The state. Empty when the vehicle is gone: its state is not known.</summary>
        public string Chip { get; private set; }

        public ChipKind ChipKind { get; private set; }

        public IReadOnlyList<CardRow> Rows => rows;

        /// <summary>The speed, in the text of the game's unit ("42 km/h"). Shown on the state line. Null when the vehicle is gone.</summary>
        public string Speed { get; private set; }

        /// <summary>Buses on a line: the bus bar (assigned / optimal, 0 to 1). Null for other vehicles.</summary>
        public float? BarFill { get; private set; }

        /// <summary>Buses on a line: the label of the bus bar ("Buses on the line 3/4").</summary>
        public string BarLabel { get; private set; }

        /// <summary>True when the route end is known.</summary>
        public bool HasDestination { get; private set; }

        /// <summary>
        /// True when the card shows "Go to destination" and "Show route" (SPEC v8.8, 5): the route end is known and the
        /// vehicle is not a bus on its line. A bus on its line drives the line shown on the map.
        /// </summary>
        public bool ShowsRouteButtons { get; private set; }

        private readonly List<CardRow> rows = new();

        public static ChipKind ChipOf(VehicleState state)
        {
            switch (state)
            {
                case VehicleState.Moving: return ChipKind.OnRoad;
                case VehicleState.Waiting: return ChipKind.Stopped;
                case VehicleState.AtStop: return ChipKind.AtStop;
                case VehicleState.OnScene: return ChipKind.OnScene;
                default: return ChipKind.Parked;
            }
        }

        public static VehicleCardModel Of(VehicleCardInput input, FleetTexts names, TextFormatter text)
        {
            if (input == null || names == null || text == null)
            {
                throw new ArgumentNullException(input == null ? nameof(input) : names == null ? nameof(names) : nameof(text));
            }

            VehicleSnapshot v = input.Vehicle;
            bool gone = input.Ended is FollowEnd.Gone or FollowEnd.Returned;
            var model = new VehicleCardModel
            {
                Title = names.CardTitle(v, input.LineNumber),
                ChipKind = gone ? ChipKind.Parked : ChipOf(v.State),
                HasDestination = !gone && input.DestinationMeters.HasValue,
            };
            model.ShowsRouteButtons = model.HasDestination && !(v.Kind == FleetKind.Bus && input.LineNumber > 0)
                && v.State != VehicleState.OnScene;
            model.Chip = input.Ended == FollowEnd.Gone ? string.Empty : text.Get(ChipKey(model.ChipKind));

            if (v.Kind == FleetKind.Bus)
            {
                model.AddBus(input, gone, text);
            }
            else if (!string.IsNullOrEmpty(input.OwnerName))
            {
                model.rows.Add(new CardRow(text.Get(TextKeys.CardOwner), input.OwnerName));
            }

            // 1.8.0: a fire truck on the road says where it goes, or that it is going back.
            if (!gone && v.Kind == FleetKind.Fire && v.OnRoad && v.State != VehicleState.OnScene)
            {
                model.rows.Add(new CardRow(text.Get(TextKeys.CardStatus),
                    text.Get(v.Outside?.Returning == true ? TextKeys.FleetReturning : TextKeys.CardToFire)));
            }

            if (!gone && v.Kind == FleetKind.Garbage && v.OnRoad)
            {
                string duty = string.IsNullOrEmpty(input.OnDutyText) ? text.Get(TextKeys.CardOnDuty) : input.OnDutyText;
                model.rows.Add(new CardRow(text.Get(TextKeys.CardStatus), duty));
            }

            if (!gone)
            {
                model.Speed = text.Get(TextKeys.CardKmh, FleetTexts.Kmh(v.OnRoad ? v.Speed : 0f));
            }
            if (model.HasDestination)
            {
                string distance = text.Get(TextKeys.CardDistance, 10 * (int)Math.Round(Math.Max(0f, input.DestinationMeters.Value) / 10f));
                model.rows.Add(new CardRow(text.Get(TextKeys.CardDestination),
                    string.IsNullOrEmpty(input.DestinationName) ? distance : input.DestinationName + " · " + distance));
            }

            if (v.Kind == FleetKind.Garbage)
            {
                if (input.TrashPiles.HasValue)
                {
                    model.rows.Add(new CardRow(text.Get(TextKeys.CardTrashPiles), Math.Max(0, input.TrashPiles.Value).ToString("N0", text.Culture)));
                }
                if (input.WasteLoad.HasValue && !float.IsNaN(input.WasteLoad.Value))
                {
                    model.rows.Add(new CardRow(text.Get(TextKeys.CardWasteLoad),
                        text.Get(TextKeys.CardPercent, (int)Math.Round(Math.Max(0f, input.WasteLoad.Value) * 100f))));
                }
            }
            return model;
        }

        /// <summary>
        /// A bus: its line, the riders of the line, the average per bus, the bus bar and the line speed. The game does
        /// not count riders per bus, so the card gives the line's numbers. A bus on no line is going back to its depot.
        /// </summary>
        private void AddBus(VehicleCardInput input, bool gone, TextFormatter text)
        {
            if (input.LineNumber <= 0)
            {
                if (!gone && input.Vehicle.OnRoad)
                {
                    rows.Add(new CardRow(text.Get(TextKeys.CardLine), text.Get(TextKeys.CardReturning)));
                }
                if (!string.IsNullOrEmpty(input.OwnerName))
                {
                    rows.Add(new CardRow(text.Get(TextKeys.CardOwner), input.OwnerName));
                }
                return;
            }

            rows.Add(new CardRow(text.Get(TextKeys.CardLine), text.Get(TextKeys.FleetLine, input.LineNumber)));
            TransitLineStats s = input.LineStats;
            if (s == null)
            {
                return;
            }

            rows.Add(new CardRow(text.Get(TextKeys.CardLineRiders), Math.Max(0, s.Users).ToString("N0", text.Culture)));
            int? perBus = BusLineNumbers.PerBus(s.Users, s.Assigned);
            if (perBus.HasValue)
            {
                rows.Add(new CardRow(text.Get(TextKeys.CardPerBus), text.Get(TextKeys.CardPerBusValue, perBus.Value)));
            }
            rows.Add(new CardRow(text.Get(TextKeys.CardLineSpeed), text.Get(TextKeys.CardPercent, BusLineNumbers.SpeedPercent(s.Speed))));
            if (!input.WarmingUp)
            {
                rows.Add(new CardRow(text.Get(TextKeys.CardLineBalance), LineBalanceText(s, input, text)));
            }
            BarFill = BusLineNumbers.BarFill(s.Assigned, s.Optimal);
            BarLabel = text.Get(TextKeys.CardBusesOnLine, Math.Max(0, s.Assigned), Math.Max(0, s.Optimal));
        }

        /// <summary>The balance of the line, or the free-ticket text with its monthly cost.</summary>
        private static string LineBalanceText(TransitLineStats s, VehicleCardInput input, TextFormatter text)
        {
            Func<float, string> money = input.Money ?? (v => v.ToString("0", text.Culture));
            return s.FreeTickets ? text.Get(TextKeys.CardLineFree, money(s.TotalCost)) : money(s.Balance);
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
