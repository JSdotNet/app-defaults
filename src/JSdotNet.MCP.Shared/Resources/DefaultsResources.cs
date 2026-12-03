using JSdotNet.MCP.Shared.Abstractions;
using JSdotNet.MCP.Shared.Skills;
using ModelContextProtocol;
using ModelContextProtocol.Protocol;

namespace JSdotNet.MCP.Shared.Resources;

/// <summary>
/// Serves every catalog document as an MCP resource at
/// <c>defaults://&lt;relative path without .md&gt;</c>, e.g. <c>defaults://arc42/adr/0003-aspire</c>.
/// The resource name is the document id, so every response stays traceable to its source.
/// Each file of an embedded skill is listed beside them at <c>skill://&lt;name&gt;/&lt;file&gt;</c>.
/// </summary>
public static class DefaultsResources
{
    /// <summary>The URI scheme prefix of every defaults resource.</summary>
    public const string Scheme = "defaults://";

    /// <summary>The MIME type every document is served as.</summary>
    public const string MarkdownMimeType = "text/markdown";

    /// <summary>The resource URI of a document.</summary>
    public static string ToUri(DocumentInfo document)
    {
        var path = document.RelativePath.Replace('\\', '/').TrimStart('/');
        if (path.EndsWith(".md", StringComparison.OrdinalIgnoreCase))
        {
            path = path[..^3];
        }

        return Scheme + path;
    }

    /// <summary>Lists every document and skill file as a resource, cacheable for <paramref name="timeToLive"/>.</summary>
    public static ValueTask<ListResourcesResult> ListAsync(
        IDocumentCatalog catalog, TimeSpan timeToLive, CancellationToken cancellationToken = default)
        => ListAsync(catalog, SkillCatalog.Skills, timeToLive, cancellationToken);

    /// <summary>Lists every document and each file of <paramref name="skills"/> as a resource.</summary>
    public static async ValueTask<ListResourcesResult> ListAsync(
        IDocumentCatalog catalog, IReadOnlyList<ServedSkill> skills, TimeSpan timeToLive, CancellationToken cancellationToken = default)
    {
        var docs = await catalog.ListDocumentsAsync(cancellationToken).ConfigureAwait(false);
        return new ListResourcesResult
        {
            Resources = [.. docs.Select(ToResource), .. skills.SelectMany(ToResources)],
            TimeToLive = timeToLive,
        };
    }

    /// <summary>Reads the document a <c>defaults://</c> URI names, or the skill file a <c>skill://</c> URI names.</summary>
    /// <exception cref="McpProtocolException">Nothing has that URI.</exception>
    public static ValueTask<ReadResourceResult> ReadAsync(
        IDocumentCatalog catalog, string? uri, TimeSpan timeToLive, CancellationToken cancellationToken = default)
        => ReadAsync(catalog, SkillCatalog.Skills, uri, timeToLive, cancellationToken);

    /// <summary>Reads a document, or a file of one of <paramref name="skills"/>, by its URI.</summary>
    /// <exception cref="McpProtocolException">Nothing has that URI.</exception>
    public static async ValueTask<ReadResourceResult> ReadAsync(
        IDocumentCatalog catalog, IReadOnlyList<ServedSkill> skills, string? uri, TimeSpan timeToLive, CancellationToken cancellationToken = default)
    {
        foreach (var skill in skills)
        {
            foreach (var (file, text) in skill.Files)
            {
                var skillUri = SkillCatalog.ToUri(skill.Name, file);
                if (string.Equals(skillUri, uri, StringComparison.OrdinalIgnoreCase))
                {
                    return new ReadResourceResult
                    {
                        Contents = [new TextResourceContents { Uri = skillUri, MimeType = MarkdownMimeType, Text = text }],
                        TimeToLive = timeToLive,
                    };
                }
            }
        }

        var docs = await catalog.ListDocumentsAsync(cancellationToken).ConfigureAwait(false);
        var doc = docs.FirstOrDefault(d => string.Equals(ToUri(d), uri, StringComparison.OrdinalIgnoreCase))
            ?? throw new McpProtocolException($"Resource '{uri}' not found", McpErrorCode.ResourceNotFound);

        var content = await catalog.GetContentAsync(doc.Id, cancellationToken).ConfigureAwait(false);
        return new ReadResourceResult
        {
            Contents = [new TextResourceContents { Uri = ToUri(doc), MimeType = MarkdownMimeType, Text = content }],
            TimeToLive = timeToLive,
        };
    }

    private static IEnumerable<Resource> ToResources(ServedSkill skill) =>
        skill.Files.Select(f => new Resource
        {
            Uri = SkillCatalog.ToUri(skill.Name, f.Key),
            Name = f.Key == ServedSkill.SkillFile ? skill.Name : $"{skill.Name}/{Path.GetFileNameWithoutExtension(f.Key)}",
            Title = f.Key == ServedSkill.SkillFile ? $"Skill: {skill.Name}" : $"Skill: {skill.Name}, {f.Key}",
            Description = f.Key == ServedSkill.SkillFile ? skill.Description : $"The tables and rules the {skill.Name} skill points at.",
            MimeType = MarkdownMimeType,
        });

    private static Resource ToResource(DocumentInfo doc) => new()
    {
        Uri = ToUri(doc),
        Name = doc.Id,
        Title = doc.Title,
        Description = doc.Description,
        MimeType = MarkdownMimeType,
    };
}
