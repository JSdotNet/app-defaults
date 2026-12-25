namespace JSdotNet.Generators.C4;

/// <summary>
/// The devbook folder that holds a repository's C4 model, and the paths every level takes from it.
/// Each path is relative to the repository root, with <c>/</c>.
/// </summary>
internal sealed class ArchitectureFolder
{
    private const string Current = ".devbook/architecture";
    private const string Former = ".devbook/arc42";

    private readonly string _path;

    private ArchitectureFolder(string path) => _path = path;

    /// <summary>The chapters that map parts pulled in from outside to their components.</summary>
    public string BuildingBlocks => $"{_path}/building-blocks";

    /// <summary>The person's mapping of AppHost resources to containers.</summary>
    public string AspireMap => $"{_path}/c4/aspire-map.json";

    /// <summary>Where every level writes.</summary>
    public string Generated => $"{_path}/c4/generated";

    /// <summary><c>.devbook/architecture</c> when <paramref name="root"/> has it, else <c>.devbook/arc42</c>.</summary>
    public static ArchitectureFolder Of(string root) =>
        new(Directory.Exists(Path.Join(root, Current)) ? Current : Former);
}
