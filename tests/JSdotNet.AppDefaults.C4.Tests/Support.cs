using JSdotNet.AppDefaults.C4.Containers;

namespace JSdotNet.AppDefaults.C4.Tests;

/// <summary>A throwaway repository folder, removed on dispose.</summary>
internal sealed class TempRepository : IDisposable
{
    public TempRepository() => Directory.CreateDirectory(Root);

    public string Root { get; } = Path.Join(Path.GetTempPath(), "jsdotnet-c4-" + Guid.NewGuid().ToString("N"));

    public string PathOf(string relative) => Path.GetFullPath(relative, Root);

    public void Put(string relative, string text)
    {
        var path = PathOf(relative);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
    }

    public string Read(string relative) => File.ReadAllText(PathOf(relative));

    public bool Exists(string relative) => File.Exists(PathOf(relative));

    public void Dispose()
    {
        try { Directory.Delete(Root, recursive: true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }
}

internal static class Fixture
{
    public static string PathOf(params string[] parts) => Path.Join([AppContext.BaseDirectory, "fixtures", .. parts]);

    public static string Read(params string[] parts) => File.ReadAllText(PathOf(parts)).Replace("\r\n", "\n", StringComparison.Ordinal);
}

/// <summary>One finished run of the command line.</summary>
internal sealed record Run(int ExitCode, string Output, string Error);

/// <summary>Records each command and answers it from a script, so no Aspire CLI is needed.</summary>
internal sealed class FakeRunner(Func<IReadOnlyList<string>, ProcessResult> answer) : IProcessRunner
{
    public List<IReadOnlyList<string>> Calls { get; } = [];

    public Task<ProcessResult> RunAsync(string fileName, IReadOnlyList<string> arguments, string workingDirectory, CancellationToken cancellationToken)
    {
        Calls.Add([fileName, .. arguments]);
        return Task.FromResult(answer(arguments));
    }
}

internal static class Command
{
    public static async Task<Run> RunAsync(string root, IProcessRunner? runner = null, string stdin = "", params string[] args)
    {
        using var output = new StringWriter();
        using var error = new StringWriter();
        var code = await Cli.RunAsync(args, output, error, runner ?? new FakeRunner(_ => throw new InvalidOperationException("no process expected")), new StringReader(stdin), root, TestContext.Current.CancellationToken);
        return new Run(code, output.ToString(), error.ToString());
    }
}
