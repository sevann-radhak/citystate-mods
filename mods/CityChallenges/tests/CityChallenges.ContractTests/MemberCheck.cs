using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Xunit;

namespace CityChallenges.ContractTests
{
    /// <summary>
    /// Collects the differences between the members the mod uses and the installed game, for one feature of the mod.
    /// Each problem names the feature that stops, the member, and what the game has instead. Verify() fails the test once, at the end.
    /// Types are written as strings: game types by their name (LotData, LotData[], Smoke+PlumeSettings), other types by full name
    /// (System.Single, UnityEngine.Vector3, System.Collections.IEnumerator). Out parameters end with &amp;.
    /// </summary>
    internal sealed class MemberCheck
    {
        private const BindingFlags Declared = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance
            | BindingFlags.Static | BindingFlags.DeclaredOnly;

        private readonly string feature;
        private readonly List<string> problems = new List<string>();

        public MemberCheck(string feature)
        {
            this.feature = feature;
        }

        /// <summary>The type as the test writes it: arrays, generics and out parameters included.</summary>
        public static string Canon(Type t)
        {
            if (t == null)
            {
                return "null";
            }
            if (t.IsByRef)
            {
                return Canon(t.GetElementType()) + "&";
            }
            if (t.IsArray)
            {
                return Canon(t.GetElementType()) + "[]";
            }
            if (t.IsGenericType)
            {
                string name = t.GetGenericTypeDefinition().FullName;
                int tick = name.IndexOf('`');
                if (tick > 0)
                {
                    name = name.Substring(0, tick);
                }
                return name + "<" + string.Join(", ", t.GetGenericArguments().Select(Canon)) + ">";
            }
            return t.FullName;
        }

        private void Problem(string text)
        {
            problems.Add(text);
        }

        /// <summary>Loads a game type. A missing type is a problem; the other checks of that type are then skipped.</summary>
        private Type Load(string typeName)
        {
            Type t = GameAssembly.TypeOf(typeName);
            if (t == null)
            {
                Problem(typeName + " is missing (the game has no type with that name)");
            }
            return t;
        }

        private static string Where(string typeName, string member)
        {
            return typeName + "." + member;
        }

        private static string Access(bool isPublic)
        {
            return isPublic ? "public" : "not public";
        }

        private static string Kind(bool isStatic)
        {
            return isStatic ? "static" : "instance";
        }

        /// <summary>A field: exists, static or instance, public or not, and its type.</summary>
        public void Field(string typeName, string name, string fieldType, bool isStatic, bool isPublic)
        {
            Type t = Load(typeName);
            if (t == null)
            {
                return;
            }
            FieldInfo f = t.GetField(name, Declared);
            if (f == null)
            {
                Problem(Where(typeName, name) + " is missing (expected a " + Kind(isStatic) + " " + Access(isPublic) + " field of type " + fieldType + ")");
                return;
            }
            Compare(Where(typeName, name), "field", f.IsStatic, f.IsPublic, Canon(f.FieldType), isStatic, isPublic, fieldType);
        }

        /// <summary>A constant number with its value.</summary>
        public void Constant(string typeName, string name, long value)
        {
            Type t = Load(typeName);
            if (t == null)
            {
                return;
            }
            FieldInfo f = t.GetField(name, Declared);
            if (f == null || !f.IsLiteral)
            {
                Problem(Where(typeName, name) + " is missing (expected a constant with the value " + value + ")");
                return;
            }
            long real = Convert.ToInt64(f.GetRawConstantValue());
            if (real != value)
            {
                Problem(Where(typeName, name) + " is " + real + ", expected " + value);
            }
        }

        /// <summary>The instance fields of a struct for the graphics card: these names in this order and no more.</summary>
        public void FieldsInOrder(string typeName, params string[] names)
        {
            Type t = Load(typeName);
            if (t == null)
            {
                return;
            }
            string real = string.Join(", ", t.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).Select(f => f.Name));
            string expected = string.Join(", ", names);
            if (real != expected)
            {
                Problem("the fields of " + typeName + " are " + real + ", expected " + expected);
            }
        }

        /// <summary>A property (get-only is allowed when the mod only reads it): exists, static or instance, public getter, and its type.</summary>
        public void Property(string typeName, string name, string propertyType, bool isStatic, bool isPublic)
        {
            Type t = Load(typeName);
            if (t == null)
            {
                return;
            }
            PropertyInfo p = t.GetProperty(name, Declared);
            if (p == null)
            {
                Problem(Where(typeName, name) + " is missing (expected a " + Kind(isStatic) + " " + Access(isPublic) + " property of type " + propertyType + ")");
                return;
            }
            MethodInfo getter = p.GetGetMethod(true);
            bool getterStatic = getter != null && getter.IsStatic;
            bool getterPublic = getter != null && getter.IsPublic;
            Compare(Where(typeName, name), "property", getterStatic, getterPublic, Canon(p.PropertyType), isStatic, isPublic, propertyType);
        }

