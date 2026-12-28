using CityAdvisor.src.Core.Transit;
using System.Collections.Generic;

namespace CityAdvisor.src.Core.Pipeline
{
    /// <summary>
    /// What the host keeps between scans for the pipeline: the city generation (a result of another generation is dropped), the
    /// state of the bus advice, the scans without riders per line, and the last result with its fingerprint (to skip the analysis
    /// of an unchanged city). Main thread only. Pure: no game types.
    /// </summary>
    public sealed class PipelineMemory
    {
        private long sequence;

        /// <summary>Grows when a city loads or unloads, or when the texts of the last result are no longer right (language).</summary>
        public int Generation { get; private set; }

        /// <summary>The bus advice state the last accepted result gave. Null before the first scan of a city.</summary>
        public TransitAdviceState BusState { get; private set; }

        /// <summary>The scans without riders per line the last accepted result gave. Null before the first scan of a city.</summary>
        public IReadOnlyDictionary<int, int> TransitCounts { get; private set; }

        /// <summary>The first month without riders per ferry line of another mod. Null before the first scan of a city.</summary>
        public IReadOnlyDictionary<string, int> FerryMonths { get; private set; }

        /// <summary>The last accepted result. Null before the first scan of a city, and after <see cref="Invalidate"/>.</summary>
        public AnalysisOutput LastOutput { get; private set; }

        public ulong LastFingerprint { get; private set; }

        public long NextSequence()
        {
            return ++sequence;
        }

        /// <summary>A city unloads or loads: nothing of the old city is kept, and a result in flight is dropped when it arrives.</summary>
        public void Reset()
        {
            Generation++;
            BusState = null;
            TransitCounts = null;
            FerryMonths = null;
            LastOutput = null;
            LastFingerprint = 0UL;
        }

        /// <summary>The last result is no longer right for the new input (a language change): the next scan runs in full. The bus and transit memory stay.</summary>
        public void Invalidate()
        {
            Generation++;
            LastOutput = null;
            LastFingerprint = 0UL;
        }

        public bool Accepts(AnalysisOutput output)
        {
            return output != null && output.Generation == Generation;
        }

        /// <summary>True when the analysis can be skipped: a result is kept, the fingerprint is the same and nothing forces a full run.</summary>
        public bool CanReuse(ulong fingerprint, bool forceFull)
        {
            return !forceFull && LastOutput != null && !LastOutput.Failed && LastFingerprint == fingerprint;
        }

        /// <summary>Keeps a result the host accepted (same generation, no failure).</summary>
        public void Remember(AnalysisOutput output, ulong fingerprint)
        {
            if (!Accepts(output) || output.Failed)
            {
                return;
            }

            LastOutput = output;
            LastFingerprint = fingerprint;
            TransitCounts = output.TransitCounts;
            FerryMonths = output.FerryMonths;
            if (output.BusResult != null)
            {
                BusState = output.BusResult.State;
            }
        }
    }
}
