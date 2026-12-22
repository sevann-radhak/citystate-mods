using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace FireDepartment.Core
{
    /// <summary>Small JSON reader and writer. Numbers are always invariant and round-trip ("R").</summary>
    public static class Json
    {
        /// <summary>Deepest allowed nesting of arrays and objects.</summary>
        public const int MaxDepth = 64;

        private const int HexDigits = 4;
        private const int HexBase = 16;
        private const int ControlLimit = 0x20;

        /// <summary>
        /// Reads JSON text. Gives Dictionary&lt;string, object&gt;, List&lt;object&gt;, string, double, bool or null.
        /// Throws FormatException for bad text, for more than 64 levels and for text after the value.
        /// </summary>
        public static object Parse(string text)
        {
            if (text == null) throw new FormatException("No text.");
            var parser = new Parser(text);
            parser.SkipWhitespace();
            object value = parser.ParseValue(0);
            parser.SkipWhitespace();
            if (!parser.AtEnd) throw new FormatException("Text after the value.");
            return value;
        }

        /// <summary>
        /// Writes a value as JSON. Accepts the types of Parse plus int, long and float. NaN and infinity become null.
        /// Any other type throws ArgumentException.
        /// </summary>
        public static string Write(object value)
        {
            var sb = new StringBuilder();
            WriteValue(sb, value);
            return sb.ToString();
        }

        private static void WriteValue(StringBuilder sb, object value)
        {
            if (value == null)
            {
                sb.Append("null");
                return;
            }
            if (value is string s)
            {
                WriteString(sb, s);
                return;
            }
            if (value is bool b)
            {
                sb.Append(b ? "true" : "false");
                return;
            }
            if (value is double d)
            {
                WriteNumber(sb, d);
                return;
            }
            if (value is float fl)
            {
                if (float.IsNaN(fl) || float.IsInfinity(fl)) sb.Append("null");
                else sb.Append(fl.ToString("R", CultureInfo.InvariantCulture));
                return;
            }
            if (value is int i)
            {
                sb.Append(i.ToString(CultureInfo.InvariantCulture));
                return;
            }
            if (value is long l)
            {
                sb.Append(l.ToString(CultureInfo.InvariantCulture));
                return;
            }
            if (value is IDictionary<string, object> dict)
            {
                sb.Append('{');
                bool first = true;
                foreach (var pair in dict)
                {
                    if (!first) sb.Append(',');
                    first = false;
                    WriteString(sb, pair.Key);
                    sb.Append(':');
                    WriteValue(sb, pair.Value);
                }
                sb.Append('}');
                return;
            }
            if (value is IList<object> list)
            {
                sb.Append('[');
                for (int k = 0; k < list.Count; k++)
                {
                    if (k > 0) sb.Append(',');
                    WriteValue(sb, list[k]);
                }
                sb.Append(']');
                return;
            }
            throw new ArgumentException("Type not supported by Json.Write: " + value.GetType().FullName);
        }

        private static void WriteNumber(StringBuilder sb, double d)
        {
            if (double.IsNaN(d) || double.IsInfinity(d))
            {
                sb.Append("null");
                return;
            }
            sb.Append(d.ToString("R", CultureInfo.InvariantCulture));
        }

        private static void WriteString(StringBuilder sb, string s)
        {
            sb.Append('"');
            foreach (char c in s)
            {
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\b': sb.Append("\\b"); break;
                    case '\f': sb.Append("\\f"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (c < ControlLimit)
                        {
                            sb.Append("\\u");
                            sb.Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                        }
                        else
                        {
                            sb.Append(c);
                        }
                        break;
                }
            }
            sb.Append('"');
        }

        private sealed class Parser
        {
            private readonly string _text;
            private int _pos;

            public Parser(string text)
            {
                _text = text;
                _pos = 0;
            }

            public bool AtEnd => _pos >= _text.Length;

            public void SkipWhitespace()
            {
                while (_pos < _text.Length)
                {
                    char c = _text[_pos];
                    if (c == ' ' || c == '\t' || c == '\n' || c == '\r') _pos++;
                    else break;
                }
            }

            // depth = number of containers around this value
            public object ParseValue(int depth)
            {
                if (AtEnd) throw new FormatException("Unexpected end.");
                char c = _text[_pos];
                switch (c)
                {
                    case '{': return ParseObject(depth + 1);
                    case '[': return ParseArray(depth + 1);
                    case '"': return ParseString();
                    case 't': ExpectWord("true"); return true;
                    case 'f': ExpectWord("false"); return false;
                    case 'n': ExpectWord("null"); return null;
                    default:
                        if (c == '-' || (c >= '0' && c <= '9')) return ParseNumber();
                        throw new FormatException("Unexpected character.");
                }
            }

            private Dictionary<string, object> ParseObject(int level)
            {
                if (level > MaxDepth) throw new FormatException("Too deep.");
                _pos++; // {
                var result = new Dictionary<string, object>();
                SkipWhitespace();
                if (!AtEnd && _text[_pos] == '}')
                {
                    _pos++;
                    return result;
                }
                while (true)
                {
                    SkipWhitespace();
                    if (AtEnd || _text[_pos] != '"') throw new FormatException("Key expected.");
                    string key = ParseString();
                    SkipWhitespace();
                    if (AtEnd || _text[_pos] != ':') throw new FormatException("Colon expected.");
                    _pos++;
                    SkipWhitespace();
                    result[key] = ParseValue(level);
                    SkipWhitespace();
                    if (AtEnd) throw new FormatException("Unexpected end.");
                    if (_text[_pos] == ',')
                    {
                        _pos++;
                        continue;
                    }
                    if (_text[_pos] == '}')
                    {
                        _pos++;
                        return result;
                    }
                    throw new FormatException("Comma or } expected.");
                }
            }

            private List<object> ParseArray(int level)
            {
                if (level > MaxDepth) throw new FormatException("Too deep.");
                _pos++; // [
                var result = new List<object>();
                SkipWhitespace();
                if (!AtEnd && _text[_pos] == ']')
                {
                    _pos++;
                    return result;
                }
                while (true)
                {
                    SkipWhitespace();
                    result.Add(ParseValue(level));
                    SkipWhitespace();
                    if (AtEnd) throw new FormatException("Unexpected end.");
                    if (_text[_pos] == ',')
                    {
                        _pos++;
                        continue;
                    }
                    if (_text[_pos] == ']')
                    {
                        _pos++;
                        return result;
                    }
                    throw new FormatException("Comma or ] expected.");
                }
            }

            private void ExpectWord(string word)
            {
                if (_pos + word.Length > _text.Length || string.CompareOrdinal(_text, _pos, word, 0, word.Length) != 0)
                {
                    throw new FormatException("Bad literal.");
                }
                _pos += word.Length;
            }

            private double ParseNumber()
            {
                int start = _pos;
                if (_text[_pos] == '-') _pos++;
                if (AtEnd) throw new FormatException("Bad number.");
                if (_text[_pos] == '0')
                {
                    _pos++;
                }
                else if (_text[_pos] >= '1' && _text[_pos] <= '9')
                {
                    SkipDigits();
                }
                else
                {
                    throw new FormatException("Bad number.");
                }
                if (!AtEnd && _text[_pos] == '.')
                {
                    _pos++;
                    if (!SkipDigits()) throw new FormatException("Bad number.");
                }
                if (!AtEnd && (_text[_pos] == 'e' || _text[_pos] == 'E'))
                {
                    _pos++;
                    if (!AtEnd && (_text[_pos] == '+' || _text[_pos] == '-')) _pos++;
                    if (!SkipDigits()) throw new FormatException("Bad number.");
                }
                string token = _text.Substring(start, _pos - start);
                return double.Parse(token, NumberStyles.Float, CultureInfo.InvariantCulture);
            }

            // Returns true when at least one digit was read.
            private bool SkipDigits()
            {
                int start = _pos;
                while (!AtEnd && _text[_pos] >= '0' && _text[_pos] <= '9') _pos++;
                return _pos > start;
            }

            private string ParseString()
            {
                _pos++; // opening quote
                var sb = new StringBuilder();
                while (true)
                {
                    if (AtEnd) throw new FormatException("Unterminated string.");
                    char c = _text[_pos++];
                    if (c == '"') return sb.ToString();
                    if (c < ControlLimit) throw new FormatException("Control character in string.");
                    if (c != '\\')
                    {
                        sb.Append(c);
                        continue;
                    }
                    if (AtEnd) throw new FormatException("Unterminated escape.");
                    char e = _text[_pos++];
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
                        case 'u': sb.Append(ReadHex4()); break;
                        default: throw new FormatException("Bad escape.");
                    }
                }
            }

            private char ReadHex4()
            {
                if (_pos + HexDigits > _text.Length) throw new FormatException("Bad \\u escape.");
                int value = 0;
                for (int k = 0; k < HexDigits; k++)
                {
                    int digit = HexValue(_text[_pos++]);
                    if (digit < 0) throw new FormatException("Bad \\u escape.");
                    value = value * HexBase + digit;
                }
                return (char)value;
            }

            private static int HexValue(char c)
            {
                if (c >= '0' && c <= '9') return c - '0';
                if (c >= 'a' && c <= 'f') return c - 'a' + 10;
                if (c >= 'A' && c <= 'F') return c - 'A' + 10;
                return -1;
            }
        }
    }
}
