using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace SaveGuard.Core
{
    public static class BackupFile
    {
        public const string FileName = "save-guard.txt";
        private const string Header = "save-guard 1";
        private static readonly Encoding Utf8 = new UTF8Encoding(false);

        public static void Write(string path, BackupInfo info)
        {
            var sb = new StringBuilder();
            sb.Append(Header).Append('\n');
            Add(sb, "id", info.Id);
            Add(sb, "seq", I(info.Seq));
            Add(sb, "city", info.City);
            Add(sb, "cityName", info.CityName);
            Add(sb, "saveName", info.SaveName);
            Add(sb, "slot", info.Slot);
            Add(sb, "saveTicks", I(info.SaveTicks));
            Add(sb, "createdTicks", I(info.CreatedTicks));
            Add(sb, "kind", KindText(info.Kind));
            Add(sb, "autosave", Flag(info.AutoSave));
            Add(sb, "population", I(info.Population));
            Add(sb, "months", I(info.Months));
            Add(sb, "saveVersion", I(info.SaveVersion));
            Add(sb, "warnings", I(info.Warnings));
            Add(sb, "game", info.Game);
            Add(sb, "keep", Flag(info.Keep));
            Add(sb, "loadedTicks", I(info.LoadedTicks));
            Add(sb, "failedTicks", I(info.FailedTicks));
            Add(sb, "replaced", info.Replaced);
            Add(sb, "beforeGame", info.BeforeGame);
            Add(sb, "modsKnown", Flag(info.ModsKnown));
            if (info.Sweep) Add(sb, "sweep", Flag(info.Sweep));
            foreach (var line in info.UnknownLines) sb.Append(Clean(line)).Append('\n');
            foreach (var line in info.BeforeMods) Add(sb, "beforeMod", line);
            foreach (var ticks in info.RestoredTicks) Add(sb, "restoredTicks", I(ticks));
            foreach (var mod in info.Mods)
            {
                sb.Append("mod=").Append(Clean(mod.Id)).Append('\t').Append(Clean(mod.Title)).Append('\t')
                    .Append(Clean(mod.Version)).Append('\t').Append(Clean(mod.Workshop)).Append('\n');
            }
            foreach (var file in info.Files)
            {
                sb.Append("file=").Append(Clean(file.Hash)).Append('\t').Append(I(file.Size)).Append('\t')
                    .Append(I(file.Time)).Append('\t').Append(Clean(file.Path)).Append('\n');
            }
            AtomicFile.Write(path, Utf8.GetBytes(sb.ToString()));
        }

        public static bool TryRead(string path, out BackupInfo info)
        {
            info = null;
            string text;
            try
            {
                if (!File.Exists(path)) return false;
                text = Utf8.GetString(File.ReadAllBytes(path));
            }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }

            var lines = text.Split('\n');
            if (lines.Length == 0 || lines[0].TrimEnd('\r') != Header) return false;

            var b = new BackupInfo();
            for (int i = 1; i < lines.Length; i++)
            {
                string line = lines[i].TrimEnd('\r');
                if (line.Length == 0) continue;
                int eq = line.IndexOf('=');
                if (eq < 0)
                {
                    b.UnknownLines.Add(line);
                    continue;
                }
                if (!Apply(b, line.Substring(0, eq), line.Substring(eq + 1), line)) return false;
            }
            if (!IsId(b.Id) || !IsFolderName(b.City)) return false;
            if (b.SaveTicks < 0 || b.SaveTicks > DateTime.MaxValue.Ticks) return false;
            info = b;
            return true;
        }

        private static bool Apply(BackupInfo b, string key, string value, string line)
        {
            long n;
            switch (key)
            {
                case "id": b.Id = value; return true;
                case "seq": return Long(value, out b.Seq);
                case "city": b.City = value; return true;
                case "cityName": b.CityName = value; return true;
                case "saveName": b.SaveName = value; return true;
                case "slot": b.Slot = value; return true;
                case "saveTicks": return Long(value, out b.SaveTicks);
                case "createdTicks": return Long(value, out b.CreatedTicks);
                case "kind":
                    if (value == "autosave") b.Kind = BackupKind.Autosave;
                    else if (value == "manual") b.Kind = BackupKind.Manual;
                    else if (value == "opened") b.Kind = BackupKind.Opened;
                    else return false;
                    return true;
                case "autosave": return FlagValue(value, out b.AutoSave);
                case "population": return Int(value, out b.Population);
                case "months": return Int(value, out b.Months);
                case "saveVersion": return Int(value, out b.SaveVersion);
                case "warnings": return Int(value, out b.Warnings);
                case "game": b.Game = value; return true;
                case "keep": return FlagValue(value, out b.Keep);
                case "loadedTicks": return Long(value, out b.LoadedTicks);
                case "failedTicks": return Long(value, out b.FailedTicks);
                case "replaced": b.Replaced = value; return true;
                case "beforeGame": b.BeforeGame = value; return true;
                case "modsKnown": return FlagValue(value, out b.ModsKnown);
                case "sweep": return FlagValue(value, out b.Sweep);
                case "beforeMod": b.BeforeMods.Add(value); return true;
                case "restoredTicks":
                    if (!Long(value, out n)) return false;
                    b.RestoredTicks.Add(n);
                    return true;
                case "mod":
                {
                    var parts = value.Split('\t');
                    if (parts.Length != 4) return false;
                    b.Mods.Add(new ModEntry { Id = parts[0], Title = parts[1], Version = parts[2], Workshop = parts[3] });
                    return true;
                }
                case "file":
                {
                    var parts = value.Split('\t');
                    if (parts.Length != 4) return false;
                    long size, time;
                    if (!Long(parts[1], out size) || !Long(parts[2], out time)) return false;
                    if (!SafeRelativePath(parts[3])) return false;
                    b.Files.Add(new FileEntry { Hash = parts[0], Size = size, Time = time, Path = parts[3] });
                    return true;
                }
                default:
                    b.UnknownLines.Add(line);
                    return true;
            }
        }

        private static void Add(StringBuilder sb, string key, string value)
        {
            sb.Append(key).Append('=').Append(Clean(value)).Append('\n');
        }

        // The id is part of folder names in .staging: only the form of Layout.NewId is safe.
        private static bool IsId(string id)
        {
            if (id.Length != 32) return false;
            foreach (char c in id)
            {
                if (!Uri.IsHexDigit(c)) return false;
            }
            return true;
        }

        private static bool IsFolderName(string name)
        {
            return name.Length > 0 && name != "." && name != ".." && name.IndexOfAny(Path.GetInvalidFileNameChars()) < 0;
        }

        // A backup can come from another person: its paths must stay below the folder (Restore writes to them).
        private static bool SafeRelativePath(string path)
        {
            if (path.Length == 0 || path[0] == '/' || path[0] == '\\' || path.IndexOf(':') >= 0) return false;
            foreach (var segment in path.Split('/', '\\'))
            {
                if (segment == "..") return false;
            }
            return true;
        }

        private static string Clean(string text)
        {
            if (text == null) return "";
            return text.Replace('\r', ' ').Replace('\n', ' ').Replace('\t', ' ');
        }

        private static string I(long value)
        {
            return value.ToString(CultureInfo.InvariantCulture);
        }

        private static string Flag(bool value)
        {
            return value ? "1" : "0";
        }

        private static string KindText(BackupKind kind)
        {
            switch (kind)
            {
                case BackupKind.Autosave: return "autosave";
                case BackupKind.Opened: return "opened";
                default: return "manual";
            }
        }

        private static bool Long(string text, out long value)
        {
            return long.TryParse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out value);
        }

        private static bool Int(string text, out int value)
        {
            return int.TryParse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out value);
        }

        private static bool FlagValue(string text, out bool value)
        {
            value = text == "1";
            return text == "1" || text == "0";
        }
    }
}
