namespace JSdotNet.AppDefaults.C4;

/// <summary>The step that ends every level's run: write the file, or with --check only compare it.</summary>
internal static class GeneratedFile
{
    /// <summary>
    /// Prints each report to <paramref name="error"/>, then writes <paramref name="text"/> to
    /// <paramref name="file"/>, or with <paramref name="check"/> compares it and writes nothing.
    /// Returns 1 when the check finds the committed file differs, else 0.
    /// </summary>
    public static int Finish(string root, string file, string text, bool check, IEnumerable<string> reports, string label, TextWriter output, TextWriter error)
    {
        foreach (var report in reports) error.WriteLine($"{label}: {report}");
        var shown = Paths.Relative(root, file);
        if (check)
        {
            var committed = File.Exists(file) ? Paths.Lf(File.ReadAllText(file)) : null;
            if (committed == text)
            {
                output.WriteLine($"{label}: {shown} is current");
                return 0;
            }

            error.WriteLine($"{label}: {shown} {(committed is null ? "does not exist" : "differs from what the code generates")}; run without --check to rewrite it");
            return 1;
        }

        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, text);
        output.WriteLine($"{label}: wrote {shown}");
        return 0;
    }
}

/// <summary>Repository-relative paths, always with <c>/</c>, and LF text.</summary>
internal static class Paths
{
    public static string Relative(string root, string path) => Path.GetRelativePath(root, path).Replace('\\', '/');

    public static string Lf(string text) => text.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n');
}
