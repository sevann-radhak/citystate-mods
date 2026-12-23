using System;
using System.Collections.Generic;

namespace FireDepartment.Core
{
    /// <summary>The units of one station that go to a fire together.</summary>
    public sealed class Crew
    {
        public Crew(int station, int engines, int ladders, double departure, double arrival)
        {
            Station = station;
            Engines = engines;
            Ladders = ladders;
            Departure = departure;
            Arrival = arrival;
        }

        /// <summary>Lot of the station.</summary>
        public int Station { get; }

        public int Engines { get; }

        public int Ladders { get; }

        /// <summary>Seconds of the fire at which the crew leaves. 0: at once. More: all units were out.</summary>
        public double Departure { get; }

        /// <summary>Seconds of the fire at which the crew arrives.</summary>
        public double Arrival { get; }
    }

    /// <summary>A station that can help, with its forecast for this fire.</summary>
    public readonly struct StationOffer
    {
        public StationOffer(int station, double quality, FireForecast forecast)
        {
            Station = station;
            Quality = quality;
            Forecast = forecast;
        }

        public int Station { get; }

        /// <summary>Quality of the station in percent.</summary>
        public double Quality { get; }

        public FireForecast Forecast { get; }
    }

    /// <summary>Decides which units go to a fire. The first engine that arrives gives the arrival time of the fire.</summary>
    public sealed class Dispatch
    {
        // Help from a second station comes only when its drive is not much longer.
        private const double MaxHelpFactor = 1.5;

        // A unit drives home at normal speed: the way there takes only this share of the drive time.
        private const double ArrivalShare = 0.6;

        private Dispatch(FireForecast forecast, IReadOnlyList<Crew> crews, bool allBusy)
        {
            Forecast = forecast;
            Crews = crews;
            AllBusy = allBusy;
        }

        /// <summary>The forecast with the units that really go.</summary>
        public FireForecast Forecast { get; }

        public IReadOnlyList<Crew> Crews { get; }

        /// <summary>The building is lost only because units are busy at other fires.</summary>
        public bool AllBusy { get; }

        /// <summary>
        /// Plans the crews and marks their units as busy. <paramref name="own"/> is the station of the building; the other stations are asked for
        /// only when they are needed.
        /// </summary>
        public static Dispatch Plan(FireLevel level, int floors, StationOffer own, Func<IReadOnlyList<StationOffer>> others, Fleet fleet, double now)
        {
            var crews = new List<Crew>();
            if (own.Forecast.NoCover != NoCover.None) return new Dispatch(own.Forecast, crews, false);

            int engines = FireLevels.Engines(level), ladders = FireLevels.Ladders(level, floors);
            StationOffer first = own;
            double wait = Wait(own, fleet, now);
            IReadOnlyList<StationOffer> help = null;
            if (wait > 0.0)
            {
                help = others();
                foreach (StationOffer offer in help)
                {
                    if (offer.Forecast.NoCover != NoCover.None) continue;
                    double otherWait = Wait(offer, fleet, now);
                    if (otherWait + offer.Forecast.Arrival >= wait + first.Forecast.Arrival) continue;
                    first = offer;
                    wait = otherWait;
                }
            }

            // After a wait one engine is free, the one that came home.
            int sentEngines = Math.Min(engines, Math.Max(1, fleet.Free(first.Station, false, first.Quality, now)));
            int sentLadders = Math.Min(ladders, fleet.Free(first.Station, true, first.Quality, now));
            double arrival = wait + first.Forecast.Arrival;
            crews.Add(new Crew(first.Station, sentEngines, sentLadders, wait, arrival));

            int sent = sentEngines + sentLadders;
            if (level == FireLevel.Extreme && sentEngines < engines)
            {
                Crew second = Helper(help ?? others(), first.Station, engines - sentEngines, arrival, fleet, now);
                if (second != null)
                {
                    crews.Add(second);
                    sent += second.Engines;
                }
            }

            double limit = first.Forecast.Limit;
            double control = first.Forecast.Control * FireLevels.ControlFactor(engines + ladders, sent);
            double margin = limit - (arrival + control);
            var forecast = new FireForecast(arrival, control, limit, margin, margin >= 0.0, first.Forecast.Score, NoCover.None);

            double end = forecast.Saved ? arrival + control : limit;
            foreach (Crew crew in crews)
            {
                double home = now + Math.Max(end, crew.Arrival) + (crew.Arrival - crew.Departure) / ArrivalShare;
                for (int i = 0; i < crew.Engines; i++) fleet.Send(crew.Station, false, home);
                for (int i = 0; i < crew.Ladders; i++) fleet.Send(crew.Station, true, home);
            }
            return new Dispatch(forecast, crews, own.Forecast.Saved && !forecast.Saved);
        }

        private static double Wait(StationOffer offer, Fleet fleet, double now)
        {
            return Math.Max(0.0, fleet.NextFree(offer.Station, false, offer.Quality, now) - now);
        }

        private static Crew Helper(IReadOnlyList<StationOffer> offers, int except, int engines, double firstArrival, Fleet fleet, double now)
        {
            StationOffer best = default;
            int free = 0;
            foreach (StationOffer offer in offers)
            {
                if (offer.Station == except || offer.Forecast.NoCover != NoCover.None) continue;
                if (offer.Forecast.Arrival > MaxHelpFactor * firstArrival) continue;
                if (free > 0 && offer.Forecast.Arrival >= best.Forecast.Arrival) continue;
                int units = fleet.Free(offer.Station, false, offer.Quality, now);
                if (units <= 0) continue;
                best = offer;
                free = units;
            }
            if (free == 0) return null;
            // Never before the first crew: that one gives the time of the fire.
            double arrival = Math.Max(best.Forecast.Arrival, firstArrival);
            return new Crew(best.Station, Math.Min(engines, free), 0, arrival - best.Forecast.Arrival, arrival);
        }
    }
}
