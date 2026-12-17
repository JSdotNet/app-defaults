using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.MSBuild;

namespace JSdotNet.AppDefaults.C4.Code;

/// <summary>A type with the role it plays in its aggregate and the repository-relative file that declares it.</summary>
internal sealed record DomainType(INamedTypeSymbol Symbol, Role Role, string File)
{
    public string Key => TypeFinder.KeyOf(Symbol);

    public string Name => Symbol.Name;
}

/// <summary>
/// What the solution's own source declares, by type key: the types a marker names, and the plain
/// records no marker names, which are value objects only where an aggregate holds them.
/// </summary>
internal sealed record FoundTypes(IReadOnlyDictionary<string, DomainType> Marked, IReadOnlyDictionary<string, DomainType> PlainRecords);

/// <summary>Loads a solution with Roslyn and finds its concrete marked types and plain records.</summary>
internal static class TypeFinder
{
    public static string KeyOf(ITypeSymbol symbol) =>
        symbol.OriginalDefinition.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);

    /// <summary>The types found, or null when a project failed to load and the answer would be partial.</summary>
    public static async Task<FoundTypes?> FindAsync(string solution, string root, Markers markers, CodeReport report, CancellationToken cancellationToken)
    {
        using var workspace = MSBuildWorkspace.Create();
        var label = Paths.Relative(root, solution);
        var projects = solution.EndsWith(".csproj", StringComparison.OrdinalIgnoreCase)
            ? [await workspace.OpenProjectAsync(solution, cancellationToken: cancellationToken).ConfigureAwait(false)]
            : (await workspace.OpenSolutionAsync(solution, cancellationToken: cancellationToken).ConfigureAwait(false)).Projects.ToList();
        var failed = false;
        foreach (var diagnostic in workspace.Diagnostics.Where(d => d.Kind == WorkspaceDiagnosticKind.Failure))
        {
            report.Add("load", $"{label}: {diagnostic.Message}");
            failed = true;
        }

        var marked = new Dictionary<string, DomainType>(StringComparer.Ordinal);
        var plainRecords = new Dictionary<string, DomainType>(StringComparer.Ordinal);
        foreach (var project in projects.Where(p => p.Language == LanguageNames.CSharp).OrderBy(p => p.FilePath, StringComparer.Ordinal))
        {
            var compilation = await project.GetCompilationAsync(cancellationToken).ConfigureAwait(false);
            if (compilation is null)
            {
                report.Add("load", $"{project.Name}: no compilation");
                failed = true;
                continue;
            }

            // A missing reference file or framework (an unrestored project) leaves types unresolved,
            // so markers would go unseen. An ordinary compile error is the code's own business.
            foreach (var missing in compilation.GetDiagnostics(cancellationToken).Where(d => d.Id is "CS0006" or "CS0518").Take(3))
            {
                report.Add("load", $"{project.Name}: {missing.GetMessage(System.Globalization.CultureInfo.InvariantCulture)}");
                failed = true;
            }

            foreach (var type in SourceTypes(compilation.Assembly.GlobalNamespace))
            {
                var key = KeyOf(type);
                if (type.TypeKind is not (TypeKind.Class or TypeKind.Struct) || type.IsAbstract) continue;
                if (markers.IsMarkerName(type.Name)) continue; // a marker's own base class
                var role = RoleOf(type, markers);
                if (role is null && !type.IsRecord) continue;
                var location = type.Locations.FirstOrDefault(l => l.IsInSource)?.SourceTree?.FilePath;
                if (location is null) continue;
                // The first wins: one project built for several targets declares a type once each.
                (role is null ? plainRecords : marked).TryAdd(key, new DomainType(type, role ?? Role.ValueObject, Paths.Relative(root, location)));
            }
        }

        return failed ? null : new FoundTypes(marked, plainRecords);
    }

    /// <summary>The first role, in marker order, an implemented interface or a base class names.</summary>
    public static Role? RoleOf(INamedTypeSymbol type, Markers markers)
    {
        var interfaces = type.AllInterfaces.Select(i => i.Name).ToHashSet(StringComparer.Ordinal);
        var bases = new HashSet<string>(StringComparer.Ordinal);
        for (var b = type.BaseType; b is not null; b = b.BaseType) bases.Add(b.Name);
        foreach (var (role, name) in markers.InPriority())
            if (interfaces.Contains(name) || Markers.BaseNames(name).Any(bases.Contains)) return role;
        return null;
    }

    private static IEnumerable<INamedTypeSymbol> SourceTypes(INamespaceSymbol ns)
    {
        foreach (var member in ns.GetMembers())
        {
            if (member is INamespaceSymbol child)
                foreach (var t in SourceTypes(child)) yield return t;
            else if (member is INamedTypeSymbol type)
                foreach (var t in WithNested(type)) yield return t;
        }
    }

    private static IEnumerable<INamedTypeSymbol> WithNested(INamedTypeSymbol type)
    {
        if (type.IsImplicitlyDeclared) yield break;
        yield return type;
        foreach (var nested in type.GetTypeMembers())
            foreach (var t in WithNested(nested)) yield return t;
    }
}
