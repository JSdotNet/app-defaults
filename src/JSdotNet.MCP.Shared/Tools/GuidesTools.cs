using System.ComponentModel;
using System.Text.Json;
using JSdotNet.MCP.Shared.Abstractions;
using JSdotNet.MCP.Shared.Logging;
using Microsoft.Extensions.Logging;
using ModelContextProtocol.Server;

namespace JSdotNet.MCP.Shared.Tools;

[McpServerToolType]
public sealed partial class GuidesTools(IDocumentCatalog catalog, IUsageLog usageLog, TimeProvider timeProvider, ILogger<GuidesTools> logger)
{
    [McpServerTool(Name = "list_guides"), Description("Retrieves the complete catalog of all available documentation, including ADRs, designs, structures, AI setup, config, and technology ratings. Returns id, title, category, description, relative path, and tags for each document. Use this to get a full overview of available guidance before deciding which documents to read in detail.")]
    public async Task<string> ListGuidesAsync(CancellationToken ct)
    {
        string[] ids = [];
        var succeeded = false;
        string? errorMessage = null;
        try
        {
            var docs = (await catalog.ListDocumentsAsync(ct))
                .Select(d => new { d.Id, d.Title, d.Description, d.Category, d.RelativePath, d.Tags })
                .ToList();
            ids = docs.Select(d => d.Id).ToArray();
            succeeded = true;
            return JsonSerializer.Serialize(docs);
        }
        catch (Exception ex) when (Capture(ex, out errorMessage))
        {
            LogListGuidesFailed(ex);
            throw;
        }
        finally
        {
            await TryRecordAsync("list_guides", [], ids, succeeded, errorMessage, ct);
        }
    }

    [McpServerTool(Name = "list_guides_by_type"), Description("Retrieves all documents belonging to a specific category. Valid categories are: 'adrs' (Architecture Decision Records with the standing choice, its reasons, rejected alternatives, consequences and history), 'designs' (exploratory design documents and diagrams), 'structures' (canonical project scaffolds and templates), 'ai' (instruction-file setup and skill authoring), 'config' (configuration file guidelines, e.g. github-app.yml), and 'tech' (technology ratings). Use this when you know the type of guidance you need rather than searching by keyword.")]
    public async Task<string> ListGuidesByTypeAsync([Description("Category to filter by")] string category, CancellationToken ct)
    {
        string[] ids = [];
        var succeeded = false;
        string? errorMessage = null;
        try
        {
            var docs = (await catalog.ListDocumentsAsync(ct))
                .Where(d => string.Equals(d.Category.Split('/')?.FirstOrDefault() ?? string.Empty, category, StringComparison.OrdinalIgnoreCase))
                .Select(d => new { d.Id, d.Title, d.Description, d.Category, d.RelativePath, d.Tags })
                .ToList();
            ids = docs.Select(d => d.Id).ToArray();
            succeeded = true;
            return JsonSerializer.Serialize(docs);
        }
        catch (Exception ex) when (Capture(ex, out errorMessage))
        {
            LogListGuidesByTypeFailed(ex, category);
            throw;
        }
        finally
        {
            await TryRecordAsync("list_guides_by_type", new() { ["category"] = category }, ids, succeeded, errorMessage, ct);
        }
    }

    [McpServerTool(Name = "search_guides"), Description("Searches the document catalog by matching a query against document titles, IDs, paths, and descriptions (case-insensitive). Returns all matching documents with full metadata. Use this when you have a keyword or concept in mind (e.g. 'logging', 'persistence', 'value object') and want to discover all relevant guidance without knowing exact document IDs or categories.")]
    public async Task<string> SearchGuidesAsync([Description("Search query")] string query, CancellationToken ct)
    {
        string[] ids = [];
        var succeeded = false;
        string? errorMessage = null;
        try
        {
            var docs = (await catalog.SearchAsync(query, ct))
                .Select(d => new { d.Id, d.Title, d.Description, d.Category, d.RelativePath, d.Tags })
                .ToList();
            ids = docs.Select(d => d.Id).ToArray();
            succeeded = true;
            return JsonSerializer.Serialize(docs);
        }
        catch (Exception ex) when (Capture(ex, out errorMessage))
        {
            LogSearchGuidesFailed(ex, query);
            throw;
        }
        finally
        {
            await TryRecordAsync("search_guides", new() { ["query"] = query }, ids, succeeded, errorMessage, ct);
        }
    }

