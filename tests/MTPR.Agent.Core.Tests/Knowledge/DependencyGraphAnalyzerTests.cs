using MTPR.Agent.Core.Abstractions.Repositories;
using MTPR.Agent.Core.Knowledge;
using MTPR.Agent.Core.Models.Repositories;
using MTPR.Agent.Core.Parsers;
using MTPR.Agent.Core.Scanners;
using MTPR.Agent.Core.Tests.Repositories;
using MTPR.Agent.Core.Tests.TestDoubles;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Core.Tests.Knowledge;

public sealed class DependencyGraphAnalyzerTests : RepositoryTestBase
{
    private const string core = "src/Core/Core.csproj";
    private const string data = "src/Data/Data.csproj";
    private const string web = "src/Web/Web.csproj";
    private const string tests = "tests/Web.Tests/Web.Tests.csproj";

    [Fact]
    public async Task AnalyzeAsync_Should_ReturnProjectsInBuildOrder_WithDependenciesAndDependents()
    {
        writeProject(core);
        writeProject(data, references: ["../Core/Core.csproj"]);
        writeProject(web, references: ["../Data/Data.csproj", "../Core/Core.csproj"], outputType: "Exe");
        writeProject(tests, references: ["../../src/Web/Web.csproj"], packages: ["xunit.v3"]);

        var actual = await createAnalyzer().AnalyzeAsync(TestContext.Current.CancellationToken);

        actual.Cycle.Should().BeEmpty();
        actual.Projects.Select(project => $"{project.Layer}: {project.Name}").Should().Equal("0: Core", "1: Data", "2: Web", "3: Web.Tests");

        var coreProject = actual.Projects[0];

        coreProject.Dependencies.Should().BeEmpty();
        coreProject.Dependents.Should().Equal(data, web);
        coreProject.TransitiveDependencies.Should().BeEmpty();
        coreProject.TransitiveDependents.Should().Equal(data, web, tests);

        var webProject = actual.Projects[2];

        webProject.OutputType.Should().Be("Exe");
        webProject.IsTestProject.Should().BeFalse();
        webProject.Dependencies.Should().Equal(core, data);
        webProject.Dependents.Should().Equal(tests);
        webProject.TransitiveDependencies.Should().Equal(core, data);
        webProject.TransitiveDependents.Should().Equal(tests);

        var testProject = actual.Projects[3];

        testProject.IsTestProject.Should().BeTrue();
        testProject.Packages.Should().Equal("xunit.v3");
        testProject.TransitiveDependencies.Should().Equal(core, data, web);
    }

    [Fact]
    public async Task AnalyzeAsync_Should_ListReferencesToProjectsThatAreNotInTheWorkspace()
    {
        writeProject(core, references: ["../Missing/Missing.csproj", "../../../Outside/Outside.csproj"], packages: ["Zeta", "Alpha"]);

        var actual = await createAnalyzer().AnalyzeAsync(TestContext.Current.CancellationToken);

        var project = actual.Projects.Should().ContainSingle().Which;

        project.Layer.Should().Be(0);
        project.Dependencies.Should().BeEmpty();
        project.MissingReferences.Should().Equal("../Outside/Outside.csproj", "src/Missing/Missing.csproj");
        project.Packages.Should().Equal("Alpha", "Zeta");
    }

    [Fact]
    public async Task AnalyzeAsync_Should_ReportACycle_AndLeaveItsProjectsWithoutLayer()
    {
        writeProject(core);
        writeProject(data, references: ["../Web/Web.csproj", "../Core/Core.csproj"]);
        writeProject(web, references: ["../Data/Data.csproj"]);
        writeProject(tests, references: ["../../src/Web/Web.csproj"]);

        var actual = await createAnalyzer().AnalyzeAsync(TestContext.Current.CancellationToken);

        // The projects on the cycle and the project behind it cannot be ordered and come last.
        actual.Projects.Select(project => $"{project.Layer}: {project.Name}").Should().Equal("0: Core", "-1: Data", "-1: Web", "-1: Web.Tests");
        actual.Cycle.Should().Equal(data, web, data);

        var dataProject = actual.Projects[1];

        dataProject.TransitiveDependencies.Should().Equal(core, web);
        dataProject.TransitiveDependents.Should().Equal(web, tests);
    }

    [Fact]
    public async Task AnalyzeAsync_Should_ReportACycle_When_AProjectReferencesItself()
    {
        writeProject(core, references: ["Core.csproj"]);

        var actual = await createAnalyzer().AnalyzeAsync(TestContext.Current.CancellationToken);

        actual.Cycle.Should().Equal(core, core);
        actual.Projects.Single().Layer.Should().Be(-1);
        actual.Projects.Single().TransitiveDependencies.Should().BeEmpty();
    }

