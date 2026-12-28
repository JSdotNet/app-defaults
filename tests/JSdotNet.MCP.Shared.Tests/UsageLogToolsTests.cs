using System.Text.Json;
using JSdotNet.MCP.Shared.Logging;
using JSdotNet.MCP.Shared.Tools;
using Microsoft.Extensions.Time.Testing;

namespace JSdotNet.MCP.Shared.Tests;

public sealed class UsageLogToolsTests
{
    private static UsageLogEntry MakeEntry(string tool)
        => new(DateTimeOffset.UtcNow, tool, [], [], 0, true, null);

    [Fact]
    public async Task GetUsageLogsAsync_ReturnsSerialisedJsonArray()
    {
        var log = new FakeUsageLog();
        log.Entries.Add(MakeEntry("list_guides"));

        var result = await UsageLogTools.GetUsageLogsAsync(log, TimeProvider.System, 10, ct: CancellationToken.None);

        var entries = JsonSerializer.Deserialize<JsonElement[]>(result)!;
        Assert.Single(entries);
        Assert.Equal("list_guides", entries[0].GetProperty("toolName").GetString());
    }

    [Fact]
    public async Task GetUsageLogsAsync_EmptyLog_ReturnsEmptyArray()
    {
        var log = new FakeUsageLog();

        var result = await UsageLogTools.GetUsageLogsAsync(log, TimeProvider.System, 10, ct: CancellationToken.None);

        var entries = JsonSerializer.Deserialize<JsonElement[]>(result)!;
        Assert.Empty(entries);
    }

    [Fact]
    public async Task GetUsageLogsAsync_DefaultCount_Returns20Entries()
    {
        var log = new FakeUsageLog();
        for (var i = 0; i < 30; i++)
            log.Entries.Add(MakeEntry($"tool-{i}"));

        var result = await UsageLogTools.GetUsageLogsAsync(log, TimeProvider.System, ct: TestContext.Current.CancellationToken);

        var entries = JsonSerializer.Deserialize<JsonElement[]>(result)!;
        Assert.Equal(20, entries.Length);
    }

    [Fact]
    public async Task GetUsageLogsAsync_CountBelowOne_ClampsTo1()
    {
        var log = new FakeUsageLog();
        for (var i = 0; i < 5; i++)
            log.Entries.Add(MakeEntry($"tool-{i}"));

        var result = await UsageLogTools.GetUsageLogsAsync(log, TimeProvider.System, 0, ct: CancellationToken.None);

        var entries = JsonSerializer.Deserialize<JsonElement[]>(result)!;
        Assert.Single(entries);
    }

    [Fact]
    public async Task GetUsageLogsAsync_CountAboveMaximum_ClampsToMaximum()
    {
        var log = new FakeUsageLog();
        for (var i = 0; i < 510; i++)
            log.Entries.Add(MakeEntry($"tool-{i}"));

        var result = await UsageLogTools.GetUsageLogsAsync(log, TimeProvider.System, 1000, ct: TestContext.Current.CancellationToken);

        Assert.Equal(500, JsonSerializer.Deserialize<JsonElement[]>(result)!.Length);
    }

    [Fact]
    public async Task GetUsageLogsAsync_Days_LeavesOutOlderEntries()
    {
        var now = new DateTimeOffset(2026, 1, 15, 12, 0, 0, TimeSpan.Zero);
        var log = new FakeUsageLog();
        log.Entries.Add(MakeEntry("old") with { Timestamp = now.AddDays(-7).AddTicks(-1) });
        log.Entries.Add(MakeEntry("recent") with { Timestamp = now.AddDays(-7) });

        var result = await UsageLogTools.GetUsageLogsAsync(log, new FakeTimeProvider(now), 100, 7, TestContext.Current.CancellationToken);

        var entry = Assert.Single(JsonSerializer.Deserialize<JsonElement[]>(result)!);
        Assert.Equal("recent", entry.GetProperty("toolName").GetString());
    }

    [Fact]
    public async Task GetUsageLogsAsync_ReturnsJsonWithCamelCaseProperties()
    {
        var log = new FakeUsageLog();
        log.Entries.Add(MakeEntry("search_guides"));

        var result = await UsageLogTools.GetUsageLogsAsync(log, TimeProvider.System, 10, ct: CancellationToken.None);

        Assert.Contains("toolName", result);
        Assert.Contains("succeeded", result);
    }

    [Fact]
    public async Task GetUsageLogsAsync_ReturnsCompactJson()
    {
        var log = new FakeUsageLog();
        log.Entries.Add(MakeEntry("get_guide"));

        var result = await UsageLogTools.GetUsageLogsAsync(log, TimeProvider.System, 10, ct: TestContext.Current.CancellationToken);

        Assert.DoesNotContain("\n", result);
    }
}
