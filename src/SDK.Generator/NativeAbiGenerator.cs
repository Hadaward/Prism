using System.Globalization;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Prism.SDK.Generator;

/// <summary>
/// Command-line code generator that creates Prism native ABI source files from exported API metadata.
/// </summary>
public static class NativeAbiGenerator
{
    private const string ExportNativeAttributeName = "Prism.SDK.Native.ExportNativeAttribute";
    private const string NativeTypeIdAttributeName = "Prism.SDK.Native.NativeTypeIdAttribute";

    /// <summary>
    /// Runs ABI generation for runtime or plugin projects.
    /// </summary>
    /// <param name="args">Command-line arguments that describe output paths, references, and source files.</param>
    /// <returns><c>0</c> when generation succeeds; otherwise <c>1</c> when an error is reported.</returns>
    public static int Main(string[] args)
    {
        try
        {
            var options = CodegenOptions.Parse(args);
            var references = options.References
                .Where(File.Exists)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Select(path => MetadataReference.CreateFromFile(Path.GetFullPath(path)))
                .Cast<MetadataReference>()
                .ToArray();

            var syntaxTrees = options.Sources
                .Where(File.Exists)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Select(path => CSharpSyntaxTree.ParseText(File.ReadAllText(path), path: Path.GetFullPath(path)))
                .ToArray();

            var compilation = CSharpCompilation.Create(
                assemblyName: "Prism.NativeAbi.Codegen",
                syntaxTrees: syntaxTrees,
                references: references,
                options: new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

            var model = AbiModel.Build(compilation);
            var output = AbiEmitter.Emit(model);

            var outputPath = Path.GetFullPath(options.OutputPath);
            Directory.CreateDirectory(Path.GetDirectoryName(outputPath)!);
            File.WriteAllText(outputPath, output, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
            Console.WriteLine($"Generated Prism Native ABI: {outputPath}");

            if (!string.IsNullOrWhiteSpace(options.PluginOutputPath))
            {
                var pluginModel = PluginModel.Build(compilation);
                var pluginOutput = PluginEmitter.Emit(pluginModel, model);
                var pluginOutputPath = Path.GetFullPath(options.PluginOutputPath!);
                Directory.CreateDirectory(Path.GetDirectoryName(pluginOutputPath)!);
                File.WriteAllText(pluginOutputPath, pluginOutput, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
                Console.WriteLine($"Generated Prism Plugin ABI: {pluginOutputPath}");
            }

            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine(ex);
            return 1;
        }
    }

    /// <summary>
    /// Stores parsed command-line options for one generator invocation.
    /// </summary>
    /// <param name="OutputPath">The runtime ABI output file path.</param>
    /// <param name="PluginOutputPath">The optional plugin ABI output file path.</param>
    /// <param name="References">Assembly references used to build the Roslyn compilation.</param>
    /// <param name="Sources">Source files used to build plugin-specific metadata.</param>
    private sealed record CodegenOptions(string OutputPath, string? PluginOutputPath, IReadOnlyList<string> References, IReadOnlyList<string> Sources)
    {
        /// <summary>
        /// Parses command-line arguments accepted by the generator.
        /// </summary>
        /// <param name="args">The raw command-line arguments.</param>
        /// <returns>The parsed generator options.</returns>
        /// <exception cref="ArgumentException">Thrown when required options are missing or an option is unknown.</exception>
        public static CodegenOptions Parse(string[] args)
        {
            string? output = null;
            string? pluginOutput = null;
            var references = new List<string>();
            var sources = new List<string>();

            for (var i = 0; i < args.Length; i++)
            {
                var arg = args[i];
                switch (arg)
                {
                    case "--output" when i + 1 < args.Length:
                        output = args[++i];
                        break;
                    case "--plugin-output" when i + 1 < args.Length:
                        pluginOutput = args[++i];
                        break;
                    case "--source" when i + 1 < args.Length:
                        sources.Add(args[++i]);
                        break;
                    case "--reference" when i + 1 < args.Length:
                        references.Add(args[++i]);
                        break;
                    case "--reference:" when i + 1 < args.Length:
                        references.Add(args[++i]);
                        break;
                    default:
                        if (arg.StartsWith("--reference:", StringComparison.Ordinal))
                        {
                            references.Add(arg["--reference:".Length..]);
                        }
                        else if (arg.StartsWith("/reference:", StringComparison.OrdinalIgnoreCase))
                        {
                            references.Add(arg["/reference:".Length..]);
                        }
                        else if (arg.StartsWith("-r:", StringComparison.OrdinalIgnoreCase))
                        {
                            references.Add(arg["-r:".Length..]);
                        }
                        else if (arg.StartsWith("--source:", StringComparison.OrdinalIgnoreCase))
                        {
                            sources.Add(arg["--source:".Length..]);
                        }
                        else
                        {
                            throw new ArgumentException($"Unknown argument: {arg}");
                        }
                        break;
                }
            }

            if (string.IsNullOrWhiteSpace(output))
            {
                throw new ArgumentException("Missing required --output <path> argument.");
            }

            return new CodegenOptions(output, pluginOutput, references, sources);
        }
    }

    private sealed record AbiModel(IReadOnlyList<AbiType> Types)
    {
        public static AbiModel Build(Compilation compilation)
        {
            var types = new Dictionary<string, AbiType>(StringComparer.Ordinal);
            AddTypesFromAssembly(compilation.Assembly, types);

            foreach (var reference in compilation.References)
            {
                if (compilation.GetAssemblyOrModuleSymbol(reference) is IAssemblySymbol assembly)
                {
                    AddTypesFromAssembly(assembly, types);
                }
            }

            return new AbiModel([.. types.Values.OrderBy(t => t.MetadataName, StringComparer.Ordinal)]);
        }

        private static void AddTypesFromAssembly(IAssemblySymbol assembly, Dictionary<string, AbiType> types)
        {
            Walk(assembly.GlobalNamespace, types);
        }

        private static void Walk(INamespaceOrTypeSymbol symbol, Dictionary<string, AbiType> types)
        {
            foreach (var member in symbol.GetMembers())
            {
                switch (member)
                {
                    case INamespaceOrTypeSymbol nested:
                        Walk(nested, types);
                        break;
                }
            }

            if (symbol is INamedTypeSymbol type && HasExportNative(type))
            {
                var metadataName = SymbolName(type);
                types[metadataName] = AbiType.From(type);
            }
        }
    }

    private sealed record AbiType(
        string MetadataName,
        string DisplayName,
        string TypeKind,
        string FullyQualifiedName,
        bool IsInterface,
        bool IsAbstract,
        ulong TypeId,
        IReadOnlyList<AbiMember> Members)
    {
        public static AbiType From(INamedTypeSymbol type)
        {
            var metadataName = SymbolName(type);
            var members = new List<AbiMember>();

            foreach (var member in type.GetMembers().OrderBy(m => m.MetadataName, StringComparer.Ordinal))
            {
                if (!ShouldExportMember(member))
                {
                    continue;
                }

                if (member is IPropertySymbol property)
                {
                    members.Add(AbiMember.FromProperty(type, property));
                }
                else if (member is IMethodSymbol method)
                {
                    members.Add(AbiMember.FromMethod(type, method));
                }
            }

            if (type.TypeKind == Microsoft.CodeAnalysis.TypeKind.Class && !type.IsAbstract)
            {
                AddExportedInterfaceMemberAliases(type, members);
            }

            var uniqueMembers = MakeConstantNamesUnique(members);

            return new AbiType(
                metadataName,
                type.ToDisplayString(SymbolDisplayFormat.CSharpErrorMessageFormat),
                type.TypeKind.ToString(),
                type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat),
                type.TypeKind == Microsoft.CodeAnalysis.TypeKind.Interface,
                type.IsAbstract,
                GetStableId(type, metadataName),
                uniqueMembers);
        }

        private static void AddExportedInterfaceMemberAliases(INamedTypeSymbol type, List<AbiMember> members)
        {
            var existingIds = new HashSet<ulong>(members.Select(m => m.MemberId));

            foreach (var iface in type.AllInterfaces.OrderBy(i => SymbolName(i), StringComparer.Ordinal))
            {
                if (!HasExportNative(iface))
                {
                    continue;
                }

                foreach (var member in iface.GetMembers().OrderBy(m => m.MetadataName, StringComparer.Ordinal))
                {
                    if (!ShouldExportMember(member))
                    {
                        continue;
                    }

                    if (member is IPropertySymbol interfaceProperty)
                    {
                        if (type.FindImplementationForInterfaceMember(interfaceProperty) is not IPropertySymbol implementation || !ShouldExportMember(implementation))
                        {
                            continue;
                        }

                        var alias = AbiMember.FromProperty(iface, interfaceProperty) with
                        {
                            ManagedName = implementation.Name
                        };

                        if (existingIds.Add(alias.MemberId))
                        {
                            members.Add(alias);
                        }
                    }
                    else if (member is IMethodSymbol interfaceMethod)
                    {
                        if (type.FindImplementationForInterfaceMember(interfaceMethod) is not IMethodSymbol implementation || !ShouldExportMember(implementation))
                        {
                            continue;
                        }

                        var alias = AbiMember.FromMethod(iface, interfaceMethod) with
                        {
                            ManagedName = implementation.Name
                        };

                        if (existingIds.Add(alias.MemberId))
                        {
                            members.Add(alias);
                        }
                    }
                }
            }
        }

        private static bool ShouldExportMember(ISymbol member)
        {
            if (member.IsStatic || member.DeclaredAccessibility != Accessibility.Public || member.IsImplicitlyDeclared)
            {
                return false;
            }

            return member switch
            {
                IPropertySymbol property => !property.IsIndexer && property.GetMethod is not null,
                IMethodSymbol method => method.MethodKind == MethodKind.Ordinary && IsStableAbiMethodName(method.Name),
                _ => false
            };
        }

        private static bool IsStableAbiMethodName(string name) =>
            name.Length > 0 && name[0] != '<' && !name.Contains('$');

        private static IReadOnlyList<AbiMember> MakeConstantNamesUnique(IReadOnlyList<AbiMember> members)
        {
            var used = new HashSet<string>(StringComparer.Ordinal);
            var result = new AbiMember[members.Count];

            for (var i = 0; i < members.Count; i++)
            {
                var member = members[i];
                var baseName = Identifier(member.MetadataName) + "Id";
                var name = baseName;

                if (!used.Add(name))
                {
                    name = $"{baseName}_{member.MemberId:X16}";
                    var suffix = 1;
                    while (!used.Add(name))
                    {
                        name = $"{baseName}_{member.MemberId:X16}_{suffix++}";
                    }
                }

                result[i] = member with { ConstantName = name };
            }

            return result;
        }
    }

    private sealed record AbiMember(
        string MetadataName,
        string DisplayName,
        string Kind,
        ulong MemberId,
        string? ManagedName,
        string ConstantName,
        string ReturnType,
        string ReturnKind,
        ulong ReturnTypeId,
        int GenericParameterCount,
        IReadOnlyList<AbiParameter> Parameters)
    {
        public static AbiMember FromProperty(INamedTypeSymbol owner, IPropertySymbol property)
        {
            var name = owner.ToDisplayString(SymbolDisplayFormat.CSharpErrorMessageFormat) + "." + property.Name;
            return new AbiMember(
                property.MetadataName,
                property.ToDisplayString(SymbolDisplayFormat.CSharpErrorMessageFormat),
                "Property",
                GetStableId(property, name),
                property.Name,
                string.Empty,
                property.Type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat),
                MarshalKind(property.Type),
                NativeTypeIdOrZero(property.Type),
                0,
                []);
        }

        public static AbiMember FromMethod(INamedTypeSymbol owner, IMethodSymbol method)
        {
            var name = owner.ToDisplayString(SymbolDisplayFormat.CSharpErrorMessageFormat) + "." + method.ToDisplayString(SymbolDisplayFormat.CSharpErrorMessageFormat);
            return new AbiMember(
                method.MetadataName,
                method.ToDisplayString(SymbolDisplayFormat.CSharpErrorMessageFormat),
                "Method",
                GetStableId(method, name),
                method.Name,
                string.Empty,
                method.ReturnType.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat),
                MarshalKind(method.ReturnType),
                NativeTypeIdOrZero(method.ReturnType),
                method.TypeParameters.Length,
                [.. method.Parameters.Select(p => AbiParameter.From(p))]);
        }
    }

