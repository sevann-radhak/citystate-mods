using System;
using CityChallenges.Core;

namespace CityChallenges.Logic
{
    /// <summary>The result of reading the save of one city.</summary>
    public sealed class LoadResult
    {
        public LoadResult(CityState state, bool canCount, string problem)
        {
            State = state;
            CanCount = canCount;
            Problem = problem;
        }

        /// <summary>The state of the city. For a save that could not be read, it holds the raw text in Unreadable.</summary>
        public CityState State { get; }

        /// <summary>False when the file could not be opened: then there is no engine and nothing is written.</summary>
        public bool CanCount { get; }

        /// <summary>Why the save was not read as a whole. Null when it was read (or there is no save).</summary>
        public string Problem { get; }
    }

    /// <summary>The load and save rules of one city (pure code).</summary>
    public static class CityLoad
    {
        /// <summary>
        /// Reads the save of a city.
        /// </summary>
        /// <param name="text">The text of the save file. Null when there is no file.</param>
        /// <param name="readProblem">Why the file could not be opened. Null when it was opened or is not there.</param>
        public static LoadResult Read(string text, string readProblem)
        {
            if (readProblem != null) return new LoadResult(new CityState(), false, readProblem);
            if (text == null) return new LoadResult(new CityState(), true, null);

            CityState state;
            string error;
            CitySave.TryRead(text, out state, out error);
            return new LoadResult(state, true, error);
        }

        /// <summary>
        /// The text for the save file, or null when nothing may be written.
        /// A save that could not be read gives back its own text.
        /// </summary>
        public static string Text(CityState state, bool mayWrite)
        {
            if (state == null) throw new ArgumentNullException("state");
            if (!mayWrite) return null;
            return CitySave.Write(state);
        }
    }
}
