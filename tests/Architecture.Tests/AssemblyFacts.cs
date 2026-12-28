using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;

namespace Architecture.Tests;

/// <summary>What a compiled library declares and uses, read from the file itself.</summary>
internal sealed class AssemblyFacts
{
    private AssemblyFacts(string path)
    {
        using var file = new PEReader(File.OpenRead(path));
        var reader = file.GetMetadataReader();

        Name = reader.GetString(reader.GetAssemblyDefinition().Name);
        References = [.. reader.AssemblyReferences.Select(r => reader.GetString(reader.GetAssemblyReference(r).Name))];
        UsedTypes = [.. reader.TypeReferences.Select(t => FullName(reader, reader.GetTypeReference(t)))];
        UsedMembers = [.. reader.MemberReferences.Select(m => MemberName(reader, reader.GetMemberReference(m))).OfType<string>()];
        DeclaredNames = [.. ReadDeclaredNames(reader)];
        Texts = [.. ReadTexts(reader)];
        SignatureTypes = ReadSignatureTypes(reader);
    }

    public string Name { get; }

    public IReadOnlyList<string> References { get; }

    public IReadOnlyList<string> UsedTypes { get; }

    public IReadOnlyList<string> UsedMembers { get; }

    public IReadOnlyList<string> DeclaredNames { get; }

    public IReadOnlyList<string> Texts { get; }

    /// <summary>Types of fields, parameters, results and local variables, also of the members it calls.</summary>
    public IReadOnlySet<string> SignatureTypes { get; }

    public static AssemblyFacts Read(string path) => new(path);

    public static IReadOnlyList<AssemblyFacts> ReadAll(string namePattern) =>
        [.. Directory.EnumerateFiles(AppContext.BaseDirectory, namePattern).Order().Select(Read)];

    private static string FullName(MetadataReader reader, TypeReference type) =>
        $"{reader.GetString(type.Namespace)}.{reader.GetString(type.Name)}";

    private static string? MemberName(MetadataReader reader, MemberReference member) =>
        member.Parent.Kind == HandleKind.TypeReference
            ? $"{FullName(reader, reader.GetTypeReference((TypeReferenceHandle)member.Parent))}.{reader.GetString(member.Name)}"
            : null;

    private static IEnumerable<string> ReadDeclaredNames(MetadataReader reader)
    {
        foreach (var type in reader.TypeDefinitions.Select(reader.GetTypeDefinition))
        {
            yield return reader.GetString(type.Namespace);
            yield return reader.GetString(type.Name);
        }

        foreach (var method in reader.MethodDefinitions) yield return reader.GetString(reader.GetMethodDefinition(method).Name);
        foreach (var field in reader.FieldDefinitions) yield return reader.GetString(reader.GetFieldDefinition(field).Name);
        foreach (var property in reader.PropertyDefinitions) yield return reader.GetString(reader.GetPropertyDefinition(property).Name);
        for (var row = 1; row <= reader.GetTableRowCount(TableIndex.Param); row++)
            yield return reader.GetString(reader.GetParameter(MetadataTokens.ParameterHandle(row)).Name);
    }

    private static IEnumerable<string> ReadTexts(MetadataReader reader)
    {
        for (var text = MetadataTokens.UserStringHandle(1); !text.IsNil; text = reader.GetNextHandle(text))
        {
            if (MetadataTokens.GetHeapOffset(text) >= reader.GetHeapSize(HeapIndex.UserString)) yield break;
            yield return reader.GetUserString(text);
        }
    }

    private static HashSet<string> ReadSignatureTypes(MetadataReader reader)
    {
        var names = new SignatureNames();
        foreach (var method in reader.MethodDefinitions) reader.GetMethodDefinition(method).DecodeSignature(names, null);
        foreach (var field in reader.FieldDefinitions) reader.GetFieldDefinition(field).DecodeSignature(names, null);
        foreach (var member in reader.MemberReferences.Select(reader.GetMemberReference))
        {
            if (member.GetKind() == MemberReferenceKind.Method) member.DecodeMethodSignature(names, null);
            else member.DecodeFieldSignature(names, null);
        }

        for (var row = 1; row <= reader.GetTableRowCount(TableIndex.StandAloneSig); row++)
        {
            var signature = reader.GetStandaloneSignature(MetadataTokens.StandaloneSignatureHandle(row));
            if (signature.GetKind() == StandaloneSignatureKind.LocalVariables) signature.DecodeLocalSignature(names, null);
        }

        return names.Primitives;
    }
}
