using System.Text.Json;
using System.ComponentModel;
using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Core.Models;
using MTPR.Agent.Core.Policies;
using MTPR.Agent.Core.Runners;
using MTPR.Agent.Core.Tests.TestDoubles;
using MTPR.Agent.Core.Tests.Tools;

namespace MTPR.Agent.Core.Tests.Policies;

public sealed class MsBuildCompiledSourceEvaluatorTests : WorkspaceTestBase
{
    [Fact]
    public async Task EvaluateAsync_Should_ReturnCompileItems_When_Approved()
    {
        var runner = new StubCommandRunner(0, output("", PathOf("Source.cs")));
        var evaluator = new MsBuildCompiledSourceEvaluator(runner, new StubApprovalService(true));

        var actual = await evaluator.EvaluateAsync(Root, "App.csproj", TestContext.Current.CancellationToken);

        actual.Should().ContainSingle().Which.Should().Be("Source.cs");
        runner.Arguments.Should().Contain("-getItem:Compile,ProjectReference");
    }

    [Fact]
    public async Task EvaluateAsync_Should_UseInnerBuilds_When_ProjectTargetsMultipleFrameworks()
    {
        var runner = new SequenceCommandRunner(
            new CommandResult(0, output("net8.0;net10.0", PathOf("Outer.cs"))),
            new CommandResult(0, output("net8.0;net10.0", PathOf("First.cs"))),
            new CommandResult(0, output("net8.0;net10.0", PathOf("Second.cs"))));
        var evaluator = new MsBuildCompiledSourceEvaluator(runner, new StubApprovalService(true));

        var actual = await evaluator.EvaluateAsync(Root, "App.csproj", TestContext.Current.CancellationToken);

        actual.Should().BeEquivalentTo("First.cs", "Second.cs");
    }

    [Fact]
    public async Task EvaluateAsync_Should_KeepTwoFilesApart_When_OnlyTheCaseOfTheirNamesDiffers()
    {
        var runner = new SequenceCommandRunner(
            new CommandResult(0, output("net8.0;net10.0", PathOf("Outer.cs"))),
            new CommandResult(0, output("net8.0;net10.0", PathOf("Order.cs"))),
            new CommandResult(0, output("net8.0;net10.0", PathOf("order.cs"))));
        var evaluator = new MsBuildCompiledSourceEvaluator(runner, new StubApprovalService(true));

        var actual = await evaluator.EvaluateAsync(Root, "App.csproj", TestContext.Current.CancellationToken);

        // Whether the two are one file is not known here. Whoever asks for one of them must see which of them is compiled.
        actual.Should().BeEquivalentTo("Order.cs", "order.cs");
    }

    [Fact]
    public async Task EvaluateAsync_Should_FollowAReference_ToAProjectWhoseNameDiffersOnlyInItsCase()
    {
        var runner = new SequenceCommandRunner(
            new(0, output("", PathOf("App.cs"), reference: PathOf("app.csproj"))),
            new(0, output("", PathOf("Library.cs"))));
        var evaluator = new MsBuildCompiledSourceEvaluator(runner, new StubApprovalService(true));

        var actual = await evaluator.EvaluateAsync(Root, "App.csproj", TestContext.Current.CancellationToken);

        actual.Should().BeEquivalentTo("App.cs", "Library.cs");
    }

    [Fact]
    public async Task EvaluateAsync_Should_ReturnNull_When_Denied()
    {
        var runner = new StubCommandRunner();
        var evaluator = new MsBuildCompiledSourceEvaluator(runner, new StubApprovalService(false));

        var actual = await evaluator.EvaluateAsync(Root, "App.csproj", TestContext.Current.CancellationToken);

        actual.Should().BeNull();
        runner.RunCount.Should().Be(0);
    }

    [Theory]
    [InlineData(1, "error")]
    [InlineData(0, "not json")]
    [InlineData(0, "{}")]
    [InlineData(0, "{\"Properties\":{\"TargetFrameworks\":null},\"Items\":{\"Compile\":[]}}")]
    [InlineData(0, "{\"Properties\":{\"TargetFrameworks\":\"\"},\"Items\":{\"Compile\":[{\"FullPath\":null}]}}")]
    [InlineData(0, "{\"Properties\":{\"TargetFrameworks\":\"\",\"TargetFramework\":null}}")]
    [InlineData(0, "{\"Properties\":{\"TargetFrameworks\":\"\",\"TargetFramework\":\"net10.0\",\"BuildProjectReferences\":\"true\"},\"Items\":{\"Compile\":[],\"ProjectReference\":[{\"FullPath\":null}]}}")]
    public async Task EvaluateAsync_Should_ReturnNull_When_EvaluationFails(int exitCode, string content)
    {
        var evaluator = new MsBuildCompiledSourceEvaluator(new StubCommandRunner(exitCode, content), new StubApprovalService(true));

        var actual = await evaluator.EvaluateAsync(Root, "App.csproj", TestContext.Current.CancellationToken);

        actual.Should().BeNull();
    }

