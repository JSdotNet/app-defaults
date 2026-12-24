using System.Xml.Linq;

namespace JSdotNet.Domain.ArchitectureTests;

/// <summary>
/// What keeps the projects of the <see cref="LibraryPrefixes"/> families buildable from
/// this repository alone: none references a <c>Backlog.*</c> project, a package the root
/// <c>Directory.Packages.props</c> does not declare, or a path outside the repository.
/// </summary>
internal static class RepositoryPolicy
{
    /// <summary>The file that marks the repository's root.</summary>
    public const string SolutionFileName = "JSdotNet.AppDefaults.slnx";

    /// <summary>The library families, each the name of its first project and the prefix of the rest.</summary>
    public static readonly string[] LibraryPrefixes =
    [
        "JSdotNet.Results", "JSdotNet.Domain", "JSdotNet.Validation", "JSdotNet.Handlers", "JSdotNet.UnitOfWork",
    ];

    // Items whose Include names a package, an assembly or a namespace, never a path.
    private static readonly HashSet<string> NonPathItems = new(StringComparer.Ordinal)
    {
        "PackageReference", "PackageVersion", "GlobalPackageReference", "Using", "InternalsVisibleTo",
        "FrameworkReference", "Folder",
    };

    private static readonly string[] AllowedDirectoryProperties =
    [
        "$(MSBuildThisFileDirectory)", "$(MSBuildProjectDirectory)",
    ];

    /// <summary>Finds the repository's root by walking up from <paramref name="start"/> to its solution file.</summary>
    public static string FindRoot(string start)
    {
        for (var directory = new DirectoryInfo(start); directory is not null; directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, SolutionFileName)))
            {
                return directory.FullName;
            }
        }

        throw new InvalidOperationException($"No {SolutionFileName} above '{start}'.");
    }

    /// <summary>The folder of every library project under <c>src/</c> and <c>tests/</c>.</summary>
    public static IEnumerable<string> LibraryFolders(string root) =>
        new[] { "src", "tests" }
            .SelectMany(parent => Directory.EnumerateDirectories(Path.Combine(root, parent)))
            .Where(folder => IsLibrary(Path.GetFileName(folder)));

    /// <summary>The package ids a <c>Directory.Packages.props</c> declares.</summary>
    public static IReadOnlySet<string> DeclaredPackages(string packagesPropsXml) =>
        XDocument.Parse(packagesPropsXml).Descendants()
            .Where(element => element.Name.LocalName == "PackageVersion")
            .Select(element => (string?)element.Attribute("Include"))
            .OfType<string>()
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

    /// <summary>Every breach of the policy in one MSBuild file, read as <paramref name="xml"/> from <paramref name="filePath"/>.</summary>
    public static IEnumerable<string> Violations(string root, string filePath, string xml, IReadOnlySet<string> declaredPackages)
    {
        var name = Path.GetRelativePath(root, filePath);
        var directory = Path.GetDirectoryName(Path.GetFullPath(filePath))!;

        foreach (var element in XDocument.Parse(xml).Descendants())
        {
            var kind = element.Name.LocalName;

            if (kind == "PackageReference")
            {
                var package = (string?)element.Attribute("Include") ?? (string?)element.Attribute("Update");
                if (package is not null && package.StartsWith("Backlog.", StringComparison.OrdinalIgnoreCase))
                {
                    yield return $"{name}: references the Backlog package '{package}'.";
                }

                if (package is not null && !declaredPackages.Contains(package))
                {
                    yield return $"{name}: package '{package}' is not declared in the root Directory.Packages.props.";
                }

                continue;
            }

            if (kind == "ProjectReference"
                // MSBuild writes either separator; Linux reads only '/' as one.
                && Path.GetFileNameWithoutExtension(((string?)element.Attribute("Include") ?? string.Empty).Replace('\\', '/'))
                    .StartsWith("Backlog.", StringComparison.OrdinalIgnoreCase))
            {
                yield return $"{name}: references the Backlog project '{element.Attribute("Include")!.Value}'.";
            }

            foreach (var path in PathsIn(element, kind))
            {
                if (!IsInside(root, directory, path))
                {
                    yield return $"{name}: {kind} names '{path}', outside the repository.";
                }
            }
        }
    }

    /// <summary>Every project one library project references that is not a library project itself.</summary>
    public static IEnumerable<string> ForeignReferences(string xml) =>
        XDocument.Parse(xml).Descendants()
            .Where(element => element.Name.LocalName == "ProjectReference")
            .Select(element => (string?)element.Attribute("Include"))
            .OfType<string>()
            .Where(path => !IsLibrary(Path.GetFileNameWithoutExtension(path.Replace('\\', '/'))));

    /// <summary>Every project path a solution file lists that lies outside the repository.</summary>
    public static IEnumerable<string> SolutionViolations(string root, string slnxXml) =>
        XDocument.Parse(slnxXml).Descendants()
            .Where(element => element.Name.LocalName == "Project")
            .Select(element => (string?)element.Attribute("Path"))
            .OfType<string>()
            .Where(path => !IsInside(root, root, path))
            .Select(path => $"{SolutionFileName}: lists '{path}', outside the repository.");

    private static bool IsLibrary(string name) => LibraryPrefixes.Any(prefix => IsNamed(name, prefix));

    private static bool IsNamed(string name, string prefix) =>
        name.Equals(prefix, StringComparison.Ordinal) || name.StartsWith(prefix + ".", StringComparison.Ordinal);

    private static IEnumerable<string> PathsIn(XElement element, string kind)
    {
        if (kind is "Import" && element.Attribute("Project") is { } project)
        {
            yield return project.Value;
        }

        if (!NonPathItems.Contains(kind))
        {
            foreach (var attribute in new[] { "Include", "Update", "Link" })
            {
                if (element.Attribute(attribute) is { } value && element.Parent?.Name.LocalName == "ItemGroup")
                {
                    yield return value.Value;
                }
            }
        }

        if (kind == "HintPath")
        {
            yield return element.Value;
        }
    }

    private static bool IsInside(string root, string directory, string path)
    {
        foreach (var part in path.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var resolved = part;
            foreach (var property in AllowedDirectoryProperties)
            {
                resolved = resolved.Replace(property, directory + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
            }

            // Any other property or function can point anywhere, so it counts as outside.
            if (resolved.Contains("$(", StringComparison.Ordinal) || resolved.Contains("$([", StringComparison.Ordinal))
            {
                return false;
            }

            var full = Path.GetFullPath(Path.Combine(directory, resolved.Replace('\\', Path.DirectorySeparatorChar)));
            var rootWithSeparator = Path.TrimEndingDirectorySeparator(Path.GetFullPath(root)) + Path.DirectorySeparatorChar;
            if (!full.StartsWith(rootWithSeparator, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }
        }

        return true;
    }
}
