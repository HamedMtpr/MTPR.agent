using System.Text.Json;
using MTPR.Agent.Core.Models.Security;
using MTPR.Agent.Core.Security;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Core.Tests.Security;

public sealed class ToolAccessCatalogTests : UnitTest
{
    private static readonly IReadOnlySet<string> changingTools = new HashSet<string> { "generator__write_code" };

    private readonly string root = Path.Combine(Path.GetTempPath(), "catalog-workspace");

    [Theory]
    [InlineData("read_file", ToolAccess.Read)]
    [InlineData("list_directory", ToolAccess.Read)]
    [InlineData("search_files", ToolAccess.Read)]
    [InlineData("find_references", ToolAccess.Read)]
    [InlineData("recall", ToolAccess.Read)]
    [InlineData("write_file", ToolAccess.Write)]
    [InlineData("edit_file", ToolAccess.Write)]
    [InlineData("move_file", ToolAccess.Write)]
    [InlineData("delete_file", ToolAccess.Write)]
    [InlineData("update_package", ToolAccess.Write)]
    [InlineData("run_command", ToolAccess.Execute)]
    [InlineData("build_project", ToolAccess.Execute)]
    [InlineData("run_tests", ToolAccess.Execute)]
    [InlineData("evaluate_project", ToolAccess.Execute)]
    [InlineData("update_plan", ToolAccess.State)]
    [InlineData("complete_task", ToolAccess.State)]
    [InlineData("remember", ToolAccess.State)]
    [InlineData("generator__write_code", ToolAccess.Write)]
    [InlineData("generator__describe", ToolAccess.Extension)]
    [InlineData("something_unknown", ToolAccess.Extension)]
    public void Classify_Should_SayWhatACallDoes(string tool, ToolAccess expected)
    {
        ToolAccessCatalog.Classify(tool, arguments("{}"), changingTools).Should().Be(expected);
    }

    [Theory]
    [InlineData("status", ToolAccess.Read)]
    [InlineData("diff", ToolAccess.Read)]
    [InlineData("log", ToolAccess.Read)]
    [InlineData("show", ToolAccess.Read)]
    [InlineData("blame", ToolAccess.Read)]
    [InlineData("branch", ToolAccess.Read)]
    [InlineData("summary", ToolAccess.Read)]
    [InlineData("add", ToolAccess.Write)]
    [InlineData("commit", ToolAccess.Write)]
    [InlineData("create_branch", ToolAccess.Write)]
    [InlineData("push", ToolAccess.Write)]
    public void Classify_Should_TellTheGitOperationsThatReadFromThoseThatChange(string operation, ToolAccess expected)
    {
        var actual = ToolAccessCatalog.Classify("git", arguments($$"""{"operation":"{{operation}}"}"""), changingTools);

        actual.Should().Be(expected);
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("""{"operation":7}""")]
    [InlineData("[]")]
    [InlineData("null")]
    public void Classify_Should_TreatAGitCallWithoutAReadableOperationAsAChange(string json)
    {
        ToolAccessCatalog.Classify("git", arguments(json), changingTools).Should().Be(ToolAccess.Write);
    }

    [Theory]
    [InlineData("write_file", ToolAccess.Write, true)]
    [InlineData("run_tests", ToolAccess.Execute, true)]
    [InlineData("git", ToolAccess.Write, true)]
    [InlineData("git", ToolAccess.Read, false)]
    [InlineData("read_file", ToolAccess.Read, false)]
    [InlineData("update_plan", ToolAccess.State, false)]
    [InlineData("generator__write_code", ToolAccess.Write, false)]
    [InlineData("generator__describe", ToolAccess.Extension, false)]
    public void AsksItself_Should_BeTrueOnlyForBuiltInCallsThatChangeOrExecute(string tool, ToolAccess access, bool expected)
    {
        ToolAccessCatalog.AsksItself(tool, access).Should().Be(expected);
    }

    [Theory]
    [InlineData("read_file", """{"path":"src/App.cs"}""", "src/App.cs")]
    [InlineData("write_file", """{"path":"./src/../docs/a.md","content":"x"}""", "docs/a.md")]
    [InlineData("list_directory", "{}", ".")]
    [InlineData("search_files", """{"query":"x"}""", ".")]
    [InlineData("build_project", """{"target":"tests/App.Tests.csproj"}""", "tests/App.Tests.csproj")]
    [InlineData("run_tests", "{}", ".")]
    [InlineData("build_project", """{"target":"src\\..\\legacy\\App.csproj"}""", "legacy/App.csproj")]
    [InlineData("run_tests", """{"target":"src\\..\\legacy\\App.Tests.csproj"}""", "legacy/App.Tests.csproj")]
    [InlineData("verify_change", """{"target":".\\legacy\\App.Tests.csproj"}""", "legacy/App.Tests.csproj")]
    public void SubjectsOf_Should_NameThePathOfAFileTool_RelativeToTheWorkspace(string tool, string json, string expected)
    {
        var actual = ToolAccessCatalog.SubjectsOf(tool, arguments(json), root);

        actual.ArePaths.Should().BeTrue();
        actual.Values.Should().Equal(expected);
    }

    [Fact]
    public void SubjectsOf_Should_NameBothPathsOfAMove()
    {
        var actual = ToolAccessCatalog.SubjectsOf("move_file", arguments("""{"source":"src/A.cs","destination":"src/core/A.cs"}"""), root);

        actual.ArePaths.Should().BeTrue();
        actual.Values.Should().Equal("src/A.cs", "src/core/A.cs");
    }

    [Fact]
    public void SubjectsOf_Should_KeepAPathOutsideTheWorkspaceAbsolute()
    {
        var outside = Path.Combine(Path.GetTempPath(), "elsewhere", "secret.txt");

        var actual = ToolAccessCatalog.SubjectsOf("read_file", arguments(JsonSerializer.Serialize(new Dictionary<string, string> { ["path"] = outside })), root);

        actual.Values.Should().Equal(outside.Replace('\\', '/'));
    }

    [Fact]
    public void SubjectsOf_Should_NameNoFile_When_ThePathCannotBeAPath()
    {
        var actual = ToolAccessCatalog.SubjectsOf("read_file", arguments("""{"path":"a\u0000b"}"""), root);

        actual.Values.Should().Equal(string.Empty);
    }

    [Theory]
    [InlineData("run_command", """{"command":"dotnet test --no-build"}""", "dotnet test --no-build")]
    [InlineData("git", """{"operation":"commit","message":"m"}""", "commit")]
    [InlineData("run_command", "{}", "")]
    [InlineData("git", """{"operation":["commit"]}""", "")]
    public void SubjectsOf_Should_NameTheCommandLineAndTheGitOperationAsText(string tool, string json, string expected)
    {
        var actual = ToolAccessCatalog.SubjectsOf(tool, arguments(json), root);

        actual.ArePaths.Should().BeFalse();
        actual.Values.Should().Equal(expected);
    }

    [Theory]
    [InlineData("update_plan")]
    [InlineData("search_code")]
    [InlineData("generator__write_code")]
    public void SubjectsOf_Should_NameNothing_ForACallWithoutASubject(string tool)
    {
        var actual = ToolAccessCatalog.SubjectsOf(tool, arguments("""{"path":"src/App.cs"}"""), root);

        actual.ArePaths.Should().BeFalse();
        actual.Values.Should().BeEmpty();
    }

    private static JsonElement arguments(string json) => JsonElement.Parse(json);
}
