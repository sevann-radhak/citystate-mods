using System;
using System.Collections.Generic;

namespace FireDepartment.Core
{
    /// <summary>The units of one station that go to a fire together.</summary>
    public sealed class Crew
    {
        public Crew(int station, int engines, int ladders, double departure, double arrival, int near = -1)
        {
            Station = station;
            Engines = engines;
            Ladders = ladders;
            Departure = departure;
            Arrival = arrival;
            Near = near;
        }

        /// <summary>Lot of the station.</summary>
        public int Station { get; }

        public int Engines { get; }

        public int Ladders { get; }

        /// <summary>Seconds of the fire at which the crew leaves. 0: at once. More: all units were out.</summary>
        public double Departure { get; }

        /// <summary>Seconds of the fire at which the crew arrives.</summary>
        public double Arrival { get; }

        /// <summary>Id of the crew on its way home that this crew comes from. -1: the crew comes from its station.</summary>
        public int Near { get; }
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

    /// <summary>A crew on its way home that can turn back to a new fire.</summary>
    public readonly struct NearOffer
    {
        public NearOffer(int id, int station, int engines, int ladders, double arrival)
        {
            Id = id;
            Station = station;
            Engines = engines;
            Ladders = ladders;
            Arrival = arrival;
        }

        /// <summary>Id of the crew. A crew made from this offer keeps it in <see cref="Crew.Near"/>.</summary>
        public int Id { get; }

        /// <summary>Lot of the station of the crew.</summary>
        public int Station { get; }

        public int Engines { get; }

        public int Ladders { get; }

        /// <summary>Seconds the crew needs to the new fire.</summary>
        public double Arrival { get; }
    }

    /// <summary>Decides which units go to a fire. The first engine that arrives gives the arrival time of the fire.</summary>
    public sealed class Dispatch
    {
        // Help from a second station comes only when its drive is not much longer.
        private const double MaxHelpFactor = 1.5;

        // A unit drives home at normal speed: the way there takes only this share of the drive time.
        private const double ArrivalShare = 0.6;

        // A crew on its way home takes the fire only when it is this many seconds sooner.
        private const double LeastGain = 10.0;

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
        /// only when they are needed. <paramref name="near"/>: crews on their way home that may turn to this fire.
        /// </summary>
        public static Dispatch Plan(FireLevel level, int floors, StationOffer own, Func<IReadOnlyList<StationOffer>> others, Fleet fleet, double now, IReadOnlyList<NearOffer> near = null)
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

            // A crew on its way home takes the fire when it is much sooner than the first station.
            NearOffer? taken = NearestOffer(near, wait + first.Forecast.Arrival);
            Crew nearCrew = null;
            double arrival;
            if (taken.HasValue)
            {
                NearOffer n = taken.Value;
                nearCrew = new Crew(n.Station, n.Engines, n.Ladders, 0.0, n.Arrival, n.Id);
                crews.Add(nearCrew);
                arrival = n.Arrival;

                // The first station adds the units that are still missing, but only when it has them at once.
                int missingEngines = Math.Max(0, engines - n.Engines);
                int missingLadders = Math.Max(0, ladders - n.Ladders);
                if (wait <= 0.0 && missingEngines + missingLadders > 0)
                {
                    int addEngines = Math.Min(missingEngines, fleet.Free(first.Station, false, first.Quality, now));
                    int addLadders = Math.Min(missingLadders, fleet.Free(first.Station, true, first.Quality, now));
                    if (addEngines + addLadders > 0)
                    {
                        double secondArrival = Math.Max(first.Forecast.Arrival, n.Arrival);
                        crews.Add(new Crew(first.Station, addEngines, addLadders, secondArrival - first.Forecast.Arrival, secondArrival));
                    }
                }
            }
            else
            {
                // After a wait one engine is free, the one that came home.
                int sentEngines = Math.Min(engines, Math.Max(1, fleet.Free(first.Station, false, first.Quality, now)));
                int sentLadders = Math.Min(ladders, fleet.Free(first.Station, true, first.Quality, now));
                arrival = wait + first.Forecast.Arrival;
                crews.Add(new Crew(first.Station, sentEngines, sentLadders, wait, arrival));
            }

            int crewEngines = 0, crewLadders = 0;
            foreach (Crew crew in crews)
            {
                crewEngines += crew.Engines;
                crewLadders += crew.Ladders;
            }

            if (level == FireLevel.Extreme && crewEngines < engines)
            {
                // A helper never arrives before the crew on its way home.
                double notBefore = taken.HasValue ? taken.Value.Arrival : double.NegativeInfinity;
                Crew second = Helper(help ?? others(), first.Station, engines - crewEngines, wait + first.Forecast.Arrival, notBefore, fleet, now);
                if (second != null)
                {
                    crews.Add(second);
                    crewEngines += second.Engines;
                }
            }

            int sent = Math.Min(engines, crewEngines) + Math.Min(ladders, crewLadders);
            double limit = first.Forecast.Limit;
            double control = first.Forecast.Control * FireLevels.ControlFactor(engines + ladders, sent);
            double margin = limit - (arrival + control);
            var forecast = new FireForecast(arrival, control, limit, margin, margin >= 0.0, first.Forecast.Score, NoCover.None);

            double end = forecast.Saved ? arrival + control : limit;
            foreach (Crew crew in crews)
            {
                double home = now + Math.Max(end, crew.Arrival) + (crew.Arrival - crew.Departure) / ArrivalShare;
                if (crew == nearCrew)
                {
                    // Its units are busy already: they stay out until they are home from this fire.
                    fleet.Extend(crew.Station, false, crew.Engines, home, now);
                    fleet.Extend(crew.Station, true, crew.Ladders, home, now);
                    continue;
                }
                for (int i = 0; i < crew.Engines; i++) fleet.Send(crew.Station, false, home);
                for (int i = 0; i < crew.Ladders; i++) fleet.Send(crew.Station, true, home);
            }
            return new Dispatch(forecast, crews, own.Forecast.Saved && !forecast.Saved);
        }

        private static double Wait(StationOffer offer, Fleet fleet, double now)
        {
            return Math.Max(0.0, fleet.NextFree(offer.Station, false, offer.Quality, now) - now);
        }

        // The offer with the smallest arrival that has an engine and is LeastGain seconds sooner than the limit.
        private static NearOffer? NearestOffer(IReadOnlyList<NearOffer> near, double limit)
        {
            if (near == null) return null;
            NearOffer? best = null;
            foreach (NearOffer offer in near)
            {
                if (offer.Engines < 1) continue;
                if (double.IsNaN(offer.Arrival) || offer.Arrival < 0.0) continue;
                if (!(offer.Arrival + LeastGain <= limit)) continue;
                if (best == null || offer.Arrival < best.Value.Arrival) best = offer;
            }
            return best;
        }

        private static Crew Helper(IReadOnlyList<StationOffer> offers, int except, int engines, double firstArrival, double notBefore, Fleet fleet, double now)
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
            // Never before the first crew: that one gives the time of the fire. Never before a crew on its way home either.
            double arrival = Math.Max(Math.Max(best.Forecast.Arrival, firstArrival), notBefore);
            return new Crew(best.Station, Math.Min(engines, free), 0, arrival - best.Forecast.Arrival, arrival);
        }
    }
}
