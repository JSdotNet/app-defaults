using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace JSdotNet.AppDefaults.Mcp.Tests;

/// <summary>Holds the app-defaults plugin's skills to the guides and conventions they rely on.</summary>
public sealed partial class PluginTests
{
    private static readonly string Root = FindRoot();
    private static readonly string Plugin = Path.Join(Root, "plugins", "app-defaults");

    [Fact]
    public void Skills_NameOnlyGuidesTheIndexHolds()
    {
        using var index = JsonDocument.Parse(File.ReadAllText(Path.Join(Root, "defaults", "index.json")));
        var known = index.RootElement.GetProperty("documents").EnumerateArray()
            .Select(d => d.GetProperty("id").GetString()!)
            .ToHashSet();

        var unknown = Directory.GetFiles(Plugin, "*.md", SearchOption.AllDirectories)
            .SelectMany(file => GuideIds(File.ReadAllText(file))
                .Where(id => !known.Contains(id))
                .Select(id => $"{Path.GetRelativePath(Plugin, file)}: {id}"));

        Assert.Empty(unknown);
    }

    [Fact]
    public void Skills_SayWhenToUseThem()
    {
        var silent = Directory.GetFiles(Path.Join(Plugin, "skills"), "SKILL.md", SearchOption.AllDirectories)
            .Where(file => !File.ReadLines(file).Any(line =>
                line.StartsWith("description:", System.StringComparison.Ordinal)
                && line.Contains("Use when:", System.StringComparison.Ordinal)))
            .Select(file => Path.GetRelativePath(Plugin, file));

        Assert.Empty(silent);
    }

    [Fact]
    public void Manifests_CarryTheSameVersion()
        => Assert.Equal(VersionOf(".claude-plugin"), VersionOf(Path.Join(".github", "plugin")));

    private static IEnumerable<string> GuideIds(string text)
        => AdrId().Matches(text).Select(m => m.Value)
            .Concat(GetGuideCall().Matches(text).Select(m => m.Groups[1].Value))
            .Distinct();

    private static string? VersionOf(string folder)
    {
        using var manifest = JsonDocument.Parse(File.ReadAllText(Path.Join(Plugin, folder, "plugin.json")));
        return manifest.RootElement.GetProperty("version").GetString();
    }

    private static string FindRoot()
    {
        var dir = new DirectoryInfo(System.AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Join(dir.FullName, "JSdotNet.AppDefaults.slnx"))) dir = dir.Parent;
        return dir?.FullName ?? throw new DirectoryNotFoundException("No repository root above the test output.");
    }

    [GeneratedRegex(@"\b(?:\d{2}|\d{4}[a-z]?)-[a-z][a-z-]*[a-z]\b")]
    private static partial Regex AdrId();

    [GeneratedRegex("get_guide\\(\"([^\"]+)\"\\)")]
    private static partial Regex GetGuideCall();
}
