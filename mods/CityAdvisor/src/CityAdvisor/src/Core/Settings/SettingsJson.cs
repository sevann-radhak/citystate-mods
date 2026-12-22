using CityAdvisor.src.Core.Localization;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Text;

namespace CityAdvisor.src.Core.Settings
{
    /// <summary>
    /// Writes and reads settings.json without JsonUtility. The game loads the mod with Assembly.Load(bytes), and JsonUtility does not
    /// write lists of the mod's own classes: 1.5.0 lost transitLayers and fleetLayers that way. Pure code.
    /// The fields are the public instance fields of the object, with their names. Numbers use the invariant culture.
    /// Reading never throws: unknown fields are ignored, missing ones keep their value (the default), and a field of the wrong type
    /// keeps its value too. A text that is not JSON is refused, and the object is not touched.
    /// </summary>
    public static class SettingsJson
    {
        /// <summary>A marker: the value of this field in the file is not usable, so the field keeps its value.</summary>
        private static readonly object Keep = new object();

        // ---------- write ----------

        /// <summary>
        /// The JSON text of an object: its public instance fields, in declaration order. One field per line, as the game wrote the file:
        /// the diagnostics are switched on by hand.
        /// </summary>
        public static string Write(object value)
        {
            StringBuilder b = new();
            Obj(b, value, true);
            return b.ToString();
        }

        private static void Obj(StringBuilder b, object obj, bool lines = false)
        {
            b.Append('{');
            bool first = true;
            foreach (FieldInfo field in Fields(obj.GetType()))
            {
                object v = field.GetValue(obj);
                if (IsUnwritable(v))
                {
                    continue;   // NaN and infinity are left out: the reader then keeps the default
                }
                if (!first)
                {
                    b.Append(',');
                }
                first = false;
                if (lines)
                {
                    b.Append("\n    ");
                }
                Text(b, field.Name);
                b.Append(lines ? ": " : ":");
                Val(b, v);
            }
            b.Append(lines ? "\n}" : "}");
        }

        private static void Val(StringBuilder b, object v)
        {
            switch (v)
            {
                case null: b.Append("null"); break;
                case bool flag: b.Append(flag ? "true" : "false"); break;
                case int i: b.Append(i.ToString(CultureInfo.InvariantCulture)); break;
                case float f: b.Append(f.ToString("R", CultureInfo.InvariantCulture)); break;
                case double d: b.Append(d.ToString("R", CultureInfo.InvariantCulture)); break;
                case string s: Text(b, s); break;
                case IList list:
                    b.Append('[');
                    bool first = true;
                    foreach (object item in list)
                    {
                        if (item == null)
                        {
                            continue;
                        }
                        if (!first)
                        {
                            b.Append(',');
                        }
                        first = false;
                        Val(b, item);
                    }
                    b.Append(']');
                    break;
                default: Obj(b, v); break;
            }
        }

        private static bool IsUnwritable(object v) =>
            (v is float f && (float.IsNaN(f) || float.IsInfinity(f))) || (v is double d && (double.IsNaN(d) || double.IsInfinity(d)));

        private static void Text(StringBuilder b, string value)
        {
            b.Append('"');
            foreach (char c in value ?? "")
            {
                if (c == '"' || c == '\\')
                {
                    b.Append('\\').Append(c);
                }
                else if (c < ' ' || char.IsSurrogate(c))
                {
                    b.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                }
                else
                {
                    b.Append(c);
                }
            }
            b.Append('"');
        }

        // ---------- read ----------

        /// <summary>
        /// Fills <paramref name="target"/> from the text. Returns false, and leaves the target as it is, when the text is not a JSON object.
        /// </summary>
        public static bool TryRead(string text, object target)
        {
            if (target == null)
            {
                return false;
            }

            object root;
            try
            {
                JsonReader reader = new(text ?? "");
                root = reader.ReadValue();
                reader.SkipSpace();
                if (!reader.AtEnd)
                {
                    return false;
                }
            }
            catch (Exception)
            {
                return false;   // Damaged text: FormatException, OverflowException or anything else the reader throws
            }

            if (!(root is Dictionary<string, object> o))
            {
                return false;
            }

            Populate(target, o);
            return true;
        }

        private static void Populate(object target, Dictionary<string, object> o)
        {
            foreach (FieldInfo field in Fields(target.GetType()))
            {
                if (!o.TryGetValue(field.Name, out object raw))
                {
                    continue;   // Missing: the default stays
                }

                object value = Convert(raw, field.FieldType, field.GetValue(target));
                if (value != Keep)
                {
                    field.SetValue(target, value);
                }
            }
        }

        /// <summary>The value of a file field for a field of the given type, or <see cref="Keep"/> when it cannot be used.</summary>
        private static object Convert(object raw, Type type, object current)
        {
            if (type == typeof(bool))
            {
                return raw is bool flag ? (object)flag : Keep;
            }
            if (type == typeof(int))
            {
                return raw is double i && i == Math.Floor(i) && i >= int.MinValue && i <= int.MaxValue ? (object)(int)i : Keep;
            }
            if (type == typeof(float))
            {
                return raw is double f && !double.IsNaN(f) && !double.IsInfinity(f) && Math.Abs(f) <= float.MaxValue ? (object)(float)f : Keep;
            }
            if (type == typeof(double))
            {
                return raw is double d && !double.IsNaN(d) && !double.IsInfinity(d) ? (object)d : Keep;
            }
            if (type == typeof(string))
            {
                return raw == null || raw is string ? raw : Keep;
            }
            if (IsList(type) && raw is List<object> items)
            {
                return ReadList(items, type.GetGenericArguments()[0]);
            }
            if (!type.IsPrimitive && type.IsClass && raw is Dictionary<string, object> nested)
            {
                object obj = current ?? Activator.CreateInstance(type);
                Populate(obj, nested);
                return obj;
            }
            return Keep;
        }

        private static object ReadList(List<object> items, Type elementType)
        {
            Type listType = typeof(List<>).MakeGenericType(elementType);
            IList list = (IList)Activator.CreateInstance(listType);
            foreach (object item in items)
            {
                if (item == null)
                {
                    continue;
                }
                object element = Convert(item, elementType, null);
                if (element != Keep)
                {
                    list.Add(element);
                }
            }
            return list;
        }

        private static bool IsList(Type type) => type.IsGenericType && type.GetGenericTypeDefinition() == typeof(List<>);

        private static FieldInfo[] Fields(Type type) => type.GetFields(BindingFlags.Public | BindingFlags.Instance);
    }
}