    [Fact]
    public async Task EvaluateAsync_Should_ReturnNull_When_DotnetCannotStart()
    {
        var runner = Substitute.For<ICommandRunner>();
        runner.RunAsync(Arg.Any<string>(), Arg.Any<IReadOnlyList<string>>(), Arg.Any<string>(), Arg.Any<CancellationToken>()).
            Returns<Task<CommandResult>>(_ => throw new Win32Exception("missing"));
        var evaluator = new MsBuildCompiledSourceEvaluator(runner, new StubApprovalService(true));

        var actual = await evaluator.EvaluateAsync(Root, "App.csproj", TestContext.Current.CancellationToken);

        actual.Should().BeNull();
    }

    [Fact]
    public async Task EvaluateAsync_Should_ReturnNull_When_InnerBuildFails()
    {
        var runner = new SequenceCommandRunner(new(0, output("net10.0", PathOf("Outer.cs"))), new(1, "failed"));
        var evaluator = new MsBuildCompiledSourceEvaluator(runner, new StubApprovalService(true));

        var actual = await evaluator.EvaluateAsync(Root, "App.csproj", TestContext.Current.CancellationToken);

        actual.Should().BeNull();
    }

    [Fact]
    [Trait("Category", "RealDotnet")]
    public async Task EvaluateAsync_Should_RespectConditionalRemovalAndLinkedSource_When_MsBuildRuns()
    {
        var projectDirectory = Path.Combine(Root, "App");
        Directory.CreateDirectory(projectDirectory);
        await File.WriteAllTextAsync(Path.Combine(Root, "Shared.cs"), "class Shared {}", TestContext.Current.CancellationToken);
        await File.WriteAllTextAsync(Path.Combine(projectDirectory, "Excluded.cs"), "class Excluded {}", TestContext.Current.CancellationToken);
        await File.WriteAllTextAsync(Path.Combine(projectDirectory, "App.csproj"), """
            <Project Sdk="Microsoft.NET.Sdk">
              <PropertyGroup><TargetFramework>net10.0</TargetFramework></PropertyGroup>
              <ItemGroup>
                <Compile Remove="Excluded.cs" Condition="'$(Configuration)' == 'Debug'" />
                <Compile Include="../Shared.cs" Link="Shared.cs" />
              </ItemGroup>
            </Project>
            """, TestContext.Current.CancellationToken);
        var evaluator = new MsBuildCompiledSourceEvaluator(new ProcessCommandRunner(), new StubApprovalService(true));

        var actual = await evaluator.EvaluateAsync(Root, "App/App.csproj", TestContext.Current.CancellationToken);

        actual.Should().NotBeNull().And.Contain("Shared.cs");
        actual.Should().NotContain("App/Excluded.cs");
    }

    [Fact]
    [Trait("Category", "RealDotnet")]
    public async Task EvaluateAsync_Should_IncludeReferencedProjectSources_When_FrameworksMatch()
    {
        var app = Path.Combine(Root, "App");
        var library = Path.Combine(Root, "Library");
        Directory.CreateDirectory(app);
        Directory.CreateDirectory(library);
        await File.WriteAllTextAsync(Path.Combine(app, "App.csproj"), """
            <Project Sdk="Microsoft.NET.Sdk">
              <PropertyGroup><TargetFramework>net10.0</TargetFramework></PropertyGroup>
              <ItemGroup><ProjectReference Include="../Library/Library.csproj" /></ItemGroup>
            </Project>
            """, TestContext.Current.CancellationToken);
        await File.WriteAllTextAsync(Path.Combine(library, "Library.csproj"), """
            <Project Sdk="Microsoft.NET.Sdk">
              <PropertyGroup><TargetFramework>net10.0</TargetFramework></PropertyGroup>
            </Project>
            """, TestContext.Current.CancellationToken);
        await File.WriteAllTextAsync(Path.Combine(library, "Source.cs"), "class Source {}", TestContext.Current.CancellationToken);
        var evaluator = new MsBuildCompiledSourceEvaluator(new ProcessCommandRunner(), new StubApprovalService(true));

        var actual = await evaluator.EvaluateAsync(Root, "App/App.csproj", TestContext.Current.CancellationToken);

        actual.Should().NotBeNull().And.Contain("Library/Source.cs");
    }

    [Fact]
    public async Task EvaluateAsync_Should_RejectReferencedProject_When_FrameworkDiffers()
    {
        var runner = new SequenceCommandRunner(
            new(0, output("", PathOf("App.cs"), "net10.0", PathOf("Library.csproj"))),
            new(0, output("", PathOf("Library.cs"), "net8.0")));
        var evaluator = new MsBuildCompiledSourceEvaluator(runner, new StubApprovalService(true));

        var actual = await evaluator.EvaluateAsync(Root, "App.csproj", TestContext.Current.CancellationToken);

        actual.Should().BeNull();
    }