    [McpServerTool(Name = "search_guides_by_tag"), Description("Finds all documents annotated with a specific tag (e.g. 'persistence', 'resilience', 'domain', 'testing', 'cqrs'). Tag-based search is more precise than text search and maps directly to architectural concerns and cross-cutting topics. Use this when you need all guidance related to a specific architectural area or concern rather than a free-text keyword.")]
    public async Task<string> SearchGuidesByTagAsync([Description("Tag to filter by")] string tag, CancellationToken ct)
    {
        string[] ids = [];
        var succeeded = false;
        string? errorMessage = null;
        try
        {
            var docs = (await catalog.SearchByTagAsync(tag, ct))
                .Select(d => new { d.Id, d.Title, d.Description, d.Category, d.RelativePath, d.Tags })
                .ToList();
            ids = docs.Select(d => d.Id).ToArray();
            succeeded = true;
            return JsonSerializer.Serialize(docs);
        }
        catch (Exception ex) when (Capture(ex, out errorMessage))
        {
            LogSearchGuidesByTagFailed(ex, tag);
            throw;
        }
        finally
        {
            await TryRecordAsync("search_guides_by_tag", new() { ["tag"] = tag }, ids, succeeded, errorMessage, ct);
        }
    }

    [McpServerTool(Name = "get_guide"), Description("Fetches the complete Markdown content of a specific document by its ID. Use this after listing or searching to read the full text of an ADR (including decision rationale and consequences), a recommendation, a design document, or a project structure template. Always call this before implementing anything that may be governed by an existing ADR or recommendation.")]
    public async Task<string> GetGuideAsync([Description("Document id")] string id, CancellationToken ct)
    {
        var succeeded = false;
        string? errorMessage = null;
        try
        {
            var content = await catalog.GetContentAsync(id, ct);
            succeeded = true;
            return content;
        }
        catch (Exception ex) when (Capture(ex, out errorMessage))
        {
            LogGetGuideFailed(ex, id);
            throw;
        }
        finally
        {
            await TryRecordAsync("get_guide", new() { ["id"] = id }, succeeded ? [id] : [], succeeded, errorMessage, ct);
        }
    }

    private async ValueTask TryRecordAsync(
        string toolName,
        Dictionary<string, string> parameters,
        string[] resultDocumentIds,
        bool succeeded,
        string? errorMessage,
        CancellationToken ct)
    {
        try
        {
            await usageLog.RecordAsync(new UsageLogEntry(
                timeProvider.GetUtcNow(),
                toolName,
                parameters,
                resultDocumentIds,
                resultDocumentIds.Length,
                succeeded,
                errorMessage), ct);
        }
        catch (Exception ex)
        {
            LogUsageRecordFailed(ex, toolName);
        }
    }

    // Exception filter that always returns false: captures the message without swallowing the exception.
    private static bool Capture(Exception ex, out string? message)
    {
        message = ex.Message;
        return false;
    }

    [LoggerMessage(LogLevel.Error, "Error in list_guides")]
    private partial void LogListGuidesFailed(Exception exception);

    [LoggerMessage(LogLevel.Error, "Error in list_guides_by_type for category {Category}")]
    private partial void LogListGuidesByTypeFailed(Exception exception, string category);

    [LoggerMessage(LogLevel.Error, "Error in search_guides for query {Query}")]
    private partial void LogSearchGuidesFailed(Exception exception, string query);

    [LoggerMessage(LogLevel.Error, "Error in search_guides_by_tag for tag {Tag}")]
    private partial void LogSearchGuidesByTagFailed(Exception exception, string tag);

    [LoggerMessage(LogLevel.Error, "Error in get_guide for id {Id}")]
    private partial void LogGetGuideFailed(Exception exception, string id);

    [LoggerMessage(LogLevel.Error, "Failed to write usage log entry for {ToolName}")]
    private partial void LogUsageRecordFailed(Exception exception, string toolName);
}
