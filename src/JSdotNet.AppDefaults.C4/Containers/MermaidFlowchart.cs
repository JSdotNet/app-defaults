using System.Text.RegularExpressions;

namespace JSdotNet.AppDefaults.C4.Containers;

/// <summary>A reference between two flowchart nodes.</summary>
internal sealed record FlowEdge(string From, string To);

/// <summary>
/// The resources and references of the Mermaid flowchart <c>aspire describe --format mermaid</c>
/// prints: positional <c>resourceN</c> ids labelled by resource name, and an arrow per reference.
/// </summary>
internal sealed partial class MermaidFlowchart
{
    /// <summary>Each node id and its resource name: its label, or its id when it has none, in first-seen order.</summary>
    public OrderedDictionary<string, string> Resources { get; } = new(StringComparer.Ordinal);

    public List<FlowEdge> Edges { get; } = [];

    /// <summary>Lines this reader skipped, for the run's report.</summary>
    public List<string> Problems { get; } = [];

    [GeneratedRegex(@"\s*(?:<?-{2,}>|<?-\.+->|<?={2,}>|-{3,}|-\.+-|={3,})(?:\|[^|]*\|)?\s*")]
    private static partial Regex Arrow();

    [GeneratedRegex("""^([A-Za-z0-9_][A-Za-z0-9_-]*)\s*(?:(?:\[\[|\[\(|\(\(|\(\[|\[/|\[\\|\{\{|\[|\(|\{|>)\s*(?:"([^"]*)"|([^\]\)\}"]*?))\s*(?:\]\]|\)\]|\)\)|\]\)|/\]|\\\]|\}\}|\]|\)|\}))?$""")]
    private static partial Regex Node();

    [GeneratedRegex(@"^(?:classDef|class|style|linkStyle|click|direction|subgraph|end|accTitle|accDescr)\b")]
    private static partial Regex Ignored();

    [GeneratedRegex(@"^(?:flowchart|graph)\b", RegexOptions.IgnoreCase)]
    private static partial Regex Header();

    [GeneratedRegex(@";\s*$")]
    private static partial Regex TrailingSemicolon();

    [GeneratedRegex(@"\s*&\s*")]
    private static partial Regex Ampersand();

    public static MermaidFlowchart Parse(string? text)
    {
        var chart = new MermaidFlowchart();
        var lines = Paths.Lf(text ?? string.Empty).Split('\n');
        var header = false;
        for (var k = 0; k < lines.Length; k++)
        {
            var line = TrailingSemicolon().Replace(lines[k], string.Empty).Trim();
            var lineNo = k + 1;
            if (line.Length == 0 || line.StartsWith("%%", StringComparison.Ordinal)) continue;
            if (!header)
            {
                if (Header().IsMatch(line))
                {
                    header = true;
                    continue;
                }

                chart.Problems.Add($"line {lineNo}: the describe output opens with `flowchart` or `graph`; `{line}` was skipped");
                continue;
            }

            if (Ignored().IsMatch(line)) continue;
            var parts = Arrow().Split(line);
            if (parts.Length == 1)
            {
                chart.AddNode(line, lineNo);
                continue;
            }

            var ids = parts.Select(p => Ampersand().Split(p).Select(q => chart.AddNode(q, lineNo)).ToList()).ToList();
            for (var i = 0; i + 1 < ids.Count; i++)
                foreach (var from in ids[i])
                    foreach (var to in ids[i + 1])
                        if (from is not null && to is not null) chart.Edges.Add(new FlowEdge(from, to));
        }

        if (!header) chart.Problems.Add("the describe output holds no `flowchart`; nothing was read");
        return chart;
    }

    private string? AddNode(string raw, int lineNo)
    {
        var m = Node().Match(raw.Trim());
        if (!m.Success)
        {
            Problems.Add($"line {lineNo}: `{raw.Trim()}` is not a node this reader understands; it was skipped");
            return null;
        }

        var id = m.Groups[1].Value;
        var label = m.Groups[2].Success ? m.Groups[2].Value
            : m.Groups[3].Success && m.Groups[3].Value.Length > 0 ? m.Groups[3].Value.Trim()
            : null;
        if (label is not null) Resources[id] = label;
        else Resources.TryAdd(id, id);
        return id;
    }
}
