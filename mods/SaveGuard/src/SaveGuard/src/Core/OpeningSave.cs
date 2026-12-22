namespace SaveGuard.Core
{
    public sealed class OpeningSave
    {
        public string Slot = "", City = "";
        public long Ticks;
        public string[] Changes = new string[0];
        public bool Quit;   // the player closed the game while this save was loading
    }
}
