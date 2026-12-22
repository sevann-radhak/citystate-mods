using System;

namespace SaveGuard.Core
{
    // Thrown by the worker between files when the game is loading or the mod is stopping.
    internal sealed class StopRequested : Exception { }

    // The staged files changed after the snapshot: the job is dropped.
    internal sealed class JobDropped : Exception
    {
        public JobDropped(string message) : base(message) { }
    }

    internal sealed class InsufficientSpace : Exception
    {
        public long Needed;
    }

    internal sealed class DamagedBackup : Exception { }
}
