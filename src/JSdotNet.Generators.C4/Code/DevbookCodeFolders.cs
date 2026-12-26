namespace JSdotNet.Generators.C4.Code;

/// <summary>A code folder of a building block or a bounded context's <c>context.md</c>, and the component it documents.</summary>
internal sealed record CodeFolder(string Folder, string Component, string Block);

/// <summary>What the code level reads from the repository's devbook: code folders and domain aliases.</summary>
internal sealed class DevbookCodeFolders
{
    public required IReadOnlyList<CodeFolder> Folders { get; init; }

    /// <summary>Every alias a <c>domain/</c> chapter carries; null when <c>domain/</c> is not adopted.</summary>
    public required IReadOnlySet<string>? Aliases { get; init; }

    public static DevbookCodeFolders Read(string root, ArchitectureFolder architecture, CodeReport report)
    {
        var devbook = Path.Join(root, ".devbook");
        var folders = new List<CodeFolder>();
        var blocks = Path.Join(root, architecture.BuildingBlocks);
        var domain = Path.Join(devbook, "domain");
        var chapters = (Directory.Exists(blocks) ? Directory.EnumerateFiles(blocks, "*.md", SearchOption.AllDirectories) : [])
            .Concat(Directory.Exists(domain) ? Directory.EnumerateFiles(domain, "context.md", SearchOption.AllDirectories) : [])
            .Select(file => Paths.Relative(root, file))
            .Where(file => !file.Contains("/_meta/", StringComparison.Ordinal))
            .Order(StringComparer.Ordinal);

        foreach (var block in chapters)
        {
            var file = Path.Join(root, block);
            // `code` sits on the chapter's own meta block only, beside the `c4` it maps to.
            var meta = DevbookChapter.Parse(File.ReadAllText(file)).Meta;
            var code = DevbookChapter.List(meta, "code");
            if (code.Count == 0) continue;
            // An image view sits on a component, named in exactly three parts.
            var components = DevbookChapter.List(meta, "c4").Where(id => id.Split('.').Length == 3).ToList();
            if (components.Count == 0)
            {
                report.Add("no-component", $"{block} lists `code` but names no component in `c4`; its types are left out");
                continue;
            }

            if (components.Count > 1)
                report.Add("several-components", $"{block} names {components.Count} components in `c4`; its code is drawn under the first, {components[0]}");
            folders.AddRange(code.Select(f => new CodeFolder(Paths.Relative(root, Path.GetFullPath(f.Replace('\\', '/'), root)).TrimEnd('/'), components[0], block)));
        }

        HashSet<string>? aliases = null;
        if (Directory.Exists(domain))
        {
            aliases = new HashSet<string>(StringComparer.Ordinal);
            foreach (var file in Directory.EnumerateFiles(domain, "*.md", SearchOption.AllDirectories))
            {
                if (Paths.Relative(root, file).Contains("/_meta/", StringComparison.Ordinal)) continue;
                foreach (var meta in DevbookChapter.Parse(File.ReadAllText(file)).MetaBlocks)
                    aliases.UnionWith(DevbookChapter.List(meta, "aliases"));
            }
        }
        else
        {
            report.Add("no-domain", ".devbook/domain/ is not adopted, so no type's class name is checked against `aliases`");
        }

        return new DevbookCodeFolders { Folders = folders, Aliases = aliases };
    }

    /// <summary>The component of the longest code folder that holds <paramref name="file"/>, or null.</summary>
    public string? ComponentOf(string file) =>
        Folders
            .Where(f => f.Folder == "." || file.StartsWith(f.Folder + "/", StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(f => f.Folder.Length)
            .Select(f => f.Component)
            .FirstOrDefault();
}
