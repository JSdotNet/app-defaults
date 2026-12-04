namespace JSdotNet.AppDefaults.C4;

/// <summary>
/// What the generators read from a devbook chapter: its <c>#</c> heading and its <c>```meta</c>
/// blocks, each a set of <c>key: value</c> lines whose list values are flow lists.
/// </summary>
internal sealed class DevbookChapter
{
    private DevbookChapter(string? title, List<Dictionary<string, string>> metaBlocks) => (Title, MetaBlocks) = (title, metaBlocks);

    /// <summary>The text of the first level-one heading, or null.</summary>
    public string? Title { get; }

    /// <summary>Every meta block in order; the first is the chapter's own.</summary>
    public IReadOnlyList<Dictionary<string, string>> MetaBlocks { get; }

    /// <summary>The chapter's own meta block, the first; null when it has none.</summary>
    public Dictionary<string, string>? Meta => MetaBlocks.Count > 0 ? MetaBlocks[0] : null;

    public static DevbookChapter Parse(string text)
    {
        string? title = null;
        var blocks = new List<Dictionary<string, string>>();
        Dictionary<string, string>? open = null;
        var fenced = false;
        foreach (var raw in Paths.Lf(text).Split('\n'))
        {
            var line = raw.Trim();
            if (open is not null)
            {
                if (line.StartsWith("```", StringComparison.Ordinal))
                {
                    blocks.Add(open);
                    open = null;
                    continue;
                }

                var colon = line.IndexOf(':', StringComparison.Ordinal);
                if (colon > 0) open[line[..colon].Trim()] = line[(colon + 1)..].Trim();
                continue;
            }

            if (line == "```meta")
            {
                open = new Dictionary<string, string>(StringComparer.Ordinal);
            }
            else if (line.StartsWith("```", StringComparison.Ordinal))
            {
                fenced = !fenced;
            }
            else if (!fenced && title is null && raw.StartsWith("# ", StringComparison.Ordinal))
            {
                title = raw[2..].Trim();
            }
        }

        return new DevbookChapter(title, blocks);
    }

    /// <summary>A flow list, <c>["a", "b"]</c> or <c>[a, b]</c>, or a single value, as its plain strings.</summary>
    public static List<string> List(Dictionary<string, string>? meta, string key)
    {
        if (meta is null || !meta.TryGetValue(key, out var value)) return [];
        value = value.Trim();
        if (!value.StartsWith('[') || !value.EndsWith(']')) return value.Length == 0 ? [] : [Unquote(value)];
        return value[1..^1]
            .Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .Select(Unquote)
            .Where(v => v.Length > 0)
            .ToList();
    }

    private static string Unquote(string value) =>
        value.Length >= 2 && (value[0] == '"' || value[0] == '\'') && value[^1] == value[0] ? value[1..^1] : value;
}
