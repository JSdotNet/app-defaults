namespace JSdotNet.Domain.ArchitectureTests;

/// <summary>
/// The projects of the <see cref="RepositoryPolicy.LibraryPrefixes"/> families build from this repository
/// alone: none references a <c>Backlog.*</c> project, a package outside the root
/// <c>Directory.Packages.props</c>, or a path outside the repository.
/// </summary>
public class LibraryIsSelfContainedTests
{
    private static readonly string Root = RepositoryPolicy.FindRoot(AppContext.BaseDirectory);

    private static readonly IReadOnlySet<string> Declared =
        RepositoryPolicy.DeclaredPackages(File.ReadAllText(Path.Combine(Root, "Directory.Packages.props")));

    private static string Fixture => Path.Combine(Root, "src", "JSdotNet.Domain.Fixture", "JSdotNet.Domain.Fixture.csproj");

    public static TheoryData<string> BuildFiles()
    {
        var data = new TheoryData<string>();
        // The root props apply to every library project, so they are held to the same policy.
        foreach (var file in Directory.EnumerateFiles(Root, "*.props")
                     .Concat(LibraryFiles("*.*proj"))
                     .Concat(LibraryFiles("*.props"))
                     .Concat(LibraryFiles("*.targets"))
                     .Order(StringComparer.Ordinal))
        {
            data.Add(Path.GetRelativePath(Root, file));
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(BuildFiles))]
    public void Should_ReferenceNothingOutsideTheRepository_When_ItIsALibraryBuildFile(string relativePath)
    {
        var path = Path.Combine(Root, relativePath);

        Assert.Empty(RepositoryPolicy.Violations(Root, path, File.ReadAllText(path), Declared));
    }

    [Fact]
    public void Should_ReferenceNothingOutsideTheRepository_When_ItIsTheTestDefaults()
    {
        // Its one import walks up to the root props, which the policy cannot resolve; the rest is held to it.
        const string import = """<Import Project="$([MSBuild]::GetPathOfFileAbove('Directory.Build.props', '$(MSBuildThisFileDirectory)../'))" />""";
        var path = Path.Combine(Root, "tests", "Directory.Build.props");
        var xml = File.ReadAllText(path);

        Assert.Contains(import, xml, StringComparison.Ordinal);
        Assert.Empty(RepositoryPolicy.Violations(Root, path, xml.Replace(import, string.Empty, StringComparison.Ordinal), Declared));
    }

    [Theory]
    [InlineData("src")]
    [InlineData("tests")]
    public void Should_FindEveryLibraryFamily_When_TheProjectsAreRead(string parent)
    {
        // Without this, a renamed or moved family would leave the checks above with nothing to read.
        var names = LibraryFiles("*.csproj")
            .Where(file => Path.GetRelativePath(Root, file).StartsWith(parent + Path.DirectorySeparatorChar, StringComparison.Ordinal))
            .Select(Path.GetFileNameWithoutExtension)
            .ToList();

        Assert.All(
            RepositoryPolicy.LibraryPrefixes,
            prefix => Assert.Contains(names, name => name!.StartsWith(prefix, StringComparison.Ordinal)));
    }

    [Fact]
    public void Should_ReferenceOnlyLibraryProjects_When_ItIsALibraryProject()
    {
        Assert.All(
            LibraryFiles("*.csproj"),
            file => Assert.Empty(RepositoryPolicy.ForeignReferences(File.ReadAllText(file))));
    }

