using System.Text.Json;

namespace JSdotNet.MCP.Shared.Logging;

/// <summary>
/// Persists usage log entries as JSON Lines (one JSON object per line) in a per-process
/// file so concurrent MCP server instances never write to the same file. Reading covers the
/// files of every process in the folder.
/// </summary>
public sealed class JsonFileUsageLog : IUsageLog
{
    private const string FilePattern = "usage*.jsonl";

    private readonly string _filePath;
    private readonly string? _repository;
    private readonly SemaphoreSlim _lock = new(1, 1);

    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = false,
    };

    /// <param name="filePath">This process's log file.</param>
    /// <param name="repository">The repository the server runs for, recorded with each entry; null when unknown.</param>
    public JsonFileUsageLog(string filePath, string? repository = null)
    {
        _filePath = Path.GetFullPath(filePath);
        _repository = repository;
        var dir = Path.GetDirectoryName(_filePath);
        if (!string.IsNullOrEmpty(dir))
            Directory.CreateDirectory(dir);
    }

    public async ValueTask RecordAsync(UsageLogEntry entry, CancellationToken ct = default)
    {
        var line = JsonSerializer.Serialize(entry with { Repository = entry.Repository ?? _repository }, SerializerOptions);
        await _lock.WaitAsync(ct);
        try
        {
            await File.AppendAllTextAsync(_filePath, line + Environment.NewLine, ct);
        }
        finally
        {
            _lock.Release();
        }
    }

    public async Task<IReadOnlyList<UsageLogEntry>> GetRecentAsync(int count, CancellationToken ct = default)
    {
        await _lock.WaitAsync(ct);
        try
        {
            var folder = Path.GetDirectoryName(_filePath)!;
            if (!Directory.Exists(folder)) return [];

            var entries = new List<UsageLogEntry>();
            foreach (var file in Directory.EnumerateFiles(folder, FilePattern))
                entries.AddRange(await ReadAsync(file, ct));

            return entries.OrderBy(e => e.Timestamp).TakeLast(count).ToList();
        }
        finally
        {
            _lock.Release();
        }
    }

    // Another server process may be appending to its file, so share writing; skip a file that cannot be read.
    private static async Task<IReadOnlyList<UsageLogEntry>> ReadAsync(string file, CancellationToken ct)
    {
        try
        {
            await using var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var reader = new StreamReader(stream);
            var entries = new List<UsageLogEntry>();
            while (await reader.ReadLineAsync(ct) is { } line)
            {
                if (!string.IsNullOrWhiteSpace(line) && TryDeserialize(line) is { } entry) entries.Add(entry);
            }

            return entries;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }

    /// <summary>Returns the path of the log file for this process.</summary>
    public string FilePath => _filePath;

    private static UsageLogEntry? TryDeserialize(string line)
    {
        try
        {
            return JsonSerializer.Deserialize<UsageLogEntry>(line, SerializerOptions);
        }
        catch
        {
            return null;
        }
    }
}
