using System;
using System.Globalization;
using System.IO;
using System.Text;

namespace SaveGuard.Core
{
    // The game version that the mod saw last, in its own small file and not in settings.json: it is written after each save of
    // the game, and a crash in that moment must not cost the options of the player.
    public sealed class SeenGame
    {
        // A city that can never be copied must not repeat the safety copy at every start.
        public const int MaxTries = 3;

        public string Game = "";
        public long Ticks;   // UTC: the last moment at which this version was surely in use
        public int Tries;    // starts in a row in which a city failed

        // No file, or a file that cannot be read: nothing is known.
        public static SeenGame Read(string path)
        {
            var seen = new SeenGame();
            try
            {
                if (!File.Exists(path)) return seen;
                foreach (var raw in File.ReadAllLines(path, Encoding.UTF8))
                {
                    int eq = raw.IndexOf('=');
                    if (eq < 0) continue;
                    string key = raw.Substring(0, eq), value = raw.Substring(eq + 1).Trim();
                    if (key == "game") seen.Game = value;
                    else if (key == "ticks") long.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out seen.Ticks);
                    else if (key == "tries") int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out seen.Tries);
                }
            }
            catch (IOException) { return new SeenGame(); }
            catch (UnauthorizedAccessException) { return new SeenGame(); }
            return seen;
        }

        public void Write(string path)
        {
            string text = "game=" + Game.Replace('\r', ' ').Replace('\n', ' ') + "\n"
                + "ticks=" + Ticks.ToString(CultureInfo.InvariantCulture) + "\n"
                + "tries=" + Tries.ToString(CultureInfo.InvariantCulture) + "\n";
            AtomicFile.Write(path, new UTF8Encoding(false).GetBytes(text));
        }

        // After a safety copy. True: write the file.
        public bool Apply(string game, SweepResult result)
        {
            if (result.Stored || (result.Failed && Tries + 1 >= MaxTries))
            {
                Game = game;
                Ticks = result.Ticks;
                Tries = 0;
                return true;
            }
            if (!result.Failed) return false;
            Tries++;
            return true;
        }

        // After a save of the game: this version was in use at this moment. Only when it is the stored one: while a safety copy
        // is still due, the older version must stay.
        public bool Saved(string game, long ticks)
        {
            if (game.Length == 0 || game != Game || ticks <= Ticks) return false;
            Ticks = ticks;
            return true;
        }
    }
}
