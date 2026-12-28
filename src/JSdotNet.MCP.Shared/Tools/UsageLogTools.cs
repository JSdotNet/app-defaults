using System.ComponentModel;
using System.Text.Json;
using JSdotNet.MCP.Shared.Logging;
using ModelContextProtocol.Server;

namespace JSdotNet.MCP.Shared.Tools;

[McpServerToolType]
public static class UsageLogTools
{
    private const int MaxCount = 500;

    private static readonly JsonSerializerOptions SerializerOptions = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    [McpServerTool(Name = "get_usage_logs"), Description("Returns recent tool-invocation records of this MCP server on this machine, from every session, oldest first. Each entry holds the tool name, input parameters, the document IDs returned, whether the call succeeded, a timestamp and the repository the server ran in (null when unknown). Use this to analyse how the server is used and which searches find nothing; not for looking up guidance.")]
    public static async Task<string> GetUsageLogsAsync(
        IUsageLog usageLog,
        TimeProvider timeProvider,
        [Description("Number of most-recent entries to return (1–500, default 20)")] int count = 20,
        [Description("Only entries of the last this many days; omit for no limit")] int? days = null,
        CancellationToken ct = default)
    {
        var entries = await usageLog.GetRecentAsync(Math.Clamp(count, 1, MaxCount), ct);
        if (days is { } period)
        {
            var from = timeProvider.GetUtcNow() - TimeSpan.FromDays(Math.Clamp(period, 1, 3650));
            entries = [.. entries.Where(e => e.Timestamp >= from)];
        }

        return JsonSerializer.Serialize(entries, SerializerOptions);
    }
}
