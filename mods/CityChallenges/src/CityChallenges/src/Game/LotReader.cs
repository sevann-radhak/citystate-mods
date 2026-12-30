using System;
using System.Collections.Generic;
using CityChallenges.Core;

namespace CityChallenges.Game
{
    /// <summary>
    /// Reads the plots held by the fire service of Fire Department ("citystate.lot.v1"): a dictionary of providers, one per mod.
    /// Each provider takes a lot index and returns the entry of the lot (state "burning", "damaged" or "held").
    /// Only empty lots are asked. The rules are in <see cref="RebuiltRules"/>. Never throws: an error is logged once and
    /// the month counts no held plot.
    /// </summary>
    internal static class LotReader
    {
        internal const string Key = "citystate.lot.v1";

        private static bool errorLogged;

        /// <summary>True when the slot exists with at least one mod. Without it the rebuilt challenge is not shown.</summary>
        internal static bool Present()
        {
            try
            {
                IDictionary<string, Func<int, IDictionary<string, object>>> providers = Providers();
                return providers != null && providers.Count > 0;
            }
            catch (Exception error)
            {
                LogOnce(error);
                return false;
            }
        }

        /// <summary>The empty lots that a provider holds this month, each by its place.</summary>
        internal static List<HeldPlace> HeldPlots()
        {
            var result = new List<HeldPlace>();
            try
            {
                IDictionary<string, Func<int, IDictionary<string, object>>> providers = Providers();
                LotUnit[] lots = LotManager.lots;
                if (providers == null || providers.Count == 0 || lots == null) return result;

                for (int i = 0; i < lots.Length; i++)
                {
                    LotUnit lot = lots[i];
                    if (lot == null || lot.data == null || lot.data.state != LotState.Vacant) continue;
                    foreach (Func<int, IDictionary<string, object>> provider in providers.Values)
                    {
                        if (provider == null) continue;
                        bool held;
                        try
                        {
                            held = RebuiltRules.IsHeld(provider(i));
                        }
                        catch (Exception error)
                        {
                            LogOnce(error);
                            continue;
                        }
                        if (!held) continue;
                        result.Add(new HeldPlace(i, lot.data.center.x, lot.data.center.z));
                        break;
                    }
                }
            }
            catch (Exception error)
            {
                LogOnce(error);
            }
            return result;
        }

        /// <summary>The state of a listed place now. The index is updated when the lot is found at another index.</summary>
        internal static PlotState PlotStateOf(HeldPlace place)
        {
            LotUnit[] lots = LotManager.lots;
            if (lots == null) return PlotState.Open;

            LotUnit lot = null;
            if (place.Index >= 0 && place.Index < lots.Length && Near(lots[place.Index], place))
            {
                lot = lots[place.Index];
            }
            else
            {
                for (int i = 0; i < lots.Length; i++)
                {
                    if (!Near(lots[i], place)) continue;
                    lot = lots[i];
                    place.Index = i;
                    break;
                }
            }

            if (lot == null) return PlotState.Missing;
            return lot.data.state == LotState.Built ? PlotState.Built : PlotState.Open;
        }

        private static bool Near(LotUnit lot, HeldPlace place)
        {
            if (lot == null || lot.data == null) return false;
            float dx = lot.data.center.x - place.X, dz = lot.data.center.z - place.Z;
            return dx * dx + dz * dz <= 1f;
        }

        private static IDictionary<string, Func<int, IDictionary<string, object>>> Providers()
        {
            return AppDomain.CurrentDomain.GetData(Key) as IDictionary<string, Func<int, IDictionary<string, object>>>;
        }

        private static void LogOnce(Exception error)
        {
            if (errorLogged) return;
            errorLogged = true;
            ModLog.Warning("City Challenges: the fire lots could not be read (" + error.GetType().Name + "). The rebuilt plots are not counted.");
        }
    }
}
