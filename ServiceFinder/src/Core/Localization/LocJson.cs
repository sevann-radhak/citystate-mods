using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace ServiceFinder.src.Core.Localization
{
    /// <summary>
    /// Reads a mod Loc file: {"entries":[{"key":"...","text":"..."}, ...]}. Pure code without Unity,
    /// so it is tested. Other properties are ignored. A damaged file throws <see cref="FormatException"/>.
    /// </summary>
    public static class LocJson
    {
        public static Dictionary<string, string> Parse(string json)
        {
            var result = new Dictionary<string, string>(StringComparer.Ordinal);
            var reader = new Reader(json ?? throw new ArgumentNullException(nameof(json)));
            object root = reader.ReadValue();
            reader.SkipSpace();
            if (!reader.AtEnd)
            {
                throw new FormatException("Text after the JSON value at " + reader.Position);
            }

            if (!(root is Dictionary<string, object> obj) || !obj.TryGetValue("entries", out object entries))
            {
                throw new FormatException("No \"entries\" list in the Loc file.");
            }

            if (!(entries is List<object> list))
            {
                throw new FormatException("\"entries\" is not a list.");
            }

            foreach (object item in list)
            {
                if (item is Dictionary<string, object> entry
                    && entry.TryGetValue("key", out object key) && key is string k
                    && entry.TryGetValue("text", out object text) && text is string t)
                {
                    result[k] = t;
                }
            }
            return result;
        }

        /// <summary>A small JSON reader: objects, arrays, strings, numbers, true, false and null.</summary>
        private sealed class Reader
        {
            private readonly string s;
            private int pos;

            public Reader(string text)
            {
                s = text;
                pos = 0;
                if (s.Length > 0 && s[0] == '﻿') { pos = 1; }   // Byte order mark
            }

            public int Position => pos;
            public bool AtEnd => pos >= s.Length;

            public void SkipSpace()
            {
                while (pos < s.Length && char.IsWhiteSpace(s[pos])) { pos++; }
            }

            public object ReadValue()
            {
                SkipSpace();
                if (AtEnd) { throw new FormatException("Unexpected end of JSON."); }

                char c = s[pos];
                switch (c)
                {
                    case '{': return ReadObject();
                    case '[': return ReadArray();
                    case '"': return ReadString();
                    case 't': Expect("true"); return true;
                    case 'f': Expect("false"); return false;
                    case 'n': Expect("null"); return null;
                    default: return ReadNumber();
                }
            }

            private Dictionary<string, object> ReadObject()
            {
                var obj = new Dictionary<string, object>(StringComparer.Ordinal);
                pos++;   // {
                SkipSpace();
                if (Take('}')) { return obj; }

                while (true)
                {
                    SkipSpace();
                    if (AtEnd || s[pos] != '"') { throw new FormatException("Property name expected at " + pos); }
                    string name = ReadString();
                    SkipSpace();
                    if (!Take(':')) { throw new FormatException("':' expected at " + pos); }
                    obj[name] = ReadValue();
                    SkipSpace();
                    if (Take(',')) { continue; }
                    if (Take('}')) { return obj; }
                    throw new FormatException("',' or '}' expected at " + pos);
                }
            }

            private List<object> ReadArray()
            {
                var list = new List<object>();
                pos++;   // [
                SkipSpace();
                if (Take(']')) { return list; }

                while (true)
                {
                    list.Add(ReadValue());
                    SkipSpace();
                    if (Take(',')) { continue; }
                    if (Take(']')) { return list; }
                    throw new FormatException("',' or ']' expected at " + pos);
                }
            }

            private string ReadString()
            {
                pos++;   // opening quote
                var sb = new StringBuilder();
                while (true)
                {
                    if (AtEnd) { throw new FormatException("Unterminated string."); }
                    char c = s[pos++];
                    if (c == '"') { return sb.ToString(); }
                    if (c != '\\') { sb.Append(c); continue; }

                    if (AtEnd) { throw new FormatException("Unterminated escape."); }
                    char e = s[pos++];
                    switch (e)
                    {
                        case '"': sb.Append('"'); break;
                        case '\\': sb.Append('\\'); break;
                        case '/': sb.Append('/'); break;
                        case 'b': sb.Append('\b'); break;
                        case 'f': sb.Append('\f'); break;
                        case 'n': sb.Append('\n'); break;
                        case 'r': sb.Append('\r'); break;
                        case 't': sb.Append('\t'); break;
                        case 'u':
                            if (pos + 4 > s.Length) { throw new FormatException("Bad \\u escape."); }
                            sb.Append((char)int.Parse(s.Substring(pos, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture));
                            pos += 4;
                            break;
                        default: throw new FormatException("Bad escape \\" + e + " at " + pos);
                    }
                }
            }

            private double ReadNumber()
            {
                int start = pos;
                while (pos < s.Length && "+-0123456789.eE".IndexOf(s[pos]) >= 0) { pos++; }
                if (start == pos) { throw new FormatException("Value expected at " + pos); }
                return double.Parse(s.Substring(start, pos - start), NumberStyles.Float, CultureInfo.InvariantCulture);
            }

            private void Expect(string word)
            {
                if (string.CompareOrdinal(s, pos, word, 0, word.Length) != 0) { throw new FormatException(word + " expected at " + pos); }
                pos += word.Length;
            }

            private bool Take(char c)
            {
                if (pos < s.Length && s[pos] == c) { pos++; return true; }
                return false;
            }
        }
    }
}
