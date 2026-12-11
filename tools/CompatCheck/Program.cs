// Binary compatibility check for the mod DLL against one or more game versions.
//
// A C# build only proves the source compiles against one sts2.dll. The DLL we ship was compiled
// against another version, and it refers to game members by exact signature (name, parameter
// types and return type). If a later game version changes a signature, e.g. a property's type
// from IReadOnlyList<T> to IEnumerable<T>, the build against the new version still succeeds,
// but the shipped DLL fails at run time with MissingMethodException / MissingFieldException.
//
// This tool reads every member reference the mod DLL makes into sts2.dll and checks that each
// one exists with the same signature in every given sts2.dll.
//
// Usage: dotnet run --project tools/CompatCheck -- <mod.dll> <sts2.dll> [<sts2.dll> ...]
// Exit code: 0 = all compatible, 1 = something missing, 2 = bad arguments.

using System.Collections.Immutable;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;

if (args.Length < 2)
{
    Console.Error.WriteLine("usage: CompatCheck <mod.dll> <sts2.dll> [<sts2.dll> ...]");
    return 2;
}

const string GameAssembly = "sts2";
List<MemberUse> uses = ReadGameMemberUses(args[0]);
Console.WriteLine($"{Path.GetFileName(args[0])}: {uses.Count} member references into {GameAssembly}.dll");

int failures = 0;
foreach (string gamePath in args.Skip(1))
{
    GameIndex game = GameIndex.Load(gamePath);
    List<MemberUse> missing = uses.Where(u => !game.Has(u)).ToList();
    Console.WriteLine();
    Console.WriteLine($"== {gamePath}");
    if (missing.Count == 0)
    {
        Console.WriteLine("   OK: every member exists with the same signature.");
        continue;
    }
    failures += missing.Count;
    foreach (MemberUse m in missing)
    {
        string hint = game.SameNameSignatures(m) is { Count: > 0 } other
            ? $"   (this version has: {string.Join(" | ", other)})"
            : game.HasType(m.Type) ? "   (member not found)" : "   (type not found)";
        Console.WriteLine($"   MISSING {m}{Environment.NewLine}  {hint}");
    }
}
return failures == 0 ? 0 : 1;

// ------------------------------------------------------------------------------------------

static List<MemberUse> ReadGameMemberUses(string path)
{
    using var pe = new PEReader(File.OpenRead(path));
    MetadataReader md = pe.GetMetadataReader();
    var provider = new SigProvider(md);
    var result = new HashSet<MemberUse>();
    foreach (MemberReferenceHandle h in md.MemberReferences)
    {
        MemberReference mr = md.GetMemberReference(h);
        string? owner = OwnerTypeName(md, mr.Parent, provider, out string? asm);
        if (owner == null || asm != GameAssembly)
        {
            continue;
        }
        string name = md.GetString(mr.Name);
        string sig = mr.GetKind() == MemberReferenceKind.Field
            ? "field " + mr.DecodeFieldSignature(provider, null)
            : FormatMethod(mr.DecodeMethodSignature(provider, null));
        result.Add(new MemberUse(owner, name, sig));
    }
    return result.OrderBy(u => u.ToString()).ToList();
}

// The type a member reference belongs to, as "Namespace.Type" (generic instances reduced to their
// definition), plus the name of the assembly that defines it.
static string? OwnerTypeName(MetadataReader md, EntityHandle parent, SigProvider provider, out string? asm)
{
    asm = null;
    switch (parent.Kind)
    {
        case HandleKind.TypeReference:
            return TypeRefName(md, (TypeReferenceHandle)parent, out asm);
        case HandleKind.TypeSpecification:
        {
            BlobReader blob = md.GetBlobReader(md.GetTypeSpecification((TypeSpecificationHandle)parent).Signature);
            if (blob.ReadSignatureHeader().RawValue != (byte)SignatureTypeCode.GenericTypeInstance)
            {
                return null;
            }
            blob.Reset();
            blob.ReadByte(); // GENERICINST
            blob.ReadByte(); // CLASS / VALUETYPE
            EntityHandle def = blob.ReadTypeHandle();
            return def.Kind == HandleKind.TypeReference ? TypeRefName(md, (TypeReferenceHandle)def, out asm) : null;
        }
        default:
            return null;
    }
}

static string TypeRefName(MetadataReader md, TypeReferenceHandle h, out string? asm)
{
    TypeReference tr = md.GetTypeReference(h);
    string name = md.GetString(tr.Name);
    if (tr.ResolutionScope.Kind == HandleKind.TypeReference)
    {
        return TypeRefName(md, (TypeReferenceHandle)tr.ResolutionScope, out asm) + "/" + name;
    }
    asm = tr.ResolutionScope.Kind == HandleKind.AssemblyReference
        ? md.GetString(md.GetAssemblyReference((AssemblyReferenceHandle)tr.ResolutionScope).Name)
        : null;
    string ns = md.GetString(tr.Namespace);
    return ns.Length == 0 ? name : ns + "." + name;
}

static string FormatMethod(MethodSignature<string> s) =>
    $"{(s.Header.IsInstance ? "" : "static ")}{s.ReturnType} ({string.Join(", ", s.ParameterTypes)})" +
    (s.GenericParameterCount > 0 ? $" <{s.GenericParameterCount}>" : "");

