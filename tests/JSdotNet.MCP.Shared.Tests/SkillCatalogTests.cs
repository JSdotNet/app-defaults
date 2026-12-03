using JSdotNet.MCP.Shared.Skills;

namespace JSdotNet.MCP.Shared.Tests;

/// <summary>The plugin skills embedded in the server and how their files are read.</summary>
public sealed class SkillCatalogTests
{
    [Fact]
    public void Skills_AreTheThreeC4SkillsWithTheirFrontMatterAndReference()
    {
        Assert.Equal(["c4-code", "c4-components", "c4-containers"], SkillCatalog.Skills.Select(s => s.Name));
        Assert.All(SkillCatalog.Skills, s =>
        {
            Assert.False(string.IsNullOrWhiteSpace(s.Description));
            Assert.Equal([ServedSkill.SkillFile, "reference.md"], s.Files.Select(f => f.Key));
            Assert.DoesNotContain('\r', s.Files[0].Value);
        });
    }

    [Fact]
    public void Load_IgnoresResourcesOutsideASkillFolderAndFoldersWithoutSkillMd()
    {
        var skills = SkillCatalog.Load(typeof(SkillCatalogTests).Assembly);

        Assert.Equal(["only-folder"], skills.Select(s => s.Name));
        Assert.Equal("", skills[0].Description);
    }

    [Fact]
    public void FrontMatter_ReadsScalarsAndUnquotes()
    {
        var values = SkillCatalog.FrontMatter("---\nname: x\ndescription: \"Says \\\"hi\\\": twice\"\n  nested: no\nbad\n---\nname: body\n");

        Assert.Equal("x", values["name"]);
        Assert.Equal("Says \"hi\": twice", values["description"]);
        Assert.Equal(2, values.Count);
        Assert.Empty(SkillCatalog.FrontMatter("# no front matter"));
    }

    [Theory]
    [InlineData("---\nname: x\n---\n# Body\n", "# Body\n")]
    [InlineData("# Body\n", "# Body\n")]
    [InlineData("---\nname: x\n", "---\nname: x\n")]
    [InlineData("---\nname: x\n---", "")]
    public void WithoutFrontMatter_DropsTheLeadingBlock(string text, string expected) =>
        Assert.Equal(expected, SkillCatalog.WithoutFrontMatter(text));

    [Fact]
    public void PromptText_PutsEachFileUnderItsSource()
    {
        var skill = new ServedSkill("s", "d", [new("SKILL.md", "---\nname: s\n---\n# S\n"), new("reference.md", "# R\n")]);

        Assert.Equal("<!-- source: skill://s/SKILL.md -->\n# S\n\n---\n\n<!-- source: skill://s/reference.md -->\n# R\n", skill.PromptText());
    }
}
