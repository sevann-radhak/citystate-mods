using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;

namespace CityAdvisor.ContractTests
{
    /// <summary>
    /// Every game type, field and method that a built mod DLL names, against the game's DLL. This is what the runtime does when a
    /// method of the mod runs for the first time: a member that is gone throws there, not at the load. Both files are read as
    /// data; nothing of them runs.
    /// </summary>
    internal static class ModReferences
    {
        private const string Game = "Assembly-CSharp";

        /// <summary>How many game members the mod names, and the ones the game does not have.</summary>
        public static (int Count, IReadOnlyList<string> Missing) Check(string modPath, string gamePath)
        {
            using PEReader modFile = new(File.OpenRead(modPath));
            using PEReader gameFile = new(File.OpenRead(gamePath));
            MetadataReader mod = modFile.GetMetadataReader();
            MetadataReader game = gameFile.GetMetadataReader();
            Names names = new();

            Dictionary<string, TypeDefinitionHandle> types = new();
            foreach (TypeDefinitionHandle h in game.TypeDefinitions)
            {
                types[names.GetTypeFromDefinition(game, h, 0)] = h;
            }

            int count = 0;
            SortedSet<string> missing = new(StringComparer.Ordinal);
            foreach (TypeReferenceHandle h in mod.TypeReferences)
            {
                if (IsGame(mod, h))
                {
                    count++;
                    string name = names.GetTypeFromReference(mod, h, 0);
                    if (!types.ContainsKey(name))
                    {
                        _ = missing.Add("type " + name);
                    }
                }
            }

            foreach (MemberReferenceHandle h in mod.MemberReferences)
            {
                MemberReference member = mod.GetMemberReference(h);
                if (member.Parent.Kind != HandleKind.TypeReference || !IsGame(mod, (TypeReferenceHandle)member.Parent))
                {
                    continue;
                }

                count++;
                string type = names.GetTypeFromReference(mod, (TypeReferenceHandle)member.Parent, 0);
                string name = mod.GetString(member.Name);
                bool field = member.GetKind() == MemberReferenceKind.Field;
                string signature = field ? member.DecodeFieldSignature(names, null) : Text(member.DecodeMethodSignature(names, null));
                if (types.TryGetValue(type, out TypeDefinitionHandle owner) && !Has(game, types, names, owner, name, field, signature))
                {
                    _ = missing.Add(type + "." + name + " : " + signature);
                }
            }
            return (count, missing.ToList());
        }

        /// <summary>The type or one of its base types in the game has the member with the same signature. A base outside the game counts as found.</summary>
        private static bool Has(MetadataReader game, Dictionary<string, TypeDefinitionHandle> types, Names names, TypeDefinitionHandle owner,
            string name, bool field, string signature)
        {
            while (true)
            {
                TypeDefinition type = game.GetTypeDefinition(owner);
                bool found = field
                    ? type.GetFields().Select(game.GetFieldDefinition).Any(f => game.GetString(f.Name) == name && f.DecodeSignature(names, null) == signature)
                    : type.GetMethods().Select(game.GetMethodDefinition).Any(m => game.GetString(m.Name) == name && Text(m.DecodeSignature(names, null)) == signature);
                if (found)
                {
                    return true;
                }

                if (type.BaseType.IsNil || type.BaseType.Kind != HandleKind.TypeDefinition)
                {
                    // MonoBehaviour and the like: their members are Unity's. System.Object and ValueType have none that a mod names by the game type.
                    return !type.BaseType.IsNil && type.BaseType.Kind == HandleKind.TypeReference
                        && names.GetTypeFromReference(game, (TypeReferenceHandle)type.BaseType, 0).StartsWith("UnityEngine.", StringComparison.Ordinal)
                        && !field && type.GetMethods().Select(game.GetMethodDefinition).All(m => game.GetString(m.Name) != name)
                        && UnityMembers.Contains(name);
                }
                owner = (TypeDefinitionHandle)type.BaseType;
            }
        }

        /// <summary>Members of Unity's own base classes that a compiler can name through a game type.</summary>
        private static readonly HashSet<string> UnityMembers = new()
        {
            "get_transform", "get_gameObject", "get_enabled", "set_enabled", "get_isActiveAndEnabled", "get_name", "set_name", "GetComponent", "GetInstanceID",
        };

        private static string Text(MethodSignature<string> s) => s.ReturnType + " (" + string.Join(", ", s.ParameterTypes) + ")"
            + (s.GenericParameterCount > 0 ? " `" + s.GenericParameterCount : string.Empty);

        private static bool IsGame(MetadataReader reader, TypeReferenceHandle handle)
        {
            EntityHandle scope = reader.GetTypeReference(handle).ResolutionScope;
            while (scope.Kind == HandleKind.TypeReference)
            {
                scope = reader.GetTypeReference((TypeReferenceHandle)scope).ResolutionScope;   // A nested type
            }
            return scope.Kind == HandleKind.AssemblyReference && reader.GetString(reader.GetAssemblyReference((AssemblyReferenceHandle)scope).Name) == Game;
        }

        /// <summary>Type names as text, without the assembly: the mod and the game name the same type through different references.</summary>
        private sealed class Names : ISignatureTypeProvider<string, object>
        {
            public string GetTypeFromDefinition(MetadataReader reader, TypeDefinitionHandle handle, byte rawTypeKind)
            {
                TypeDefinition t = reader.GetTypeDefinition(handle);
                TypeDefinitionHandle outer = t.GetDeclaringType();
                return outer.IsNil ? Full(reader.GetString(t.Namespace), reader.GetString(t.Name))
                    : GetTypeFromDefinition(reader, outer, 0) + "+" + reader.GetString(t.Name);
            }

            public string GetTypeFromReference(MetadataReader reader, TypeReferenceHandle handle, byte rawTypeKind)
            {
                TypeReference t = reader.GetTypeReference(handle);
                return t.ResolutionScope.Kind == HandleKind.TypeReference
                    ? GetTypeFromReference(reader, (TypeReferenceHandle)t.ResolutionScope, 0) + "+" + reader.GetString(t.Name)
                    : Full(reader.GetString(t.Namespace), reader.GetString(t.Name));
            }

            private static string Full(string space, string name) => space.Length == 0 ? name : space + "." + name;

            public string GetTypeFromSpecification(MetadataReader reader, object context, TypeSpecificationHandle handle, byte rawTypeKind)
                => reader.GetTypeSpecification(handle).DecodeSignature(this, context);

            public string GetPrimitiveType(PrimitiveTypeCode typeCode) => typeCode.ToString();

            public string GetSZArrayType(string elementType) => elementType + "[]";

            public string GetArrayType(string elementType, ArrayShape shape) => elementType + "[" + new string(',', shape.Rank - 1) + "]";

            public string GetByReferenceType(string elementType) => elementType + "&";

            public string GetPointerType(string elementType) => elementType + "*";

            public string GetPinnedType(string elementType) => elementType;

            public string GetGenericInstantiation(string genericType, ImmutableArray<string> typeArguments) => genericType + "<" + string.Join(", ", typeArguments) + ">";

            public string GetGenericMethodParameter(object genericContext, int index) => "!!" + index;

            public string GetGenericTypeParameter(object genericContext, int index) => "!" + index;

            public string GetFunctionPointerType(MethodSignature<string> signature) => "fnptr " + Text(signature);

            public string GetModifiedType(string modifier, string unmodifiedType, bool isRequired) => unmodifiedType;   // "in" and "out" marks
        }
    }
}