internal sealed record MemberUse(string Type, string Name, string Signature)
{
    public override string ToString() => $"{Type}::{Name}  {Signature}";
}

/// <summary>All members defined in one sts2.dll, keyed by type, name and signature.</summary>
internal sealed class GameIndex
{
    private readonly HashSet<string> _types = new();
    private readonly HashSet<MemberUse> _members = new();
    private readonly Dictionary<(string, string), List<string>> _byName = new();

    public static GameIndex Load(string path)
    {
        var index = new GameIndex();
        using var pe = new PEReader(File.OpenRead(path));
        MetadataReader md = pe.GetMetadataReader();
        var provider = new SigProvider(md);
        foreach (TypeDefinitionHandle th in md.TypeDefinitions)
        {
            TypeDefinition td = md.GetTypeDefinition(th);
            string type = SigProvider.TypeDefName(md, th);
            index._types.Add(type);
            foreach (MethodDefinitionHandle mh in td.GetMethods())
            {
                MethodDefinition m = md.GetMethodDefinition(mh);
                index.Add(type, md.GetString(m.Name), FormatMethod(m.DecodeSignature(provider, null)));
            }
            foreach (FieldDefinitionHandle fh in td.GetFields())
            {
                FieldDefinition f = md.GetFieldDefinition(fh);
                index.Add(type, md.GetString(f.Name), "field " + f.DecodeSignature(provider, null));
            }
        }
        return index;
    }

    private void Add(string type, string name, string sig)
    {
        _members.Add(new MemberUse(type, name, sig));
        if (!_byName.TryGetValue((type, name), out List<string>? list))
        {
            _byName[(type, name)] = list = new List<string>();
        }
        list.Add(sig);
    }

    public bool Has(MemberUse use) => _members.Contains(use);
    public bool HasType(string type) => _types.Contains(type);
    public List<string> SameNameSignatures(MemberUse use) =>
        _byName.TryGetValue((use.Type, use.Name), out List<string>? l) ? l : new List<string>();

    private static string FormatMethod(MethodSignature<string> s) =>
        $"{(s.Header.IsInstance ? "" : "static ")}{s.ReturnType} ({string.Join(", ", s.ParameterTypes)})" +
        (s.GenericParameterCount > 0 ? $" <{s.GenericParameterCount}>" : "");
}

/// <summary>Turns signature blobs into comparable strings, independent of the assembly they come from.</summary>
internal sealed class SigProvider : ISignatureTypeProvider<string, object?>
{
    private readonly MetadataReader _md;
    public SigProvider(MetadataReader md) => _md = md;

    public static string TypeDefName(MetadataReader md, TypeDefinitionHandle h)
    {
        TypeDefinition td = md.GetTypeDefinition(h);
        string name = md.GetString(td.Name);
        TypeDefinitionHandle declaring = td.GetDeclaringType();
        if (!declaring.IsNil)
        {
            return TypeDefName(md, declaring) + "/" + name;
        }
        string ns = md.GetString(td.Namespace);
        return ns.Length == 0 ? name : ns + "." + name;
    }

    private string TypeRefName(TypeReferenceHandle h)
    {
        TypeReference tr = _md.GetTypeReference(h);
        string name = _md.GetString(tr.Name);
        if (tr.ResolutionScope.Kind == HandleKind.TypeReference)
        {
            return TypeRefName((TypeReferenceHandle)tr.ResolutionScope) + "/" + name;
        }
        string ns = _md.GetString(tr.Namespace);
        return ns.Length == 0 ? name : ns + "." + name;
    }

    public string GetPrimitiveType(PrimitiveTypeCode typeCode) => typeCode.ToString();
    public string GetTypeFromDefinition(MetadataReader reader, TypeDefinitionHandle handle, byte rawTypeKind) => TypeDefName(reader, handle);
    public string GetTypeFromReference(MetadataReader reader, TypeReferenceHandle handle, byte rawTypeKind) => TypeRefName(handle);
    public string GetTypeFromSpecification(MetadataReader reader, object? ctx, TypeSpecificationHandle handle, byte rawTypeKind) =>
        reader.GetTypeSpecification(handle).DecodeSignature(this, ctx);
    public string GetSZArrayType(string elementType) => elementType + "[]";
    public string GetArrayType(string elementType, ArrayShape shape) => elementType + "[" + new string(',', shape.Rank - 1) + "]";
    public string GetByReferenceType(string elementType) => elementType + "&";
    public string GetPointerType(string elementType) => elementType + "*";
    public string GetPinnedType(string elementType) => elementType + " pinned";
    public string GetGenericInstantiation(string genericType, ImmutableArray<string> typeArguments) =>
        genericType + "<" + string.Join(",", typeArguments) + ">";
    public string GetGenericTypeParameter(object? ctx, int index) => "!" + index;
    public string GetGenericMethodParameter(object? ctx, int index) => "!!" + index;
    public string GetFunctionPointerType(MethodSignature<string> signature) => "fnptr";
    public string GetModifiedType(string modifier, string unmodifiedType, bool isRequired) => unmodifiedType;
}