        /// <summary>An event: exists, static or instance, and its delegate type.</summary>
        public void Event(string typeName, string name, string handlerType, bool isStatic)
        {
            Type t = Load(typeName);
            if (t == null)
            {
                return;
            }
            EventInfo e = t.GetEvent(name, Declared);
            if (e == null)
            {
                Problem(Where(typeName, name) + " is missing (expected a " + Kind(isStatic) + " event of type " + handlerType + ")");
                return;
            }
            MethodInfo adder = e.GetAddMethod(true);
            bool adderStatic = adder != null && adder.IsStatic;
            string real = Canon(e.EventHandlerType);
            if (adderStatic != isStatic)
            {
                Problem(Where(typeName, name) + " is " + Kind(adderStatic) + " in the game, expected " + Kind(isStatic));
            }
            if (real != handlerType)
            {
                Problem(Where(typeName, name) + " event type is " + real + " in the game, expected " + handlerType);
            }
        }

        /// <summary>
        /// A method: exists with exactly these parameter types, static or instance, public or not, and its return type.
        /// The overload is found by its parameter types; when none matches, the message lists the overloads of the game.
        /// </summary>
        public void Method(string typeName, string name, bool isStatic, bool isPublic, string returnType, params string[] parameters)
        {
            Type t = Load(typeName);
            if (t == null)
            {
                return;
            }
            MethodInfo[] named = t.GetMethods(Declared).Where(m => m.Name == name).ToArray();
            string wanted = Where(typeName, name) + "(" + string.Join(", ", parameters) + ")";
            if (named.Length == 0)
            {
                Problem(wanted + " is missing (expected a " + Kind(isStatic) + " " + Access(isPublic) + " method returning " + returnType + ")");
                return;
            }
            MethodInfo match = named.FirstOrDefault(m => m.GetParameters().Select(p => Canon(p.ParameterType)).SequenceEqual(parameters));
            if (match == null)
            {
                string found = string.Join("; ", named.Select(Signature));
                Problem(wanted + " has no overload with these parameter types; the game has: " + found);
                return;
            }
            Compare(wanted, "method", match.IsStatic, match.IsPublic, Canon(match.ReturnType), isStatic, isPublic, returnType);
        }

        /// <summary>The mod finds a patched method by name: exactly one method of that name is declared by the type.</summary>
        public void ExactlyOneOverload(string typeName, string name)
        {
            Type t = Load(typeName);
            if (t == null)
            {
                return;
            }
            int count = t.GetMethods(Declared).Count(m => m.Name == name);
            if (count != 1)
            {
                Problem(Where(typeName, name) + " has " + count + " overloads in the game; the mod finds it by name, so it needs exactly 1");
            }
        }

        /// <summary>An enum member: exists, and has this number.</summary>
        public void EnumValue(string enumName, string member, long value)
        {
            Type t = Load(enumName);
            if (t == null)
            {
                return;
            }
            FieldInfo f = t.GetField(member, BindingFlags.Public | BindingFlags.Static);
            if (f == null)
            {
                Problem(Where(enumName, member) + " is missing (expected the value " + value + ")");
                return;
            }
            long real = Convert.ToInt64(f.GetRawConstantValue());
            if (real != value)
            {
                Problem(Where(enumName, member) + " is " + real + " in the game, expected " + value);
            }
        }

        /// <summary>A type inherits from this base type (for example UnityEngine.ScriptableObject).</summary>
        public void BaseType(string typeName, string baseType)
        {
            Type t = Load(typeName);
            if (t == null)
            {
                return;
            }
            string real = Canon(t.BaseType);
            if (real != baseType)
            {
                Problem(typeName + " derives from " + real + " in the game, expected " + baseType);
            }
        }

        /// <summary>The type is a class (a reference type), not a struct.</summary>
        public void IsClass(string typeName)
        {
            Type t = Load(typeName);
            if (t != null && !t.IsClass)
            {
                Problem(typeName + " is not a class in the game");
            }
        }

        /// <summary>Fails once, at the end, with every problem of this feature.</summary>
        public void Verify()
        {
            Assert.True(problems.Count == 0,
                "Feature stops: " + feature + ". The installed game differs in " + problems.Count + " point(s): " + string.Join(" | ", problems));
        }

        private void Compare(string where, string what, bool realStatic, bool realPublic, string realType, bool wantStatic, bool wantPublic, string wantType)
        {
            if (realStatic != wantStatic)
            {
                Problem(where + " is " + Kind(realStatic) + " in the game, expected " + Kind(wantStatic));
            }
            if (realPublic != wantPublic)
            {
                Problem(where + " is " + Access(realPublic) + " in the game, expected " + Access(wantPublic));
            }
            if (realType != wantType)
            {
                Problem(where + " " + what + " has type " + realType + " in the game, expected " + wantType);
            }
        }

        private static string Signature(MethodInfo m)
        {
            string access = m.IsPublic ? "public" : "private/protected";
            string kind = m.IsStatic ? "static" : "instance";
            return access + " " + kind + " " + Canon(m.ReturnType) + " " + m.Name
                + "(" + string.Join(", ", m.GetParameters().Select(p => Canon(p.ParameterType))) + ")";
        }
    }
}
