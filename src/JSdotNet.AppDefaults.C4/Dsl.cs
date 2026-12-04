using System.Text;
using System.Text.RegularExpressions;

namespace JSdotNet.AppDefaults.C4;

/// <summary>A child element a generated file declares inside the hand-written element it reopens.</summary>
internal sealed record DslChild(string Parent, string Local, string Line);

/// <summary>A relationship a generated file declares at the top of the model.</summary>
internal sealed record DslRelationship(string Source, string Destination, string Description);

/// <summary>What the container and component levels share: quoting, identifiers, and the file's shape.</summary>
internal static partial class Dsl
{
    /// <summary>Where every level writes, relative to the repository root.</summary>
    public const string GeneratedFolder = ".devbook/arc42/c4/generated";

    [GeneratedRegex("^[A-Za-z0-9_-]+$")]
    private static partial Regex Identifier();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Whitespace();

    /// <summary>A DSL string: quoted, with <c>\</c> and <c>"</c> escaped and every run of whitespace one space.</summary>
    public static string Quote(string? value)
    {
        var line = Whitespace().Replace(value ?? string.Empty, " ").Trim();
        return $"\"{line.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("\"", "\\\"", StringComparison.Ordinal)}\"";
    }

    /// <summary>Whether <paramref name="id"/> is a dotted run of DSL identifiers.</summary>
    public static bool IsHierarchical(string? id) => id is not null && id.Split('.').All(s => Identifier().IsMatch(s));

    /// <summary>Whether <paramref name="id"/> is a hierarchical identifier of exactly <paramref name="parts"/> parts.</summary>
    public static bool IsLevel(string? id, int parts) => IsHierarchical(id) && id!.Split('.').Length == parts;

    /// <summary>A hierarchical identifier split into its parent and its own last segment.</summary>
    public static (string Parent, string Local) Split(string id)
    {
        var at = id.LastIndexOf('.');
        return (id[..at], id[(at + 1)..]);
    }

    /// <summary>
    /// The generated file: the header as comments, <c>!element &lt;parent&gt; { … }</c> per parent with
    /// its children in identifier order, then the relationships. Code-point order throughout, so the
    /// file reads the same on every machine.
    /// </summary>
    public static string Render(IEnumerable<string> header, IEnumerable<DslChild> children, IEnumerable<DslRelationship> relationships)
    {
        var text = new StringBuilder();
        foreach (var line in header) text.Append("// ").Append(line).Append('\n');
        var all = children.ToList();
        foreach (var parent in all.Select(c => c.Parent).Distinct().Order(StringComparer.Ordinal))
        {
            text.Append('\n').Append("!element ").Append(parent).Append(" {\n");
            foreach (var child in all.Where(c => c.Parent == parent).OrderBy(c => c.Local, StringComparer.Ordinal))
                text.Append("    ").Append(child.Line).Append('\n');
            text.Append("}\n");
        }

        var edges = relationships
            .OrderBy(r => r.Source, StringComparer.Ordinal)
            .ThenBy(r => r.Destination, StringComparer.Ordinal)
            .ToList();
        if (edges.Count > 0) text.Append('\n');
        foreach (var r in edges) text.Append(r.Source).Append(" -> ").Append(r.Destination).Append(' ').Append(Quote(r.Description)).Append('\n');
        return text.ToString();
    }
}
