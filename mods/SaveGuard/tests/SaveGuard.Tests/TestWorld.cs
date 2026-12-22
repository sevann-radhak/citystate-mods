using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using SaveGuard.Core;
using Xunit;

namespace SaveGuard.Tests
{
    public sealed class SaveSpec
    {
        public string City = "Test city";
        public string Name = "Test city";
        public long Ticks;
        public bool Auto;
        public int Revision;
        public int Population = 1200;
    }

    public sealed class FakeCodec : ISaveCodec
    {
        private static readonly string[] Keys = { "city", "name", "ticks", "population", "auto" };
        private const string Header = "fakesave 1";

        public bool TryRead(byte[] data, out SaveHead head)
        {
            head = null;
            try
            {
                var d = Parse(data);
                head = new SaveHead
                {
                    CityName = d["city"],
                    SaveName = d["name"],
                    Ticks = long.Parse(d["ticks"], CultureInfo.InvariantCulture),
                    Population = int.Parse(d["population"], CultureInfo.InvariantCulture),
                    Months = 12,
                    SaveVersion = 1,
                    AutoSave = d["auto"] == "1",
                };
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        public byte[] Rewrite(byte[] data, string saveName, long ticks)
        {
            var d = Parse(data);
            d["name"] = saveName;
            d["ticks"] = ticks.ToString(CultureInfo.InvariantCulture);
            d["auto"] = "0";
            return Format(d);
        }

        public static byte[] Build(SaveSpec s)
        {
            var d = new Dictionary<string, string>
            {
                ["city"] = s.City,
                ["name"] = s.Name,
                ["ticks"] = s.Ticks.ToString(CultureInfo.InvariantCulture),
                ["population"] = s.Population.ToString(CultureInfo.InvariantCulture),
                ["auto"] = s.Auto ? "1" : "0",
            };
            return Format(d);
        }

        private static Dictionary<string, string> Parse(byte[] data)
        {
            var lines = Encoding.UTF8.GetString(data).Split('\n');
            if (lines[0].TrimEnd('\r') != Header) throw new FormatException("not a fake save");
            var d = new Dictionary<string, string>();
            foreach (var line in lines.Skip(1))
            {
                var t = line.TrimEnd('\r');
                if (t.Length == 0) continue;
                int eq = t.IndexOf('=');
                d[t.Substring(0, eq)] = t.Substring(eq + 1);
            }
            foreach (var k in Keys)
                if (!d.ContainsKey(k)) throw new FormatException("missing " + k);
            return d;
        }

        private static byte[] Format(Dictionary<string, string> d)
        {
            var sb = new StringBuilder();
            sb.Append(Header).Append('\n');
            foreach (var k in Keys) sb.Append(k).Append('=').Append(d[k]).Append('\n');
            return Encoding.UTF8.GetBytes(sb.ToString());
        }
    }

    // Builds save slots the way the test needs them. The game writes are in GameSimulator.
    public sealed class TestWorld : IDisposable
    {
        public static readonly string[] CoreNames =
            { "misc", "economy", "paths", "buildings", "roads", "intersections", "props", "fences" };
        public const string ModId = "example.mod";

        public readonly string DataRoot;
        public readonly string Saves;
        public readonly string Backups;
        public readonly string Marker;
        public readonly FakeCodec Codec = new FakeCodec();
        public readonly List<string> Messages = new List<string>();
        public DateTime Utc = new DateTime(2026, 12, 22, 7, 10, 33, DateTimeKind.Utc);
        public long FreeBytes = 100L * 1024 * 1024 * 1024;
        public Func<long> FreeNow;
        public Action ClockRead;

        private readonly List<GuardCore> cores = new List<GuardCore>();
        private readonly Dictionary<string, string> baseline = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private bool baselineTaken;
        private bool disposed;

        public TestWorld()
        {
            DataRoot = Path.Combine(Path.GetTempPath(), "SaveGuardTests", Guid.NewGuid().ToString("N"));
            Saves = Path.Combine(DataRoot, "Saves");
            Backups = Path.Combine(DataRoot, "CityBackups");
            Marker = Path.Combine(DataRoot, "ModSettings", ModId, "loading.txt");
            Directory.CreateDirectory(Saves);
        }

        public static long Ticks(int year, int month, int day, int hour, int minute, int second = 0)
        {
            return new DateTime(year, month, day, hour, minute, second, DateTimeKind.Utc).Ticks;
        }

        // Local time of the test PC is UTC-3.
        public static DateTime Local(long ticks)
        {
            return new DateTime(ticks, DateTimeKind.Unspecified).AddHours(-3);
        }

        public static ModEntry Mod(string id, string title, string version)
        {
            return new ModEntry { Id = id, Title = title, Version = version, Workshop = "" };
        }

        public CoreOptions Options()
        {
            return new CoreOptions
            {
                DataRoot = DataRoot,
                MarkerPath = Marker,
                Codec = Codec,
                Log = s => { lock (Messages) Messages.Add(s); },
                UtcNow = () => { ClockRead?.Invoke(); return Utc; },
                ToLocal = Local,
                FreeSpace = path => FreeNow == null ? FreeBytes : FreeNow(),
            };
        }

        // The first call takes the hashes of the save files that exist then (rule R1).
        public GuardCore NewCore()
        {
            if (!baselineTaken)
            {
                foreach (var f in Directory.GetFiles(Saves, "*", SearchOption.AllDirectories))
                    baseline[f] = Sha(f);
                baselineTaken = true;
            }
            var core = new GuardCore(Options());
            cores.Add(core);
            return core;
        }

        // The end of a process that crashes during a load: the lock is free, the marker has no note of a normal quit.
        public void Crash(GuardCore core)
        {
            byte[] marker = File.ReadAllBytes(Marker);
            core.Quit();
            File.WriteAllBytes(Marker, marker);
        }

        // Called by the test when it changes Saves itself (the game's writes): those files are no longer checked.
        public void Forget(string path)
        {
            string full = Path.GetFullPath(path).TrimEnd('\\');
            foreach (var k in baseline.Keys.Where(k => k.Equals(full, StringComparison.OrdinalIgnoreCase)
                || k.StartsWith(full + "\\", StringComparison.OrdinalIgnoreCase)).ToList())
                baseline.Remove(k);
        }

        public string CityDir(string city) => Path.Combine(Saves, city);

        public string SlotDir(string city, string slot) => Path.Combine(Saves, city, slot);

        public GameSimulator Game(string city) => new GameSimulator(this, city);

        public string MakeSave(string city, string slot, long ticks, bool auto = false, string name = "Test city")
        {
            var spec = new SaveSpec { City = city, Name = name, Ticks = ticks, Auto = auto, Revision = 0 };
            string dir = SlotDir(city, slot);
            Game(city).Write(dir, spec, null);
            return dir;
        }

        // A second save: unchanged terrain files are copied from fromDir and keep their write time.
        public string NextSave(string fromDir, string city, string slot, long ticks, int revision, bool auto = false)
        {
            var spec = new SaveSpec { City = city, Name = "Test city", Ticks = ticks, Auto = auto, Revision = revision };
            string dir = SlotDir(city, slot);
            Game(city).Write(dir, spec, fromDir);
            return dir;
        }

        public static List<GuardEvent> Events(GuardCore core)
        {
            var list = new List<GuardEvent>();
            GuardEvent e;
            while (core.TryTakeEvent(out e)) list.Add(e);
            return list;
        }

        public static void Idle(GuardCore core)
        {
            Assert.True(core.WaitIdle(120000), "the worker did not finish its queue in 120 s");
        }

        public static CityView CityOf(GuardCore core, string city)
        {
            return core.View.Cities.FirstOrDefault(c => string.Equals(c.City, city, StringComparison.OrdinalIgnoreCase));
        }

        public static List<BackupInfo> BackupsOf(GuardCore core, string city)
        {
            var c = CityOf(core, city);
            return c == null ? new List<BackupInfo>() : c.Backups.ToList();
        }

        public static BackupInfo Newest(GuardCore core, string city)
        {
            return BackupsOf(core, city).OrderByDescending(b => b.Seq).FirstOrDefault();
        }

        public string[] BackupFolders(string city)
        {
            string dir = Path.Combine(Backups, city);
            return Directory.Exists(dir) ? Directory.GetDirectories(dir) : new string[0];
        }

        public static long Sizes(IEnumerable<string> folders, string file)
        {
            return folders.Select(f => new FileInfo(Path.Combine(f, file))).Where(i => i.Exists).Sum(i => i.Length);
        }

        public static string Sha(string path)
        {
            using (var fs = File.OpenRead(path))
            using (var sha = SHA256.Create())
                return ToHex(sha.ComputeHash(fs));
        }

        public static string Sha(byte[] data)
        {
            using (var sha = SHA256.Create())
                return ToHex(sha.ComputeHash(data));
        }

        public static string ToHex(byte[] hash) => BitConverter.ToString(hash).Replace("-", "").ToLowerInvariant();

        // Relative path (with /) to SHA-256 of every file under folder.
        public static Dictionary<string, string> Tree(string folder)
        {
            var result = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var f in Directory.GetFiles(folder, "*", SearchOption.AllDirectories))
                result[Path.GetRelativePath(folder, f).Replace('\\', '/')] = Sha(f);
            return result;
        }

        public static string DescribeDiff(Dictionary<string, string> expected, Dictionary<string, string> actual)
        {
            var problems = new List<string>();
            foreach (var k in expected.Keys)
            {
                if (!actual.ContainsKey(k)) problems.Add("missing " + k);
                else if (actual[k] != expected[k]) problems.Add("changed " + k);
            }
            foreach (var k in actual.Keys)
                if (!expected.ContainsKey(k)) problems.Add("extra " + k);
            return string.Join("; ", problems.Take(8));
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            foreach (var c in cores)
            {
                try { c.Quit(); } catch (Exception) { }
            }
            var changed = new List<string>();
            foreach (var kv in baseline)
            {
                if (!File.Exists(kv.Key)) changed.Add("missing " + kv.Key);
                else if (Sha(kv.Key) != kv.Value) changed.Add("changed " + kv.Key);
            }
            DeleteFolder(DataRoot);
            if (changed.Count > 0)
                throw new InvalidOperationException("Rule R1 broken, files in Saves were changed: " + string.Join("; ", changed.Take(5)));
        }

        private static void DeleteFolder(string path)
        {
            for (int attempt = 0; attempt < 20 && Directory.Exists(path); attempt++)
            {
                try
                {
                    Directory.Delete(path, true);
                }
                catch (IOException)
                {
                    Thread.Sleep(100);
                }
                catch (UnauthorizedAccessException)
                {
                    Thread.Sleep(100);
                }
            }
        }
    }
}
