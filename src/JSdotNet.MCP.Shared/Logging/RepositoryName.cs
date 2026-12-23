namespace JSdotNet.MCP.Shared.Logging;

/// <summary>Names the repository a folder belongs to, so usage can be told apart per repository.</summary>
public static class RepositoryName
{
    /// <summary>
    /// The folder name of the git checkout that holds <paramref name="path"/>, the main checkout's
    /// for a worktree, or null outside any checkout.
    /// </summary>
    public static string? Of(string path)
    {
        for (var dir = new DirectoryInfo(path); dir is not null; dir = dir.Parent)
        {
            var git = Path.Join(dir.FullName, ".git");
            if (Directory.Exists(git)) return dir.Name;
            if (File.Exists(git)) return MainCheckout(git)?.Name ?? dir.Name;
        }

        return null;
    }

    // A worktree's .git file reads "gitdir: <main checkout>/.git/worktrees/<name>".
    private static DirectoryInfo? MainCheckout(string gitFile)
    {
        const string Prefix = "gitdir:";
        string? line;
        try
        {
            line = File.ReadLines(gitFile).FirstOrDefault();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return null;
        }

        if (line is null || !line.StartsWith(Prefix, StringComparison.Ordinal)) return null;

        var gitDir = new DirectoryInfo(Path.Combine(Path.GetDirectoryName(gitFile)!, line[Prefix.Length..].Trim()));
        return gitDir.Parent is { Name: "worktrees", Parent: { Name: ".git", Parent: { } main } } ? main : null;
    }
}
