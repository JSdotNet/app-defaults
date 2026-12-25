using System.Text.Json;
using JSdotNet.Generators.C4.Code;
using JSdotNet.Generators.C4.Components;
using JSdotNet.Generators.C4.Containers;

namespace JSdotNet.Generators.C4;

/// <summary>
/// <c>jsdotnet-c4 &lt;level&gt; [options]</c>: one command per generated C4 level. Exit codes:
/// 0 written or current, 1 drift under <c>--check</c>, 2 a bad argument, 3 a source that did not
/// load whole, so nothing was compared or written.
/// </summary>
internal static class Cli
{
    public const string Usage = """
        usage: jsdotnet-c4 <level> [options]
          containers [--root <repo>] (--apphost <project> | --describe <file>|-) [--map <file>] [--output <file>] [--aspire <cli>] [--check]
          components [--root <repo>] [--blocks <folder>] [--domain <folder>] [--output <file>] [--check]
          code --solution <path> [--root <repo>] [--markers <root>,<entity>,<value>,<event>] [--check]
        """;

    public static Task<int> RunAsync(string[] args, TextWriter output, TextWriter error) =>
        RunAsync(args, output, error, new SystemProcessRunner(), Console.In, Directory.GetCurrentDirectory(), CancellationToken.None);

    public static async Task<int> RunAsync(
        IReadOnlyList<string> args, TextWriter output, TextWriter error, IProcessRunner runner, TextReader input, string currentDirectory, CancellationToken cancellationToken)
    {
        try
        {
            return args.Count == 0 ? Fail("a level is required", error) : args[0] switch
            {
                "containers" => await ContainersAsync(args.Skip(1).ToList(), output, error, runner, input, currentDirectory, cancellationToken).ConfigureAwait(false),
                "components" => Components(args.Skip(1).ToList(), output, error, currentDirectory),
                "code" => await CodeAsync(args.Skip(1).ToList(), output, error, currentDirectory, cancellationToken).ConfigureAwait(false),
                "-h" or "--help" or "help" => Help(output),
                _ => Fail($"unknown level: {args[0]}", error),
            };
        }
        catch (ArgumentException e)
        {
            return Fail(e.Message, error);
        }
    }

    private static async Task<int> ContainersAsync(
        List<string> args, TextWriter output, TextWriter error, IProcessRunner runner, TextReader input, string currentDirectory, CancellationToken cancellationToken)
    {
        var a = Arguments.Parse(args, ["--root", "--apphost", "--describe", "--map", "--output", "--aspire"], ["--check"]);
        var root = a.Root(currentDirectory);
        var architecture = ArchitectureFolder.Of(root);
        var appHost = a.Value("--apphost");
        var describePath = a.Value("--describe");
        if ((appHost is null) == (describePath is null))
            throw new ArgumentException("containers: give one of --apphost <project>, which runs an isolated instance, or --describe <file>, the output of `aspire describe --format mermaid` (`-` reads stdin)");

        var mapPath = Path.GetFullPath(a.Value("--map") ?? architecture.AspireMap, root);
        JsonElement map;
        try
        {
            using var json = JsonDocument.Parse(File.ReadAllText(mapPath));
            map = json.RootElement.Clone();
        }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException)
        {
            error.WriteLine($"containers: cannot read the mapping file {Paths.Relative(root, mapPath)}: {e.Message}");
            return 2;
        }

        string describe;
        if (describePath is not null)
        {
            describe = describePath == "-"
                ? await input.ReadToEndAsync(cancellationToken).ConfigureAwait(false)
                : await File.ReadAllTextAsync(Path.GetFullPath(describePath, currentDirectory), cancellationToken).ConfigureAwait(false);
        }
        else
        {
            try
            {
                describe = await AspireAppHost.DescribeAsync(runner, a.Value("--aspire") ?? "aspire", Path.GetFullPath(appHost!, root), root, error, cancellationToken).ConfigureAwait(false);
            }
            catch (InvalidOperationException e)
            {
                error.WriteLine($"containers: {e.Message}; nothing was compared or written");
                return 3;
            }
        }

        var file = Path.GetFullPath(a.Value("--output") ?? $"{architecture.Generated}/containers.dsl", root);
        var (text, reports) = ContainersLevel.Generate(describe, map);
        return GeneratedFile.Finish(root, file, text, a.Has("--check"), reports, "containers", output, error);
    }

    private static int Components(List<string> args, TextWriter output, TextWriter error, string currentDirectory)
    {
        var a = Arguments.Parse(args, ["--root", "--blocks", "--domain", "--output"], ["--check"]);
        var root = a.Root(currentDirectory);
        var architecture = ArchitectureFolder.Of(root);
        var blocks = Path.GetFullPath(a.Value("--blocks") ?? architecture.BuildingBlocks, root);
        var domain = Path.GetFullPath(a.Value("--domain") ?? ComponentsLevel.ContextsFolder, root);
        var file = Path.GetFullPath(a.Value("--output") ?? $"{architecture.Generated}/components.dsl", root);
        var chapters = ComponentsLevel.ReadBlocks(root, blocks).Concat(ComponentsLevel.ReadContexts(root, domain)).ToList();
        var (text, reports) = ComponentsLevel.Generate(ComponentsLevel.ReadProjects(root), chapters);
        return GeneratedFile.Finish(root, file, text, a.Has("--check"), reports, "components", output, error);
    }

    private static Task<int> CodeAsync(List<string> args, TextWriter output, TextWriter error, string currentDirectory, CancellationToken cancellationToken)
    {
        var a = Arguments.Parse(args, ["--root", "--solution", "--markers"], ["--check"]);
        var solution = a.Value("--solution") ?? throw new ArgumentException("code: --solution <path> is required, a .sln, .slnx or .csproj restored beforehand");
        var root = a.Root(currentDirectory);
        return CodeLevel.RunAsync(Path.GetFullPath(solution, currentDirectory), root, Markers.Parse(a.Value("--markers")), a.Has("--check"), output, error, cancellationToken);
    }

    private static int Help(TextWriter output)
    {
        output.WriteLine(Usage);
        return 0;
    }

    private static int Fail(string message, TextWriter error)
    {
        error.WriteLine(message);
        error.WriteLine(Usage);
        return 2;
    }
}