    [Theory]
    [InlineData("Targets")]
    [InlineData("AdditionalProperties")]
    [InlineData("SetTargetFramework")]
    public async Task EvaluateAsync_Should_RejectReferenceWithCustomBuildMetadata(string name)
    {
        var metadata = new Dictionary<string, string> { [name] = "custom" };
        var runner = new StubCommandRunner(0, output("", PathOf("App.cs"), reference: PathOf("Library.csproj"), metadata: metadata));
        var evaluator = new MsBuildCompiledSourceEvaluator(runner, new StubApprovalService(true));

        var actual = await evaluator.EvaluateAsync(Root, "App.csproj", TestContext.Current.CancellationToken);

        actual.Should().BeNull();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task EvaluateAsync_Should_SkipReferences_When_ReferenceBuildIsDisabled(bool disabledOnItem)
    {
        var metadata = disabledOnItem ? new Dictionary<string, string> { ["BuildReference"] = "false" } : null;
        var runner = new StubCommandRunner(0, output("", PathOf("App.cs"), reference: PathOf("Library.csproj"), metadata: metadata, buildReferences: disabledOnItem));
        var evaluator = new MsBuildCompiledSourceEvaluator(runner, new StubApprovalService(true));

        var actual = await evaluator.EvaluateAsync(Root, "App.csproj", TestContext.Current.CancellationToken);

        actual.Should().ContainSingle().Which.Should().Be("App.cs");
        runner.RunCount.Should().Be(1);
    }

    [Fact]
    public async Task EvaluateAsync_Should_RejectReferenceCycle()
    {
        var runner = new SequenceCommandRunner(
            new(0, output("", PathOf("App.cs"), reference: PathOf("Library.csproj"))),
            new(0, output("", PathOf("Library.cs"), reference: PathOf("App.csproj"))));
        var evaluator = new MsBuildCompiledSourceEvaluator(runner, new StubApprovalService(true));

        var actual = await evaluator.EvaluateAsync(Root, "App.csproj", TestContext.Current.CancellationToken);

        actual.Should().BeNull();
    }

    [Theory]
    [InlineData("net8.0;net10.0", "net10.0")]
    [InlineData("", "")]
    public async Task EvaluateAsync_Should_RejectAmbiguousReferenceFramework(string frameworks, string framework)
    {
        var runner = new StubCommandRunner(0, output(frameworks, PathOf("App.cs"), framework, PathOf("Library.csproj")));
        var evaluator = new MsBuildCompiledSourceEvaluator(runner, new StubApprovalService(true));

        var actual = await evaluator.EvaluateAsync(Root, "App.csproj", TestContext.Current.CancellationToken);

        actual.Should().BeNull();
    }

    [Fact]
    public async Task EvaluateAsync_Should_RejectMultitargetedReferencedProject()
    {
        var runner = new SequenceCommandRunner(
            new(0, output("", PathOf("App.cs"), reference: PathOf("Library.csproj"))),
            new(0, output("net8.0;net10.0", PathOf("Library.cs"))));
        var evaluator = new MsBuildCompiledSourceEvaluator(runner, new StubApprovalService(true));

        var actual = await evaluator.EvaluateAsync(Root, "App.csproj", TestContext.Current.CancellationToken);

        actual.Should().BeNull();
    }

    [Fact]
    public async Task EvaluateAsync_Should_RejectOuterBuildReferencesAfterInnerBuild()
    {
        var runner = new SequenceCommandRunner(
            new(0, output("net10.0", PathOf("App.cs"), reference: PathOf("Library.csproj"))),
            new(0, output("net10.0", PathOf("App.cs"))));
        var evaluator = new MsBuildCompiledSourceEvaluator(runner, new StubApprovalService(true));

        var actual = await evaluator.EvaluateAsync(Root, "App.csproj", TestContext.Current.CancellationToken);

        actual.Should().BeNull();
    }

    private static string output(string frameworks, string fullPath, string framework = "net10.0", string? reference = null,
        Dictionary<string, string>? metadata = null, bool buildReferences = true)
    {
        var referenceItem = metadata ?? [];
        if (reference is not null)
        {
            referenceItem["FullPath"] = reference;
        }

        return JsonSerializer.Serialize(new
        {
            Properties = new { TargetFrameworks = frameworks, TargetFramework = framework, BuildProjectReferences = buildReferences.ToString() },
            Items = new { Compile = new[] { new { FullPath = fullPath } }, ProjectReference = reference is null ? [] : new[] { referenceItem } }
        });
    }
}
