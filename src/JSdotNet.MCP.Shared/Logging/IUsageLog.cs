namespace JSdotNet.MCP.Shared.Logging;

/// <summary>
/// Records tool invocations so usage can be analysed later to improve the server.
/// </summary>
public interface IUsageLog
{
    /// <summary>Append a single tool invocation record.</summary>
    ValueTask RecordAsync(UsageLogEntry entry, CancellationToken ct = default);

    /// <summary>Return the most recent <paramref name="count"/> entries of every server process, in chronological order.</summary>
    Task<IReadOnlyList<UsageLogEntry>> GetRecentAsync(int count, CancellationToken ct = default);
}
