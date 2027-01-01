using System.Collections.Generic;

namespace SaveGuard.Core
{
    // What the safety copy after a game update did. Built on the main thread by GuardCore.SafetyCopy and BackupAll.
    public sealed class SweepResult
    {
        // The sweep looked at the saves. False: backups off, a second game process, or no game version.
        public bool Ran;

        // All cities had their turn. Before that the numbers still grow: Tick stages the cities that did not fit in the first batch.
        public bool Done;

        // The game version may be stored as the last one seen: nothing is due, or every planned copy was staged.
        public bool Stored;

        // A planned copy could not be staged for another reason than space. The next start tries again (see SeenGame).
        public bool Failed;

        // The moment of the check (UTC ticks): the new lastGameTicks when the version is stored.
        public long Ticks;

        public int Copies;   // new copies staged
        public int Marked;   // existing backups that got "Before the game update"
        public readonly List<string> NoSpace = new List<string>();   // cities over the disk limit; nothing was removed for them
        public readonly List<string> NoDisk = new List<string>();    // cities for which the drive itself has no room
        public readonly List<string> Unreadable = new List<string>();   // cities with saves, and none that the mod can read
    }
}
