namespace JSdotNet.Generators.C4.Code;

/// <summary>
/// The C4 code level, from the domain abstractions: loads a solution with Roslyn and writes one
/// class diagram per component, built from its aggregate roots and the entities and value objects
/// they hold, plus the image views that show them.
/// </summary>
internal static class CodeLevel
{
    /// <summary>Runs the level; the exit code is the command's.</summary>
    public static async Task<int> RunAsync(string solution, string root, Markers markers, bool check, TextWriter output, TextWriter error, CancellationToken cancellationToken)
    {
        if (!File.Exists(solution)) throw new ArgumentException($"code: no such solution or project: {solution}");
        if (!Directory.Exists(Path.Join(root, ".devbook"))) throw new ArgumentException($"code: {root} holds no .devbook folder; pass --root");

        var report = new CodeReport();
        var architecture = ArchitectureFolder.Of(root);
        var devbook = DevbookCodeFolders.Read(root, architecture, report);
        var types = await TypeFinder.FindAsync(solution, root, markers, report, cancellationToken).ConfigureAwait(false);
        if (types is null)
        {
            // A project that did not load would read as types removed: compare and write nothing.
            Print(report, error);
            error.WriteLine("code: the solution did not load whole; nothing was compared or written");
            return 3;
        }

        var files = CodeDiagrams.Generate(types, devbook, markers, report);
        var drift = Apply(files, Path.Join(root, architecture.Generated), root, check);
        Print(report, error);
        if (!check)
        {
            output.WriteLine($"code: wrote {files.Count} files under {architecture.Generated}");
            return 0;
        }

        foreach (var path in drift) error.WriteLine($"code: drift: {path}");
        if (drift.Count == 0) output.WriteLine("code: generated files are current");
        return drift.Count == 0 ? 0 : 1;
    }

    /// <summary>
    /// The level owns <c>code.dsl</c> and every <c>.mmd</c> under <c>code/</c>. Writes a file that
    /// differs, removes a diagram no component produces any more, and returns every path that
    /// differed, writing nothing when <paramref name="check"/> is set.
    /// </summary>
    internal static List<string> Apply(SortedDictionary<string, string> files, string folder, string root, bool check)
    {
        var drift = new List<string>();
        foreach (var (relative, content) in files)
        {
            var path = Path.Join(folder, relative);
            var current = File.Exists(path) ? Paths.Lf(File.ReadAllText(path)) : null;
            if (current == content) continue;
            drift.Add(Paths.Relative(root, path));
            if (check) continue;
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, content);
        }

        var code = Path.Join(folder, "code");
        if (Directory.Exists(code))
        {
            foreach (var path in Directory.EnumerateFiles(code, "*.mmd").Order(StringComparer.Ordinal))
            {
                if (files.ContainsKey($"code/{Path.GetFileName(path)}")) continue;
                drift.Add(Paths.Relative(root, path));
                if (!check) File.Delete(path);
            }
        }

        return drift;
    }

    private static void Print(CodeReport report, TextWriter error)
    {
        foreach (var line in report.Lines) error.WriteLine($"code: {line}");
    }
}
