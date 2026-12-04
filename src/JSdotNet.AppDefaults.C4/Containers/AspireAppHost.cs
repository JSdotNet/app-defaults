using System.Diagnostics;
using System.Text.Json;

namespace JSdotNet.AppDefaults.C4.Containers;

/// <summary>What a finished process printed, and its exit code.</summary>
internal sealed record ProcessResult(int ExitCode, string Output, string Error);

/// <summary>Runs a command line to completion.</summary>
internal interface IProcessRunner
{
    Task<ProcessResult> RunAsync(string fileName, IReadOnlyList<string> arguments, string workingDirectory, CancellationToken cancellationToken);
}

/// <summary>Runs a real process, capturing both streams.</summary>
internal sealed class SystemProcessRunner : IProcessRunner
{
    public async Task<ProcessResult> RunAsync(string fileName, IReadOnlyList<string> arguments, string workingDirectory, CancellationToken cancellationToken)
    {
        var start = new ProcessStartInfo(fileName)
        {
            WorkingDirectory = workingDirectory,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        foreach (var argument in arguments) start.ArgumentList.Add(argument);
        start.Environment["NO_COLOR"] = "1";

        using var process = Process.Start(start) ?? throw new InvalidOperationException($"{fileName} did not start");
        var output = process.StandardOutput.ReadToEndAsync(cancellationToken);
        var error = process.StandardError.ReadToEndAsync(cancellationToken);
        await process.WaitForExitAsync(cancellationToken).ConfigureAwait(false);
        return new ProcessResult(process.ExitCode, await output.ConfigureAwait(false), await error.ConfigureAwait(false));
    }
}

/// <summary>
/// One isolated instance of an AppHost, through the Aspire CLI: <c>aspire start --isolated</c>,
/// <c>aspire describe --format mermaid</c>, and always <c>aspire stop</c> of exactly that instance.
/// </summary>
internal static class AspireAppHost
{
    private static readonly string[] Quiet = ["--non-interactive", "--nologo"];

    /// <summary>
    /// The describe output of a fresh isolated instance of <paramref name="appHost"/>, which is
    /// stopped before this returns whether or not the describe succeeded.
    /// </summary>
    /// <exception cref="InvalidOperationException">The instance did not start or describe.</exception>
    public static async Task<string> DescribeAsync(IProcessRunner runner, string aspire, string appHost, string root, TextWriter error, CancellationToken cancellationToken)
    {
        var started = await runner.RunAsync(aspire, ["start", "--apphost", appHost, "--isolated", "--format", "Json", .. Quiet], root, cancellationToken).ConfigureAwait(false);
        var pid = ProcessIdOf(started.Output);
        try
        {
            if (started.ExitCode != 0 || pid is null)
                throw new InvalidOperationException($"`aspire start --isolated` failed (exit {started.ExitCode}): {Last(started.Error, started.Output)}");

            var described = await runner.RunAsync(aspire, ["describe", "--apphost", appHost, "--format", "Mermaid", .. Quiet], root, cancellationToken).ConfigureAwait(false);
            if (described.ExitCode != 0)
                throw new InvalidOperationException($"`aspire describe` failed (exit {described.ExitCode}): {Last(described.Error, described.Output)}");
            return described.Output;
        }
        finally
        {
            if (pid is not null)
            {
                // Never cancelled: an instance left running holds ports and containers.
                var stopped = await runner.RunAsync(aspire, ["stop", "--apphost", appHost, "--pid", pid, .. Quiet], root, CancellationToken.None).ConfigureAwait(false);
                if (stopped.ExitCode != 0)
                    error.WriteLine($"containers: `aspire stop --pid {pid}` failed (exit {stopped.ExitCode}); stop the AppHost by hand: {Last(stopped.Error, stopped.Output)}");
            }
        }
    }

    // `aspire start --format Json` prints { "appHostPid": …, … }; the stop names that process.
    internal static string? ProcessIdOf(string output)
    {
        var at = output.IndexOf('{', StringComparison.Ordinal);
        if (at < 0) return null;
        try
        {
            using var json = JsonDocument.Parse(output[at..]);
            return json.RootElement.TryGetProperty("appHostPid", out var pid) && pid.TryGetInt32(out var value) && value > 0
                ? value.ToString(System.Globalization.CultureInfo.InvariantCulture)
                : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static string Last(string error, string output)
    {
        var text = string.IsNullOrWhiteSpace(error) ? output : error;
        return text.Trim().Split('\n').LastOrDefault()?.Trim() ?? string.Empty;
    }
}