    [Fact]
    public async Task AnalyzeAsync_Should_ReachAProjectOnce_When_TwoPathsLeadToIt()
    {
        writeProject(core);
        writeProject(data, references: ["../Core/Core.csproj"]);
        writeProject("src/Mail/Mail.csproj", references: ["../Core/Core.csproj"]);
        writeProject(web, references: ["../Data/Data.csproj", "../Mail/Mail.csproj"]);

        var actual = await createAnalyzer().AnalyzeAsync(TestContext.Current.CancellationToken);

        var webProject = actual.Projects.Single(project => project.Name == "Web");

        webProject.Layer.Should().Be(2);
        webProject.TransitiveDependencies.Should().Equal(core, data, "src/Mail/Mail.csproj");
    }

    /// <summary>
    /// MSBuild finds the project of such a reference where the file system does, and nowhere else.
    /// </summary>
    [Fact]
    public async Task AnalyzeAsync_Should_FollowTheFileSystem_When_AReferenceIsWrittenInAnotherCase()
    {
        writeProject(core);
        writeProject(data, references: ["../CORE/core.csproj"]);
        var isFound = File.Exists(PathOf("src/CORE/core.csproj"));

        var actual = await createAnalyzer().AnalyzeAsync(TestContext.Current.CancellationToken);

        var dataProject = actual.Projects.Single(project => project.Name == "Data");

        dataProject.Dependencies.Should().Equal(isFound ? [core] : []);
        dataProject.MissingReferences.Should().Equal(isFound ? [] : ["src/CORE/core.csproj"]);
    }

    [Fact]
    public async Task AnalyzeAsync_Should_ListTwoProjects_When_TheirPathsDifferOnlyInCase()
    {
        var parser = Substitute.For<IProjectParser>();
        parser.ParseAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(call => new ProjectInfo(call.ArgAt<string>(1), "App", [], "Library", false, [], [], []));
        var analyzer = new DependencyGraphAnalyzer(Root, new StubRepositoryScanner("App.csproj", "app.csproj", "notes.txt"), parser);

        var actual = await analyzer.AnalyzeAsync(TestContext.Current.CancellationToken);

        actual.Projects.Select(project => project.Path).Should().Equal("App.csproj", "app.csproj");
    }

    [Fact]
    public async Task AnalyzeAsync_Should_FollowTheReferenceToTheRightProject_When_AnotherOneDiffersOnlyInCase()
    {
        await TestDirectory.CreateCaseSensitiveAsync(PathOf("src"), TestContext.Current.CancellationToken);
        writeProject("src/Core/App.csproj");
        writeProject("src/core/App.csproj");
        writeProject(data, references: ["../core/App.csproj"]);

        var actual = await createAnalyzer().AnalyzeAsync(TestContext.Current.CancellationToken);

        actual.Projects.Select(project => $"{project.Path}: {string.Join(',', project.Dependents)}")
            .Should().Equal("src/Core/App.csproj: ", $"src/core/App.csproj: {data}", $"{data}: ");
    }

    [Fact]
    public async Task AnalyzeAsync_Should_ReturnAnEmptyGraph_When_WorkspaceHasNoProjects()
    {
        WriteFile("README.md", "# Empty");

        var actual = await createAnalyzer().AnalyzeAsync(TestContext.Current.CancellationToken);

        actual.Projects.Should().BeEmpty();
        actual.Cycle.Should().BeEmpty();
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    public void Constructor_Should_Throw_When_WorkspaceRootIsBlank(string root)
    {
        var act = () => new DependencyGraphAnalyzer(root, new RepositoryScanner(), new ProjectParser());

        act.Should().Throw<ArgumentException>();
    }

    private DependencyGraphAnalyzer createAnalyzer() => new(Root, new RepositoryScanner(), new ProjectParser());

    private void writeProject(string path, string[]? references = null, string[]? packages = null, string outputType = "Library")
    {
        var items = (references ?? []).Select(reference => $"<ProjectReference Include=\"{reference}\" />")
            .Concat((packages ?? []).Select(package => $"<PackageReference Include=\"{package}\" />"));

        WriteFile(
            path,
            $"""
            <Project Sdk="Microsoft.NET.Sdk">
              <PropertyGroup>
                <TargetFramework>net10.0</TargetFramework>
                <OutputType>{outputType}</OutputType>
              </PropertyGroup>
              <ItemGroup>
                {string.Join(Environment.NewLine, items)}
              </ItemGroup>
            </Project>
            """);
    }
}