    [Fact]
    public void Should_Fail_When_ALibraryProjectReferencesAnotherBlock()
    {
        const string project = """
            <Project Sdk="Microsoft.NET.Sdk">
              <ItemGroup>
                <ProjectReference Include="..\JSdotNet.Results\JSdotNet.Results.csproj" />
                <ProjectReference Include="..\JSdotNet.MCP.Shared\JSdotNet.MCP.Shared.csproj" />
              </ItemGroup>
            </Project>
            """;

        Assert.Contains("JSdotNet.MCP.Shared", Assert.Single(RepositoryPolicy.ForeignReferences(project)), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Directory.Build.props")]
    [InlineData("Directory.Packages.props")]
    [InlineData("global.json")]
    [InlineData("tests/Directory.Build.props")]
    public void Should_HaveItsBuildFile_When_TheLibraryIsBuilt(string file)
    {
        // Without it, the projects would silently build under other settings.
        Assert.True(File.Exists(Path.Combine(Root, file)), $"The repository has no {file}.");
    }

    [Fact]
    public void Should_ListOnlyRepositoryProjects_When_TheSolutionIsRead()
    {
        var solution = File.ReadAllText(Path.Combine(Root, RepositoryPolicy.SolutionFileName));

        Assert.Empty(RepositoryPolicy.SolutionViolations(Root, solution));
    }

    [Fact]
    public void Should_ListEveryLibraryProject_When_TheSolutionIsRead()
    {
        var solution = File.ReadAllText(Path.Combine(Root, RepositoryPolicy.SolutionFileName)).Replace('\\', '/');
        var projects = LibraryFiles("*.csproj")
            .Select(file => Path.GetRelativePath(Root, file).Replace('\\', '/'));

        Assert.All(projects, project => Assert.Contains($"\"{project}\"", solution, StringComparison.Ordinal));
    }

    [Fact]
    public void Should_Fail_When_AProjectReferencesABacklogProject()
    {
        const string project = """
            <Project Sdk="Microsoft.NET.Sdk">
              <ItemGroup>
                <ProjectReference Include="..\Backlog.SharedKernel\Backlog.SharedKernel.csproj" />
              </ItemGroup>
            </Project>
            """;

        Assert.Contains(
            RepositoryPolicy.Violations(Root, Fixture, project, Declared),
            violation => violation.Contains("Backlog project", StringComparison.Ordinal));
    }

    [Fact]
    public void Should_Fail_When_AProjectReferencesADeclaredBacklogPackage()
    {
        const string project = """
            <Project Sdk="Microsoft.NET.Sdk">
              <ItemGroup>
                <PackageReference Include="Backlog.SharedKernel" />
              </ItemGroup>
            </Project>
            """;

        Assert.Contains(
            RepositoryPolicy.Violations(Root, Fixture, project, new HashSet<string> { "Backlog.SharedKernel" }),
            violation => violation.Contains("Backlog package", StringComparison.Ordinal));
    }

    [Fact]
    public void Should_Fail_When_AProjectReferencesAnUndeclaredPackage()
    {
        const string project = """
            <Project Sdk="Microsoft.NET.Sdk">
              <ItemGroup>
                <PackageReference Include="Newtonsoft.Json" />
              </ItemGroup>
            </Project>
            """;

        Assert.Contains(
            RepositoryPolicy.Violations(Root, Fixture, project, Declared),
            violation => violation.Contains("'Newtonsoft.Json' is not declared", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("""<ItemGroup><ProjectReference Include="..\..\..\..\Core\Shared\Shared.csproj" /></ItemGroup>""")]
    [InlineData("""<Import Project="..\..\..\..\..\Directory.Build.props" />""")]
    [InlineData("""<Import Project="$([MSBuild]::GetPathOfFileAbove('Directory.Build.props', '$(MSBuildThisFileDirectory)../'))" />""")]
    [InlineData("""<ItemGroup><Compile Include="..\..\..\..\..\tests\Shared\Polling.cs" Link="Shared\Polling.cs" /></ItemGroup>""")]
    [InlineData("""<ItemGroup><None Include="$(SolutionDir)README.md" /></ItemGroup>""")]
    [InlineData("""<ItemGroup><Reference Include="Some"><HintPath>..\..\..\..\lib\Some.dll</HintPath></Reference></ItemGroup>""")]
    [InlineData("""<ItemGroup><Reference Include="..\..\..\..\lib\Some.dll" /></ItemGroup>""")]
    public void Should_Fail_When_AProjectNamesAPathOutsideTheRepository(string content)
    {
        var project = $"""<Project Sdk="Microsoft.NET.Sdk">{content}</Project>""";

        Assert.Contains(
            RepositoryPolicy.Violations(Root, Fixture, project, Declared),
            violation => violation.Contains("outside the repository", StringComparison.Ordinal));
    }

    [Fact]
    public void Should_Pass_When_AProjectStaysInsideTheRepository()
    {
        const string project = """
            <Project Sdk="Microsoft.NET.Sdk">
              <Import Project="$(MSBuildThisFileDirectory)..\..\Directory.Build.props" />
              <ItemGroup>
                <ProjectReference Include="..\JSdotNet.Domain\JSdotNet.Domain.csproj" />
                <PackageReference Include="xunit.v3" />
                <None Include="..\..\README.md" Pack="true" PackagePath="\" />
                <Using Include="Xunit" />
              </ItemGroup>
            </Project>
            """;

        Assert.Empty(RepositoryPolicy.Violations(Root, Fixture, project, Declared));
    }

    [Fact]
    public void Should_Fail_When_TheSolutionListsAProjectOutsideTheRepository()
    {
        const string solution = """
            <Solution>
              <Project Path="../../Core/Backlog.SharedKernel/Backlog.SharedKernel.csproj" />
            </Solution>
            """;

        Assert.Single(RepositoryPolicy.SolutionViolations(Root, solution));
    }

    private static IEnumerable<string> LibraryFiles(string pattern) =>
        RepositoryPolicy.LibraryFolders(Root)
            .SelectMany(folder => Directory.EnumerateFiles(folder, pattern, SearchOption.AllDirectories))
            .Where(file => !IsBuildOutput(file));

    private static bool IsBuildOutput(string file)
    {
        var separator = Path.DirectorySeparatorChar;
        return file.Contains($"{separator}bin{separator}", StringComparison.OrdinalIgnoreCase)
            || file.Contains($"{separator}obj{separator}", StringComparison.OrdinalIgnoreCase);
    }
}
