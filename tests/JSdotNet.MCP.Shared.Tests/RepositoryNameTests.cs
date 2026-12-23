using JSdotNet.MCP.Shared.Logging;

namespace JSdotNet.MCP.Shared.Tests;

public sealed class RepositoryNameTests : IDisposable
{
    private readonly string _root = Path.Join(Path.GetTempPath(), $"repository-name-tests-{Guid.NewGuid():N}");

    public void Dispose()
    {
        if (Directory.Exists(_root)) Directory.Delete(_root, recursive: true);
    }

    [Fact]
    public void Of_FolderInsideACheckout_IsTheCheckoutsName()
    {
        Directory.CreateDirectory(Path.Join(_root, "shop", ".git"));
        var nested = Directory.CreateDirectory(Path.Join(_root, "shop", "src", "api")).FullName;

        Assert.Equal("shop", RepositoryName.Of(nested));
    }

    [Fact]
    public void Of_Worktree_IsTheMainCheckoutsName()
    {
        var gitDir = Directory.CreateDirectory(Path.Join(_root, "shop", ".git", "worktrees", "brave-hopper")).FullName;
        var worktree = Directory.CreateDirectory(Path.Join(_root, "brave-hopper")).FullName;
        File.WriteAllText(Path.Join(worktree, ".git"), $"gitdir: {gitDir.Replace('\\', '/')}\n");

        Assert.Equal("shop", RepositoryName.Of(worktree));
    }

    [Fact]
    public void Of_GitFileOutsideAWorktreesFolder_IsTheFoldersOwnName()
    {
        var submodule = Directory.CreateDirectory(Path.Join(_root, "library")).FullName;
        File.WriteAllText(Path.Join(submodule, ".git"), "gitdir: ../shop/.git/modules/library\n");

        Assert.Equal("library", RepositoryName.Of(submodule));
    }

    [Fact]
    public void Of_UnreadableGitFile_IsTheFoldersOwnName()
    {
        var worktree = Directory.CreateDirectory(Path.Join(_root, "brave-hopper")).FullName;
        using var held = new FileStream(Path.Join(worktree, ".git"), FileMode.Create, FileAccess.Write, FileShare.None);

        Assert.Equal("brave-hopper", RepositoryName.Of(worktree));
    }

    [Fact]
    public void Of_FolderOutsideAnyCheckout_IsNull()
    {
        Directory.CreateDirectory(_root);

        Assert.Null(RepositoryName.Of(_root));
    }
}