    private sealed record AbiParameter(string Name, string Type, string Kind, ulong TypeId, bool IsOut, bool IsRef)
    {
        public static AbiParameter From(IParameterSymbol parameter) =>
            new(
                parameter.Name,
                parameter.Type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat),
                MarshalKind(parameter.Type),
                NativeTypeIdOrZero(parameter.Type),
                parameter.RefKind == RefKind.Out,
                parameter.RefKind is RefKind.Ref or RefKind.In or RefKind.Out);
    }

    private static bool HasExportNative(ISymbol symbol) =>
        symbol.GetAttributes().Any(a => a.AttributeClass?.ToDisplayString() == ExportNativeAttributeName);

    private static ulong NativeTypeIdOrZero(ITypeSymbol type)
    {
        if (type is INamedTypeSymbol named && HasExportNative(named))
        {
            return GetStableId(named, SymbolName(named));
        }

        return 0UL;
    }

    private static string SymbolName(INamedTypeSymbol type) =>
        type.ToDisplayString(SymbolDisplayFormat.CSharpErrorMessageFormat);

    private static ulong GetStableId(ISymbol symbol, string fallbackName)
    {
        foreach (var attr in symbol.GetAttributes())
        {
            if (attr.AttributeClass?.ToDisplayString() != NativeTypeIdAttributeName)
            {
                continue;
            }

            if (attr.ConstructorArguments.Length == 1)
            {
                var value = attr.ConstructorArguments[0].Value;
                if (value is ulong u64)
                {
                    return u64;
                }

                if (value is long i64)
                {
                    return unchecked((ulong)i64);
                }

                if (value is string text)
                {
                    return ParseId(text);
                }
            }
        }

        return Fnv1A64(fallbackName);
    }

    private static ulong ParseId(string value) =>
        value.StartsWith("0x", StringComparison.OrdinalIgnoreCase)
            ? ulong.Parse(value[2..], NumberStyles.HexNumber, CultureInfo.InvariantCulture)
            : ulong.Parse(value, CultureInfo.InvariantCulture);

    private static ulong Fnv1A64(string text)
    {
        const ulong offset = 14695981039346656037UL;
        const ulong prime = 1099511628211UL;
        var hash = offset;
        foreach (var ch in Encoding.UTF8.GetBytes(text))
        {
            hash ^= ch;
            hash *= prime;
        }
        return hash;
    }

    private static string MarshalKind(ITypeSymbol type)
    {
        if (type.SpecialType == SpecialType.System_Void)
        {
            return "Void";
        }

        if (type.SpecialType == SpecialType.System_Boolean)
        {
            return "Bool";
        }

        if (type.SpecialType == SpecialType.System_Byte)
        {
            return "U8";
        }

        if (type.SpecialType == SpecialType.System_SByte)
        {
            return "I8";
        }

        if (type.SpecialType == SpecialType.System_Int16)
        {
            return "I16";
        }

        if (type.SpecialType == SpecialType.System_UInt16)
        {
            return "U16";
        }

        if (type.SpecialType == SpecialType.System_Int32)
        {
            return "I32";
        }

        if (type.SpecialType == SpecialType.System_UInt32)
        {
            return "U32";
        }

        if (type.SpecialType == SpecialType.System_Int64)
        {
            return "I64";
        }

        if (type.SpecialType == SpecialType.System_UInt64)
        {
            return "U64";
        }

        if (type.SpecialType == SpecialType.System_Single)
        {
            return "F32";
        }

        if (type.SpecialType == SpecialType.System_Double)
        {
            return "F64";
        }

        if (type.SpecialType == SpecialType.System_String)
        {
            return "Utf8String";
        }

        if (type.TypeKind == TypeKind.TypeParameter)
        {
            return "TypeParameter";
        }

        if (type is INamedTypeSymbol { Name: "Version", ContainingNamespace.Name: "System" })
        {
            return "Utf8String";
        }

        return "Object";
    }

    private static string Identifier(string value)
    {
        var sb = new StringBuilder(value.Length + 8);
        foreach (var ch in value)
        {
            sb.Append(char.IsLetterOrDigit(ch) ? ch : '_');
        }

        if (sb.Length == 0 || char.IsDigit(sb[0]))
        {
            sb.Insert(0, '_');
        }

        return sb.ToString();
    }


    private sealed record PluginModel(IReadOnlyList<PluginModule> Modules)
    {
        public static PluginModel Build(Compilation compilation)
        {
            var modules = new List<PluginModule>();
            foreach (var tree in compilation.SyntaxTrees)
            {
                var model = compilation.GetSemanticModel(tree);
                var root = tree.GetRoot();
                foreach (var declaration in root.DescendantNodes().OfType<Microsoft.CodeAnalysis.CSharp.Syntax.ClassDeclarationSyntax>())
                {
                    if (model.GetDeclaredSymbol(declaration) is not INamedTypeSymbol type)
                    {
                        continue;
                    }

                    if (type.IsAbstract || type.TypeKind != Microsoft.CodeAnalysis.TypeKind.Class)
                    {
                        continue;
                    }

                    if (!InheritsFrom(type, "Prism.Core.Module.BaseModule"))
                    {
                        continue;
                    }

                    var metadataName = SymbolName(type);
                    modules.Add(new PluginModule(
                        metadataName,
                        type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat),
                        Identifier(metadataName),
                        GetStableId(type, metadataName)));
                }
            }

            return new PluginModel([.. modules.OrderBy(m => m.MetadataName, StringComparer.Ordinal)]);
        }

        private static bool InheritsFrom(INamedTypeSymbol type, string metadataName)
        {
            for (var current = type.BaseType; current is not null; current = current.BaseType)
            {
                if (current.ToDisplayString(SymbolDisplayFormat.CSharpErrorMessageFormat) == metadataName)
                {
                    return true;
                }
            }

            return false;
        }
    }

    private sealed record PluginModule(string MetadataName, string FullyQualifiedName, string Identifier, ulong TypeId);

    private static class PluginEmitter
    {
        public static string Emit(PluginModel model, AbiModel abiModel)
        {
            var sb = new StringBuilder();
            sb.AppendLine("// <auto-generated />");
            sb.AppendLine("#nullable enable");
            sb.AppendLine("#pragma warning disable CS1591, CS8981");
            sb.AppendLine("using System;");
            sb.AppendLine("using System.Runtime.CompilerServices;");
            sb.AppendLine("using System.Runtime.InteropServices;");
            sb.AppendLine("using System.Text;");
            sb.AppendLine("using Prism.Core.Module;");
            sb.AppendLine("using Prism.Core.Service;");
            sb.AppendLine("using Prism.Logger;");
            sb.AppendLine();
            sb.AppendLine("namespace Prism.Plugin.Interop;");
            sb.AppendLine();
            EmitSharedPluginTypes(sb, abiModel);
            EmitPluginRegistry(sb, model);
            return sb.ToString();
        }

        private static void EmitSharedPluginTypes(StringBuilder sb, AbiModel abiModel)
        {
            sb.AppendLine("public enum PrismAbiValueKind : int { Void = 0, Bool = 1, I8 = 2, U8 = 3, I16 = 4, U16 = 5, I32 = 6, U32 = 7, I64 = 8, U64 = 9, F32 = 10, F64 = 11, Utf8String = 12, Object = 13, TypeId = 14, Pointer = 15 }");
            sb.AppendLine("public enum PrismAbiStatus : int { Ok = 0, Error = 1, NotSupported = 2, InvalidArgument = 3, MissingType = 4 }");
            sb.AppendLine("public readonly unsafe struct PrismAbiString { public readonly byte* Data; public readonly int Length; public PrismAbiString(byte* data, int length) { Data = data; Length = length; } }");
            sb.AppendLine("public readonly unsafe struct PrismAbiObject { public readonly ulong TypeId; public readonly nint Handle; public readonly nint VTable; public PrismAbiObject(ulong typeId, nint handle, nint vtable) { TypeId = typeId; Handle = handle; VTable = vtable; } }");
            sb.AppendLine("[StructLayout(LayoutKind.Explicit)] public unsafe struct PrismAbiValue { [FieldOffset(0)] public PrismAbiValueKind Kind; [FieldOffset(8)] public long I64; [FieldOffset(8)] public ulong U64; [FieldOffset(8)] public double F64; [FieldOffset(8)] public nint Pointer; [FieldOffset(8)] public PrismAbiString String; [FieldOffset(8)] public PrismAbiObject Object; }");
            sb.AppendLine("public unsafe struct PrismAbiCallResult { public PrismAbiStatus Status; public PrismAbiValue Value; public PrismAbiString Error; public static PrismAbiCallResult Ok(PrismAbiValue value = default) => new() { Status = PrismAbiStatus.Ok, Value = value }; public static PrismAbiCallResult Fail(PrismAbiStatus status, string message) => new() { Status = status, Error = PrismPluginNativeAbi.StringToNative(message) }; }");
            sb.AppendLine("public unsafe struct PrismAbiVTable { public delegate* unmanaged<nint, ulong, PrismAbiValue*, int, PrismAbiCallResult> Invoke; public delegate* unmanaged<nint, PrismAbiCallResult> Destroy; }");
            sb.AppendLine("public unsafe struct PrismHostAbi { public uint AbiVersion; public delegate* unmanaged<PrismAbiString, int, PrismAbiString, void> Log; public delegate* unmanaged<ulong, PrismAbiObject, PrismAbiCallResult> ProvideService; public delegate* unmanaged<ulong, PrismAbiCallResult> ResolveService; }");
            sb.AppendLine("public unsafe struct PrismPluginAbi { public uint AbiVersion; public PrismAbiString Name; public int ModuleCount; public PrismNativeModuleAbi* Modules; }");
            sb.AppendLine("public unsafe struct PrismNativeModuleAbi { public ulong TypeId; public PrismAbiString Name; public PrismAbiString Group; public PrismAbiString Version; public delegate* unmanaged<nint> Create; public delegate* unmanaged<nint, PrismHostAbi*, PrismAbiString, int> Setup; public delegate* unmanaged<nint, int> Start; public delegate* unmanaged<nint, int> Shutdown; public delegate* unmanaged<nint, void> Destroy; }");
            sb.AppendLine("public static unsafe class PrismPluginNativeAbi");
            sb.AppendLine("{");
            sb.AppendLine("    public const uint Version = 1;");
            sb.AppendLine("    public static PrismAbiString StringToNative(string? value) { if (value is null) return default; var bytes = Encoding.UTF8.GetBytes(value); var ptr = (byte*)NativeMemory.Alloc((nuint)bytes.Length + 1u); for (var i = 0; i < bytes.Length; i++) ptr[i] = bytes[i]; ptr[bytes.Length] = 0; return new PrismAbiString(ptr, bytes.Length); }");
            sb.AppendLine("    public static string? StringFromNative(PrismAbiString value) => value.Data == null ? null : Encoding.UTF8.GetString(value.Data, value.Length);");
            sb.AppendLine("    public static ulong TypeIdOf<T>() where T : class => StableTypeId(typeof(T).FullName ?? typeof(T).Name);");
            sb.AppendLine("    public static ulong StableTypeId(string text) { const ulong offset = 14695981039346656037UL; const ulong prime = 1099511628211UL; var hash = offset; foreach (var b in Encoding.UTF8.GetBytes(text)) { hash ^= b; hash *= prime; } return hash; }");
            sb.AppendLine("    public static string? ToManagedString(PrismAbiString value) => value.Data == null ? null : Encoding.UTF8.GetString(value.Data, value.Length);");
            sb.AppendLine("    public static TService? TryCreateProxy<TService>(PrismAbiObject obj) where TService : class => PrismGeneratedServiceProxies.TryCreate<TService>(obj);");
            sb.AppendLine("}");
            sb.AppendLine("internal sealed unsafe class GeneratedModuleContext : IModuleContext");
            sb.AppendLine("{");
            sb.AppendLine("    public GeneratedModuleContext(PrismHostAbi* host, string moduleId) { Host = host; ModuleId = moduleId; Services = new NativeServiceRegistry(host); Log = new NativeLogger(host, moduleId); }");
            sb.AppendLine("    public PrismHostAbi* Host { get; }");
            sb.AppendLine("    public string ModuleId { get; }");
            sb.AppendLine("    public IServiceRegistry Services { get; }");
            sb.AppendLine("    public ILogger Log { get; }");
            sb.AppendLine("}");
            sb.AppendLine("internal sealed unsafe class NativeLogger : ILogger");
            sb.AppendLine("{");
            sb.AppendLine("    private readonly PrismHostAbi* _host;");
            sb.AppendLine("    private readonly string _name;");
            sb.AppendLine("    public NativeLogger(PrismHostAbi* host, string name) { _host = host; _name = name; }");
            sb.AppendLine("    public void Trace(string message) => Write(0, message);");
            sb.AppendLine("    public void Debug(string message) => Write(1, message);");
            sb.AppendLine("    public void Info(string message) => Write(2, message);");
            sb.AppendLine("    public void Warn(string message) => Write(3, message);");
            sb.AppendLine("    public void Error(string message) => Write(4, message);");
            sb.AppendLine("    public void Fatal(string message) => Write(5, message);");
            sb.AppendLine("    private void Write(int level, string message)");
            sb.AppendLine("    {");
            sb.AppendLine("        var name = PrismPluginNativeAbi.StringToNative(_name);");
            sb.AppendLine("        var text = PrismPluginNativeAbi.StringToNative(message);");
            sb.AppendLine("        try { _host->Log(name, level, text); }");
            sb.AppendLine("        finally { if (name.Data != null) NativeMemory.Free(name.Data); if (text.Data != null) NativeMemory.Free(text.Data); }");
            sb.AppendLine("    }");
            sb.AppendLine("}");
            sb.AppendLine("internal sealed unsafe class NativeServiceRegistry : IServiceRegistry");
            sb.AppendLine("{");
            sb.AppendLine("    private readonly PrismHostAbi* _host;");
            sb.AppendLine("    public NativeServiceRegistry(PrismHostAbi* host) => _host = host;");
            sb.AppendLine("    public void Provide<TService>(TService service) where TService : class { ArgumentNullException.ThrowIfNull(service); var typeId = PrismPluginNativeAbi.TypeIdOf<TService>(); var handle = GCHandle.ToIntPtr(GCHandle.Alloc(service)); var result = _host->ProvideService(typeId, new PrismAbiObject(typeId, handle, 0)); if (result.Status != PrismAbiStatus.Ok) throw new InvalidOperationException(PrismPluginNativeAbi.StringFromNative(result.Error)); }");
            sb.AppendLine("    public TService? Resolve<TService>() where TService : class { return TryResolve<TService>(out var service) ? service : null; }");
            sb.AppendLine("    public bool TryResolve<TService>(out TService? service) where TService : class { var result = _host->ResolveService(PrismPluginNativeAbi.TypeIdOf<TService>()); if (result.Status != PrismAbiStatus.Ok || result.Value.Object.Handle == 0) { service = null; return false; } var target = GCHandle.FromIntPtr(result.Value.Object.Handle).Target; if (target is TService direct) { service = direct; return true; } if (result.Value.Object.VTable != 0) { service = PrismPluginNativeAbi.TryCreateProxy<TService>(result.Value.Object); return service is not null; } service = null; return false; }");
            sb.AppendLine("}");
            EmitServiceProxies(sb, abiModel);
            sb.AppendLine("internal sealed class ManifestProbe<TModule> : IDisposable where TModule : IModule, new()");
            sb.AppendLine("{");
            sb.AppendLine("    private readonly TModule _module = new();");
            sb.AppendLine("    public ModuleManifest Manifest => _module.Manifest;");
            sb.AppendLine("    public void Dispose() { }");
            sb.AppendLine("}");
            sb.AppendLine();
        }


        private static void EmitServiceProxies(StringBuilder sb, AbiModel abiModel)
        {
            var interfaces = abiModel.Types
                .Where(t => t.IsInterface && t.Members.Count > 0 && t.Members.All(m => m.Kind == "Method" && m.GenericParameterCount == 0 && m.Parameters.All(p => !p.IsOut && !p.IsRef)))
                .OrderBy(t => t.MetadataName, StringComparer.Ordinal)
                .ToArray();

            sb.AppendLine("internal static class PrismGeneratedServiceProxies");
            sb.AppendLine("{");
            sb.AppendLine("    public static TService? TryCreate<TService>(PrismAbiObject obj) where TService : class");
            sb.AppendLine("    {");

            foreach (var type in interfaces)
            {
                sb.AppendLine($"        if (typeof(TService).FullName == \"{Escape(type.MetadataName)}\") return (TService)(object)new {Identifier(type.MetadataName)}Proxy(obj);");
            }

            sb.AppendLine("        return null;");
            sb.AppendLine("    }");
            sb.AppendLine("}");
            sb.AppendLine();

            foreach (var type in interfaces)
            {
                EmitServiceProxy(sb, type);
            }
        }

        private static void EmitServiceProxy(StringBuilder sb, AbiType type)
        {
            var proxyName = Identifier(type.MetadataName) + "Proxy";
            sb.AppendLine($"internal unsafe sealed class {proxyName} : {type.FullyQualifiedName}");
            sb.AppendLine("{");
            sb.AppendLine("    private readonly PrismAbiObject _obj;");
            sb.AppendLine($"    public {proxyName}(PrismAbiObject obj) => _obj = obj;");

            foreach (var member in type.Members.Where(m => m.Kind == "Method" && m.GenericParameterCount == 0))
            {
                if (member.Parameters.Any(p => p.IsOut || p.IsRef))
                {
                    continue;
                }

                EmitProxyMethod(sb, member);
            }

            sb.AppendLine("}");
            sb.AppendLine();
        }

        private static void EmitProxyMethod(StringBuilder sb, AbiMember member)
        {
            var returnType = member.ReturnType;
            var parameters = string.Join(", ", member.Parameters.Select(p => $"{p.Type} {p.Name}"));
            sb.AppendLine($"    public {returnType} {member.ManagedName}({parameters})");
            sb.AppendLine("    {");
            sb.AppendLine($"        var args = stackalloc PrismAbiValue[{member.Parameters.Count}];");
            for (var i = 0; i < member.Parameters.Count; i++)
            {
                var p = member.Parameters[i];
                sb.AppendLine($"        args[{i}] = {ToAbiExpression(p.Name, p.Kind)};");
            }
            sb.AppendLine("        var vtable = (PrismAbiVTable*)_obj.VTable;");
            sb.AppendLine($"        var result = vtable->Invoke(_obj.Handle, 0x{member.MemberId:X16}UL, args, {member.Parameters.Count});");
            sb.AppendLine("        if (result.Status != PrismAbiStatus.Ok) throw new InvalidOperationException(PrismPluginNativeAbi.ToManagedString(result.Error));");
            if (member.ReturnKind == "Void")
            {
                sb.AppendLine("        return;");
            }
            else
            {
                sb.AppendLine($"        return {FromAbiExpression("result.Value", member.ReturnKind, returnType)};");
            }
            sb.AppendLine("    }");
        }

        private static string ToAbiExpression(string value, string kind) =>
            kind switch
            {
                "Utf8String" => $"new PrismAbiValue {{ Kind = PrismAbiValueKind.Utf8String, String = PrismPluginNativeAbi.StringToNative({value}) }}",
                "Bool" => $"new PrismAbiValue {{ Kind = PrismAbiValueKind.Bool, U64 = {value} ? 1UL : 0UL }}",
                "I32" => $"new PrismAbiValue {{ Kind = PrismAbiValueKind.I32, I64 = {value} }}",
                "U32" => $"new PrismAbiValue {{ Kind = PrismAbiValueKind.U32, U64 = {value} }}",
                "I64" => $"new PrismAbiValue {{ Kind = PrismAbiValueKind.I64, I64 = {value} }}",
                "U64" => $"new PrismAbiValue {{ Kind = PrismAbiValueKind.U64, U64 = {value} }}",
                "F32" => $"new PrismAbiValue {{ Kind = PrismAbiValueKind.F32, F64 = {value} }}",
                "F64" => $"new PrismAbiValue {{ Kind = PrismAbiValueKind.F64, F64 = {value} }}",
                _ => $"new PrismAbiValue {{ Kind = PrismAbiValueKind.Object, Object = new PrismAbiObject(PrismPluginNativeAbi.TypeIdOf<object>(), GCHandle.ToIntPtr(GCHandle.Alloc({value}!)), 0) }}"
            };

        private static string FromAbiExpression(string value, string kind, string returnType) =>
            kind switch
            {
                "Utf8String" => $"PrismPluginNativeAbi.ToManagedString({value}.String) ?? string.Empty",
                "Bool" => $"{value}.U64 != 0",
                "I32" => $"(int){value}.I64",
                "U32" => $"(uint){value}.U64",
                "I64" => $"{value}.I64",
                "U64" => $"{value}.U64",
                "F32" => $"(float){value}.F64",
                "F64" => $"{value}.F64",
                _ => $"({returnType})GCHandle.FromIntPtr({value}.Object.Handle).Target!"
            };

        private static string Escape(string value) => value.Replace("\\", "\\\\").Replace("\"", "\\\"");

        private static void EmitPluginRegistry(StringBuilder sb, PluginModel model)
        {
            sb.AppendLine("public static unsafe class PrismGeneratedPlugin");
            sb.AppendLine("{");
            sb.AppendLine("    private static PrismPluginAbi* s_plugin;");
            sb.AppendLine("    private static PrismNativeModuleAbi* s_modules;");
            sb.AppendLine("    [UnmanagedCallersOnly(EntryPoint = \"Prism_GetPlugin\")]");
            sb.AppendLine("    public static PrismPluginAbi* GetPlugin(PrismHostAbi* host)");
            sb.AppendLine("    {");
            sb.AppendLine("        if (s_plugin == null)");
            sb.AppendLine("        {");
            sb.AppendLine($"            s_modules = (PrismNativeModuleAbi*)NativeMemory.Alloc((nuint)(sizeof(PrismNativeModuleAbi) * {model.Modules.Count}));");
            for (var i = 0; i < model.Modules.Count; i++)
            {
                var module = model.Modules[i];
                sb.AppendLine($"            FillModule_{module.Identifier}(&s_modules[{i}]);");
            }
            sb.AppendLine("            s_plugin = (PrismPluginAbi*)NativeMemory.Alloc((nuint)sizeof(PrismPluginAbi));");
            sb.AppendLine("            s_plugin->AbiVersion = PrismPluginNativeAbi.Version;");
            sb.AppendLine("            s_plugin->Name = PrismPluginNativeAbi.StringToNative(AppDomain.CurrentDomain.FriendlyName);");
            sb.AppendLine($"            s_plugin->ModuleCount = {model.Modules.Count};");
            sb.AppendLine("            s_plugin->Modules = s_modules;");
            sb.AppendLine("        }");
            sb.AppendLine("        return s_plugin;");
            sb.AppendLine("    }");
            sb.AppendLine();
            foreach (var module in model.Modules)
            {
                EmitModuleGlue(sb, module);
            }
            sb.AppendLine("}");
        }

        private static void EmitModuleGlue(StringBuilder sb, PluginModule module)
        {
            sb.AppendLine($"    private static void FillModule_{module.Identifier}(PrismNativeModuleAbi* module)");
            sb.AppendLine("    {");
            sb.AppendLine($"        using var manifestProbe = new ManifestProbe<{module.FullyQualifiedName}>();");
            sb.AppendLine($"        module->TypeId = 0x{module.TypeId:X16}UL;");
            sb.AppendLine("        module->Name = PrismPluginNativeAbi.StringToNative(manifestProbe.Manifest.Name);");
            sb.AppendLine("        module->Group = PrismPluginNativeAbi.StringToNative(manifestProbe.Manifest.Group);");
            sb.AppendLine("        module->Version = PrismPluginNativeAbi.StringToNative(manifestProbe.Manifest.Version.ToString());");
            sb.AppendLine($"        module->Create = &Create_{module.Identifier};");
            sb.AppendLine($"        module->Setup = &Setup_{module.Identifier};");
            sb.AppendLine($"        module->Start = &Start_{module.Identifier};");
            sb.AppendLine($"        module->Shutdown = &Shutdown_{module.Identifier};");
            sb.AppendLine($"        module->Destroy = &Destroy_{module.Identifier};");
            sb.AppendLine("    }");
            sb.AppendLine();
            sb.AppendLine($"    [UnmanagedCallersOnly] private static nint Create_{module.Identifier}()");
            sb.AppendLine("    {");
            sb.AppendLine($"        var instance = new {module.FullyQualifiedName}();");
            sb.AppendLine("        return GCHandle.ToIntPtr(GCHandle.Alloc(instance));");
            sb.AppendLine("    }");
            sb.AppendLine($"    [UnmanagedCallersOnly] private static int Setup_{module.Identifier}(nint handle, PrismHostAbi* host, PrismAbiString moduleId)");
            sb.AppendLine("    {");
            sb.AppendLine("        try { var module = (IModule)(GCHandle.FromIntPtr(handle).Target ?? throw new InvalidOperationException(\"Module handle is empty.\")); module.Setup(new GeneratedModuleContext(host, PrismPluginNativeAbi.StringFromNative(moduleId) ?? module.Manifest.Id)); return 0; } catch (Exception ex) { var name = PrismPluginNativeAbi.StringToNative(PrismPluginNativeAbi.StringFromNative(moduleId) ?? \"NativePlugin\"); var message = PrismPluginNativeAbi.StringToNative(ex.ToString()); try { host->Log(name, 4, message); } finally { if (name.Data != null) NativeMemory.Free(name.Data); if (message.Data != null) NativeMemory.Free(message.Data); } return 1; }");
            sb.AppendLine("    }");
            sb.AppendLine($"    [UnmanagedCallersOnly] private static int Start_{module.Identifier}(nint handle)");
            sb.AppendLine("    {");
            sb.AppendLine("        try { var module = (IModule)(GCHandle.FromIntPtr(handle).Target ?? throw new InvalidOperationException(\"Module handle is empty.\")); module.Start(); return 0; } catch { return 1; }");
            sb.AppendLine("    }");
            sb.AppendLine($"    [UnmanagedCallersOnly] private static int Shutdown_{module.Identifier}(nint handle)");
            sb.AppendLine("    {");
            sb.AppendLine("        try { var module = (IModule)(GCHandle.FromIntPtr(handle).Target ?? throw new InvalidOperationException(\"Module handle is empty.\")); module.Shutdown(); return 0; } catch { return 1; }");
            sb.AppendLine("    }");
            sb.AppendLine($"    [UnmanagedCallersOnly] private static void Destroy_{module.Identifier}(nint handle)");
            sb.AppendLine("    {");
            sb.AppendLine("        if (handle != 0) GCHandle.FromIntPtr(handle).Free();");
            sb.AppendLine("    }");
            sb.AppendLine();
        }
    }

    private static class AbiEmitter
    {
        public static string Emit(AbiModel model)
        {
            var sb = new StringBuilder(64 * 1024);
            sb.AppendLine("// <auto-generated />");
            sb.AppendLine("#nullable enable");
            sb.AppendLine("#pragma warning disable CS1591, CS8981");
            sb.AppendLine("using System;");
            sb.AppendLine("using System.Runtime.CompilerServices;");
            sb.AppendLine("using System.Runtime.InteropServices;");
            sb.AppendLine("using System.Text;");
            sb.AppendLine();
            sb.AppendLine("namespace Prism.Runtime.Interop;");
            sb.AppendLine();
            EmitSharedTypes(sb);
            EmitRegistry(sb, model);
            foreach (var type in model.Types)
            {
                EmitTypeProjection(sb, type);
            }
            return sb.ToString();
        }

        private static void EmitSharedTypes(StringBuilder sb)
        {
            sb.AppendLine("public enum PrismAbiTypeKind : int { Interface = 1, Class = 2, Struct = 3, Record = 4 }");
            sb.AppendLine("public enum PrismAbiMemberKind : int { Property = 1, Method = 2 }");
            sb.AppendLine("public enum PrismAbiValueKind : int { Void = 0, Bool = 1, I8 = 2, U8 = 3, I16 = 4, U16 = 5, I32 = 6, U32 = 7, I64 = 8, U64 = 9, F32 = 10, F64 = 11, Utf8String = 12, Object = 13, TypeId = 14, Pointer = 15 }");
            sb.AppendLine("public enum PrismAbiStatus : int { Ok = 0, Error = 1, NotSupported = 2, InvalidArgument = 3, MissingType = 4 }");
            sb.AppendLine("public readonly unsafe struct PrismAbiString { public readonly byte* Data; public readonly int Length; public PrismAbiString(byte* data, int length) { Data = data; Length = length; } }");
            sb.AppendLine("public readonly unsafe struct PrismAbiObject { public readonly ulong TypeId; public readonly nint Handle; public readonly nint VTable; public PrismAbiObject(ulong typeId, nint handle, nint vtable) { TypeId = typeId; Handle = handle; VTable = vtable; } }");
            sb.AppendLine("[StructLayout(LayoutKind.Explicit)] public unsafe struct PrismAbiValue { [FieldOffset(0)] public PrismAbiValueKind Kind; [FieldOffset(8)] public long I64; [FieldOffset(8)] public ulong U64; [FieldOffset(8)] public double F64; [FieldOffset(8)] public nint Pointer; [FieldOffset(8)] public PrismAbiString String; [FieldOffset(8)] public PrismAbiObject Object; }");
            sb.AppendLine("public unsafe struct PrismAbiCallResult { public PrismAbiStatus Status; public PrismAbiValue Value; public PrismAbiString Error; public static PrismAbiCallResult Ok(PrismAbiValue value = default) => new() { Status = PrismAbiStatus.Ok, Value = value }; public static PrismAbiCallResult Fail(PrismAbiStatus status, string message) => new() { Status = status, Error = PrismNativeAbi.StringToNative(message) }; }");
            sb.AppendLine("public readonly struct PrismAbiParameterInfo { public readonly string Name; public readonly string Type; public readonly PrismAbiValueKind Kind; public readonly ulong TypeId; public readonly bool IsOut; public readonly bool IsRef; public PrismAbiParameterInfo(string name, string type, PrismAbiValueKind kind, ulong typeId, bool isOut, bool isRef) { Name = name; Type = type; Kind = kind; TypeId = typeId; IsOut = isOut; IsRef = isRef; } }");
            sb.AppendLine("public readonly struct PrismAbiMemberInfo { public readonly ulong MemberId; public readonly string Name; public readonly string DisplayName; public readonly PrismAbiMemberKind Kind; public readonly string ReturnType; public readonly PrismAbiValueKind ReturnKind; public readonly ulong ReturnTypeId; public readonly int GenericParameterCount; public readonly PrismAbiParameterInfo[] Parameters; public PrismAbiMemberInfo(ulong memberId, string name, string displayName, PrismAbiMemberKind kind, string returnType, PrismAbiValueKind returnKind, ulong returnTypeId, int genericParameterCount, PrismAbiParameterInfo[] parameters) { MemberId = memberId; Name = name; DisplayName = displayName; Kind = kind; ReturnType = returnType; ReturnKind = returnKind; ReturnTypeId = returnTypeId; GenericParameterCount = genericParameterCount; Parameters = parameters; } }");
            sb.AppendLine("public readonly struct PrismAbiTypeInfo { public readonly ulong TypeId; public readonly string MetadataName; public readonly string DisplayName; public readonly PrismAbiTypeKind Kind; public readonly PrismAbiMemberInfo[] Members; public PrismAbiTypeInfo(ulong typeId, string metadataName, string displayName, PrismAbiTypeKind kind, PrismAbiMemberInfo[] members) { TypeId = typeId; MetadataName = metadataName; DisplayName = displayName; Kind = kind; Members = members; } }");
            sb.AppendLine("public unsafe struct PrismAbiVTable { public delegate* unmanaged<nint, ulong, PrismAbiValue*, int, PrismAbiCallResult> Invoke; public delegate* unmanaged<nint, PrismAbiCallResult> Destroy; }");
            sb.AppendLine("public static unsafe partial class PrismNativeAbi");
            sb.AppendLine("{");
            sb.AppendLine("    public const uint Version = 1;");
            sb.AppendLine("    public static PrismAbiString StringToNative(string? value)");
            sb.AppendLine("    {");
            sb.AppendLine("        if (value is null) return default;");
            sb.AppendLine("        var bytes = Encoding.UTF8.GetBytes(value);");
            sb.AppendLine("        var ptr = (byte*)NativeMemory.Alloc((nuint)bytes.Length + 1u);");
            sb.AppendLine("        for (var i = 0; i < bytes.Length; i++) ptr[i] = bytes[i];");
            sb.AppendLine("        ptr[bytes.Length] = 0;");
            sb.AppendLine("        return new PrismAbiString(ptr, bytes.Length);");
            sb.AppendLine("    }");
            sb.AppendLine("    public static string? StringFromNative(PrismAbiString value) => value.Data == null ? null : Encoding.UTF8.GetString(value.Data, value.Length);");
            sb.AppendLine("    [UnmanagedCallersOnly(EntryPoint = \"Prism_FreeString\")] public static void FreeString(PrismAbiString value) { if (value.Data != null) NativeMemory.Free(value.Data); }");
            sb.AppendLine("    [UnmanagedCallersOnly(EntryPoint = \"Prism_ReleaseObject\")] public static void ReleaseObject(nint handle) { if (handle != 0) GCHandle.FromIntPtr(handle).Free(); }");
            sb.AppendLine("    public static PrismAbiValue ToAbi(string? value) => new() { Kind = PrismAbiValueKind.Utf8String, String = StringToNative(value) };");
            sb.AppendLine("    public static PrismAbiValue ToAbi(bool value) => new() { Kind = PrismAbiValueKind.Bool, U64 = value ? 1UL : 0UL };");
            sb.AppendLine("    public static PrismAbiValue ToAbi(int value) => new() { Kind = PrismAbiValueKind.I32, I64 = value };");
            sb.AppendLine("    public static PrismAbiValue ToAbi(uint value) => new() { Kind = PrismAbiValueKind.U32, U64 = value };");
            sb.AppendLine("    public static PrismAbiValue ToAbi(long value) => new() { Kind = PrismAbiValueKind.I64, I64 = value };");
            sb.AppendLine("    public static PrismAbiValue ToAbi(ulong value) => new() { Kind = PrismAbiValueKind.U64, U64 = value };");
            sb.AppendLine("    public static PrismAbiValue ToAbi(float value) => new() { Kind = PrismAbiValueKind.F32, F64 = value };");
            sb.AppendLine("    public static PrismAbiValue ToAbi(double value) => new() { Kind = PrismAbiValueKind.F64, F64 = value };");
            sb.AppendLine("    public static PrismAbiValue ToAbiObject(object? value, ulong typeId)");
            sb.AppendLine("    {");
            sb.AppendLine("        if (value is null) return new PrismAbiValue { Kind = PrismAbiValueKind.Object };");
            sb.AppendLine("        return new PrismAbiValue { Kind = PrismAbiValueKind.Object, Object = new PrismAbiObject(typeId, GCHandle.ToIntPtr(GCHandle.Alloc(value)), 0) };");
            sb.AppendLine("    }");
            sb.AppendLine("    public static T GetObject<T>(nint handle) where T : class => (T)(GCHandle.FromIntPtr(handle).Target ?? throw new InvalidOperationException(\"Native object handle is empty.\"));");
            sb.AppendLine("    public static object? GetObject(PrismAbiValue value) => value.Object.Handle == 0 ? null : GCHandle.FromIntPtr(value.Object.Handle).Target;");
            sb.AppendLine("}");
            sb.AppendLine();
        }

        private static void EmitRegistry(StringBuilder sb, AbiModel model)
        {
            sb.AppendLine("public static partial class PrismNativeAbiRegistry");
            sb.AppendLine("{");
            sb.AppendLine("    public static readonly PrismAbiTypeInfo[] Types =");
            sb.AppendLine("    [");
            foreach (var type in model.Types)
            {
                sb.AppendLine($"        new PrismAbiTypeInfo(0x{type.TypeId:X16}UL, \"{Escape(type.MetadataName)}\", \"{Escape(type.DisplayName)}\", PrismAbiTypeKind.{MapTypeKind(type.TypeKind)},");
                sb.AppendLine("        [");
                foreach (var member in type.Members)
                {
                    sb.AppendLine($"            new PrismAbiMemberInfo(0x{member.MemberId:X16}UL, \"{Escape(member.MetadataName)}\", \"{Escape(member.DisplayName)}\", PrismAbiMemberKind.{member.Kind}, \"{Escape(member.ReturnType)}\", PrismAbiValueKind.{MapValueKind(member.ReturnKind)}, 0x{member.ReturnTypeId:X16}UL, {member.GenericParameterCount},");
                    sb.AppendLine("            [");
                    foreach (var p in member.Parameters)
                    {
                        sb.AppendLine($"                new PrismAbiParameterInfo(\"{Escape(p.Name)}\", \"{Escape(p.Type)}\", PrismAbiValueKind.{MapValueKind(p.Kind)}, 0x{p.TypeId:X16}UL, {Lower(p.IsOut)}, {Lower(p.IsRef)}),");
                    }
                    sb.AppendLine("            ]),");
                }
                sb.AppendLine("        ]),");
            }
            sb.AppendLine("    ];");
            sb.AppendLine();
            sb.AppendLine("    public static bool TryGetType(ulong typeId, out PrismAbiTypeInfo type)");
            sb.AppendLine("    {");
            sb.AppendLine("        foreach (var item in Types) if (item.TypeId == typeId) { type = item; return true; }");
            sb.AppendLine("        type = default; return false;");
            sb.AppendLine("    }");
            sb.AppendLine("}");
            sb.AppendLine();
        }

        private static void EmitTypeProjection(StringBuilder sb, AbiType type)
        {
            var id = Identifier(type.MetadataName);
            sb.AppendLine($"public static unsafe partial class {id}NativeAbi");
            sb.AppendLine("{");
            sb.AppendLine($"    public const ulong TypeId = 0x{type.TypeId:X16}UL;");
            foreach (var member in type.Members)
            {
                sb.AppendLine($"    public const ulong {member.ConstantName} = 0x{member.MemberId:X16}UL;");
            }
            sb.AppendLine();

            if (!type.IsInterface && !type.IsAbstract)
            {
                sb.AppendLine("    private static PrismAbiVTable* s_vtable;");
                sb.AppendLine("    public static nint VTable");
                sb.AppendLine("    {");
                sb.AppendLine("        get");
                sb.AppendLine("        {");
                sb.AppendLine("            if (s_vtable == null)");
                sb.AppendLine("            {");
                sb.AppendLine("                s_vtable = (PrismAbiVTable*)NativeMemory.Alloc((nuint)sizeof(PrismAbiVTable));");
                sb.AppendLine("                s_vtable->Invoke = &Invoke;");
                sb.AppendLine("                s_vtable->Destroy = &Destroy;");
                sb.AppendLine("            }");
                sb.AppendLine("            return (nint)s_vtable;");
                sb.AppendLine("        }");
                sb.AppendLine("    }");
                sb.AppendLine();
                sb.AppendLine($"    public static PrismAbiObject CreateObject({type.FullyQualifiedName} instance)");
                sb.AppendLine("    {");
                sb.AppendLine("        ArgumentNullException.ThrowIfNull(instance);");
                sb.AppendLine("        return new PrismAbiObject(TypeId, GCHandle.ToIntPtr(GCHandle.Alloc(instance)), VTable);");
                sb.AppendLine("    }");
                sb.AppendLine();
                sb.AppendLine("    [UnmanagedCallersOnly]");
                sb.AppendLine("    public static PrismAbiCallResult Destroy(nint instance)");
                sb.AppendLine("    {");
                sb.AppendLine("        if (instance != 0) GCHandle.FromIntPtr(instance).Free();");
                sb.AppendLine("        return PrismAbiCallResult.Ok();");
                sb.AppendLine("    }");
                sb.AppendLine();
                sb.AppendLine("    [UnmanagedCallersOnly]");
                sb.AppendLine("    public static PrismAbiCallResult Invoke(nint instance, ulong memberId, PrismAbiValue* args, int argCount)");
                sb.AppendLine("    {");
                sb.AppendLine("        try");
                sb.AppendLine("        {");
                sb.AppendLine($"            var target = PrismNativeAbi.GetObject<{type.FullyQualifiedName}>(instance);");
                sb.AppendLine("            switch (memberId)");
                sb.AppendLine("            {");
                foreach (var member in type.Members)
                {
                    EmitMemberCase(sb, type, member);
                }
                sb.AppendLine("                default: return PrismAbiCallResult.Fail(PrismAbiStatus.MissingType, \"Unknown ABI member id.\");");
                sb.AppendLine("            }");
                sb.AppendLine("        }");
                sb.AppendLine("        catch (Exception ex)");
                sb.AppendLine("        {");
                sb.AppendLine("            return PrismAbiCallResult.Fail(PrismAbiStatus.Error, ex.ToString());");
                sb.AppendLine("        }");
                sb.AppendLine("    }");
            }
            else
            {
                sb.AppendLine("    // Interfaces and abstract classes define stable TypeIds and member metadata only.");
                sb.AppendLine("    // Concrete implementations receive invokable vtables when marked with [ExportNative].");
            }
            sb.AppendLine("}");
            sb.AppendLine();
        }

        private static void EmitMemberCase(StringBuilder sb, AbiType type, AbiMember member)
        {
            sb.AppendLine($"                case 0x{member.MemberId:X16}UL:");
            sb.AppendLine("                {");
            if (member.GenericParameterCount > 0)
            {
                sb.AppendLine("                    return PrismAbiCallResult.Fail(PrismAbiStatus.NotSupported, \"Generic ABI dispatch is described with TypeIds but direct invocation requires a generated closed-type wrapper.\");");
                sb.AppendLine("                }");
                return;
            }

            if (member.Kind == "Property")
            {
                sb.AppendLine($"                    var value = target.{member.ManagedName};");
                sb.AppendLine($"                    return PrismAbiCallResult.Ok({ToAbiExpression("value", member.ReturnKind, member.ReturnType, member.ReturnTypeId)});");
                sb.AppendLine("                }");
                return;
            }

            if (member.Parameters.Any(p => p.IsOut || p.IsRef))
            {
                sb.AppendLine("                    return PrismAbiCallResult.Fail(PrismAbiStatus.NotSupported, \"ref/out parameters require a generated custom wrapper.\");");
                sb.AppendLine("                }");
                return;
            }

            sb.AppendLine($"                    if (argCount != {member.Parameters.Count}) return PrismAbiCallResult.Fail(PrismAbiStatus.InvalidArgument, \"Invalid ABI argument count.\");");
            for (var i = 0; i < member.Parameters.Count; i++)
            {
                sb.AppendLine($"                    var arg{i} = {FromAbiExpression($"args[{i}]", member.Parameters[i].Kind, member.Parameters[i].Type)};");
            }
            var callArgs = string.Join(", ", Enumerable.Range(0, member.Parameters.Count).Select(i => "arg" + i));
            if (member.ReturnKind == "Void")
            {
                sb.AppendLine($"                    target.{member.ManagedName}({callArgs});");
                sb.AppendLine("                    return PrismAbiCallResult.Ok();");
            }
            else
            {
                sb.AppendLine($"                    var value = target.{member.ManagedName}({callArgs});");
                sb.AppendLine($"                    return PrismAbiCallResult.Ok({ToAbiExpression("value", member.ReturnKind, member.ReturnType, member.ReturnTypeId)});");
            }
            sb.AppendLine("                }");
        }

        private static string ToAbiExpression(string variable, string kind, string type, ulong typeId) => kind switch
        {
            "Void" => "default",
            "Utf8String" => type == "global::System.Version" ? $"PrismNativeAbi.ToAbi({variable}.ToString())" : $"PrismNativeAbi.ToAbi({variable})",
            "Bool" => $"PrismNativeAbi.ToAbi({variable})",
            "I32" => $"PrismNativeAbi.ToAbi({variable})",
            "U32" => $"PrismNativeAbi.ToAbi({variable})",
            "I64" => $"PrismNativeAbi.ToAbi({variable})",
            "U64" => $"PrismNativeAbi.ToAbi({variable})",
            "F32" => $"PrismNativeAbi.ToAbi({variable})",
            "F64" => $"PrismNativeAbi.ToAbi({variable})",
            _ => $"PrismNativeAbi.ToAbiObject({variable}, 0x{typeId:X16}UL)"
        };

        private static string FromAbiExpression(string expr, string kind, string type) => kind switch
        {
            "Utf8String" => IsStringTypeName(type) ? $"PrismNativeAbi.StringFromNative({expr}.String)!" : IsVersionTypeName(type) ? $"new global::System.Version(PrismNativeAbi.StringFromNative({expr}.String)!)" : $"PrismNativeAbi.StringFromNative({expr}.String)!",
            "Bool" => $"({expr}.U64 != 0)",
            "I32" => $"(int){expr}.I64",
            "U32" => $"(uint){expr}.U64",
            "I64" => $"{expr}.I64",
            "U64" => $"{expr}.U64",
            "F32" => $"(float){expr}.F64",
            "F64" => $"{expr}.F64",
            _ => $"({type})PrismNativeAbi.GetObject({expr})!"
        };

        private static bool IsStringTypeName(string type) =>
            type is "string" or "System.String" or "global::System.String";

        private static bool IsVersionTypeName(string type) =>
            type is "System.Version" or "global::System.Version";

        private static string MapTypeKind(string kind) => kind switch
        {
            "Interface" => "Interface",
            "Struct" => "Struct",
            _ => "Class"
        };

        private static string MapValueKind(string kind) => kind switch
        {
            "Void" => "Void",
            "Bool" => "Bool",
            "I8" => "I8",
            "U8" => "U8",
            "I16" => "I16",
            "U16" => "U16",
            "I32" => "I32",
            "U32" => "U32",
            "I64" => "I64",
            "U64" => "U64",
            "F32" => "F32",
            "F64" => "F64",
            "Utf8String" => "Utf8String",
            "TypeParameter" => "TypeId",
            _ => "Object"
        };

        private static string Escape(string value) => value.Replace("\\", "\\\\").Replace("\"", "\\\"");
        private static string Lower(bool value) => value ? "true" : "false";
    }
}
