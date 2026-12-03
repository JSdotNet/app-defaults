using System.Reflection;
using ModelContextProtocol.Server;

namespace JSdotNet.MCP.Shared.Skills;

/// <summary>A plugin skill the server serves: its <c>SKILL.md</c> front matter and every file beside it.</summary>
/// <param name="Name">The skill's <c>name</c>, also its prompt name.</param>
/// <param name="Description">The skill's <c>description</c>.</param>
/// <param name="Files">Each file of the skill by its name, <c>SKILL.md</c> first.</param>
public sealed record ServedSkill(string Name, string Description, IReadOnlyList<KeyValuePair<string, string>> Files)
{
    /// <summary>The <c>SKILL.md</c> file name.</summary>
    public const string SkillFile = "SKILL.md";

    /// <summary>The prompt text: <c>SKILL.md</c> without its front matter, then each file beside it, each under its source URI.</summary>
    public string PromptText()
    {
        var parts = Files.Select(f => $"<!-- source: {SkillCatalog.ToUri(Name, f.Key)} -->\n{(f.Key == SkillFile ? SkillCatalog.WithoutFrontMatter(f.Value) : f.Value).Trim()}");
        return string.Join("\n\n---\n\n", parts) + "\n";
    }
}

/// <summary>
/// The plugin skills this server also serves (ADR 0011), embedded at build time from
/// <c>plugins/app-defaults/skills/</c> as <c>skills/&lt;name&gt;/&lt;file&gt;</c>, so a client without
/// the plugin still gets each one: as a prompt named for the skill and as <c>skill://</c> resources.
/// </summary>
public static class SkillCatalog
{
    /// <summary>The URI scheme prefix of every skill resource.</summary>
    public const string Scheme = "skill://";

    private const string Prefix = "skills/";

    private static readonly Lazy<IReadOnlyList<ServedSkill>> Embedded = new(() => Load(typeof(SkillCatalog).Assembly));

    /// <summary>Every embedded skill, in name order.</summary>
    public static IReadOnlyList<ServedSkill> Skills => Embedded.Value;

    /// <summary>The resource URI of one file of a skill, e.g. <c>skill://c4-code/SKILL.md</c>.</summary>
    public static string ToUri(string skill, string file) => $"{Scheme}{skill}/{file}";

    /// <summary>One prompt per skill, named and described by its front matter.</summary>
    public static IEnumerable<McpServerPrompt> Prompts() =>
        Skills.Select(skill => McpServerPrompt.Create(
            () => skill.PromptText(),
            new McpServerPromptCreateOptions { Name = skill.Name, Description = skill.Description }));

    /// <summary>The skills embedded in <paramref name="assembly"/> under <c>skills/&lt;name&gt;/</c>.</summary>
    internal static IReadOnlyList<ServedSkill> Load(Assembly assembly)
    {
        var files = new SortedDictionary<string, SortedDictionary<string, string>>(StringComparer.Ordinal);
        foreach (var resource in assembly.GetManifestResourceNames())
        {
            var path = resource.Replace('\\', '/');
            if (!path.StartsWith(Prefix, StringComparison.Ordinal)) continue;
            var parts = path[Prefix.Length..].Split('/');
            if (parts.Length != 2) continue;
            using var stream = assembly.GetManifestResourceStream(resource)!;
            using var reader = new StreamReader(stream);
            if (!files.TryGetValue(parts[0], out var skill)) files[parts[0]] = skill = new SortedDictionary<string, string>(StringComparer.Ordinal);
            skill[parts[1]] = reader.ReadToEnd().Replace("\r\n", "\n", StringComparison.Ordinal);
        }

        var skills = new List<ServedSkill>();
        foreach (var (folder, skill) in files)
        {
            if (!skill.TryGetValue(ServedSkill.SkillFile, out var main)) continue;
            var front = FrontMatter(main);
            var ordered = skill.OrderBy(f => f.Key == ServedSkill.SkillFile ? 0 : 1).ThenBy(f => f.Key, StringComparer.Ordinal).ToList();
            skills.Add(new ServedSkill(front.GetValueOrDefault("name") ?? folder, front.GetValueOrDefault("description") ?? string.Empty, ordered));
        }

        return skills.OrderBy(s => s.Name, StringComparer.Ordinal).ToList();
    }

    /// <summary>The scalar <c>key: value</c> lines of a <c>---</c> front matter block, quotes removed.</summary>
    internal static Dictionary<string, string> FrontMatter(string text)
    {
        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        var lines = text.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
        if (lines.Length == 0 || lines[0].Trim() != "---") return values;
        foreach (var line in lines.Skip(1))
        {
            if (line.Trim() == "---") break;
            var colon = line.IndexOf(':', StringComparison.Ordinal);
            if (colon <= 0 || char.IsWhiteSpace(line[0])) continue;
            var value = line[(colon + 1)..].Trim();
            if (value.Length >= 2 && value[0] == '"' && value[^1] == '"') value = value[1..^1].Replace("\\\"", "\"", StringComparison.Ordinal);
            values[line[..colon].Trim()] = value;
        }

        return values;
    }

    /// <summary>The text after a leading <c>---</c> front matter block, or all of it when it has none.</summary>
    internal static string WithoutFrontMatter(string text)
    {
        text = text.Replace("\r\n", "\n", StringComparison.Ordinal);
        if (!text.StartsWith("---\n", StringComparison.Ordinal)) return text;
        var end = text.IndexOf("\n---", 4, StringComparison.Ordinal);
        if (end < 0) return text;
        var after = text.IndexOf('\n', end + 4);
        return after < 0 ? string.Empty : text[(after + 1)..];
    }
}
