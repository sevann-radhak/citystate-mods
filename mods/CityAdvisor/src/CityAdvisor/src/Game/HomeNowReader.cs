using CityAdvisor.src.Core.Outcomes;
using System;
using System.Runtime.CompilerServices;
using Unity.Collections;

namespace CityAdvisor.src.Game
{
    /// <summary>
    /// The "Now" line of the story: what the household does at this moment, read from its traveller. TrafficManager.allAgents may only be
    /// read inside SGModAPI.TrafficUpdated, so the card asks here (Request) and the copy is made there (Copy), the same way as FleetReader.
    /// Main thread only. Reads only.
    /// </summary>
    public sealed class HomeNowReader
    {
        private bool requested;
        private int askLot = -1, askSlot = -1, askAgent = -1;
        private int lot = -1, slot = -1;
        private string key;
        private bool changed;

        /// <summary>Saves the three values of the household to read at the next TrafficUpdated.</summary>
        public void Request(int lotIndex, int householdIndex, int agentIndex)
        {
            askLot = lotIndex;
            askSlot = householdIndex;
            askAgent = agentIndex;
            requested = true;
        }

        /// <summary>From TrafficUpdated only. Without a request, or before the agents exist, it does nothing: the request stays.</summary>
        public void Copy()
        {
            if (!requested || !TrafficManager.allAgents.IsCreated)
            {
                return;
            }

            requested = false;
            string read;
            try
            {
                read = ReadKey();
            }
            catch (Exception)
            {
                read = null;
            }

            if (askLot != lot || askSlot != slot || read != key)
            {
                changed = true;
            }
            lot = askLot;
            slot = askSlot;
            key = read;
        }

        /// <summary>The key of the copy, or null when the copy is of another household or the traveller gives no line.</summary>
        public string KeyOf(int lotIndex, int householdIndex)
        {
            return lotIndex == lot && householdIndex == slot ? key : null;
        }

        /// <summary>True once after a copy that differs from the one before (another household, or another key).</summary>
        public bool TakeChange()
        {
            bool was = changed;
            changed = false;
            return was;
        }

        /// <summary>A city unloads: nothing is kept.</summary>
        public void Clear()
        {
            requested = false;
            lot = slot = askLot = askSlot = askAgent = -1;
            key = null;
            changed = false;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private string ReadKey()
        {
            NativeArray<TrafficAgent> agents = TrafficManager.allAgents;
            if (askAgent < 0 || askAgent >= agents.Length)
            {
                return null;
            }

            TrafficAgent ta = agents[askAgent];
            if (ta.homeLotIndex != askLot || ta.householdIndex != askSlot || ta.householdType != 0 || ta.commute == 2)
            {
                return null;   // Another household now uses this traveller: it does not speak for this one
            }
            if (LotManager._ == null || !LotManager._.TryGetAgentHousehold(ta, out _))
            {
                return null;
            }

            int activity = (int)ta.activity;
            ActivityRule rule = null;
            var rules = Activities._?.rules;
            if (rules != null && activity >= 0 && activity < rules.Length)
            {
                rule = rules[activity];
            }
            if (rule == null && ta.activity != Activity.None)
            {
                return null;
            }

            return HomeStory.NowKeyOf(ta.state.ToString(), ta.pathIndex, ta.goingToWork, ta.activity != Activity.None, rule?.goingKey, rule?.atKey);
        }
    }
}
