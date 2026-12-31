using System.Text.Json;
using System.Xml.Linq;
using MTPR.Agent.Core.Abstractions.Coding;
using MTPR.Agent.Core.Engineering;
using MTPR.Agent.Core.Models;
using MTPR.Agent.Core.Models.Coding;
using MTPR.Agent.Core.Parsers;
using MTPR.Agent.Core.Paths;
using MTPR.Agent.Core.Policies;
using MTPR.Agent.Core.Runners;
using MTPR.Agent.Core.Tests.TestDoubles;
using MTPR.Agent.Core.Tools;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Core.Tests.Tools;

/// <summary>
/// Runs the tests of a real project: only a real test runner shows what it keeps from one run to the next.
/// </summary>
[Trait("Category", "RealDotnet")]
public sealed class RunTestsIdentityTests : WorkspaceTestBase
{
    private const string testProject = "tests/App.Tests.csproj";
    private const string assembly = "tests/bin/Debug/net10.0/App.Tests.dll";

    // The test runner shows both sentences alike, because it cuts them off before they differ.
    private const string shortened = "App.Tests.FirstTests.Shortened(sentence: \"The quick brown fox jumps over the lazy dog and sl\"\u00B7\u00B7\u00B7)";

    private readonly CodingSession session = new();

    // Without a target, the build finds the project from the current directory, which has no link in its path.
    private string workspace => PhysicalPath.Resolve(Root);

    [Fact]
    public async Task TestIdentity_Should_RecognizeTheSameTest_AfterRebuildingTheProject()
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        timeout.CancelAfter(TestTimeLimits.RealDotnet);
        await createWorkspaceAsync(timeout.Token);

        // Every test fails as long as the switch is off.
        var reproduction = await runAsync(testProject, timeout.Token);

        reproduction.Status.Should().Be(ToolStatus.Failed);
        reproduction.Content.Should().Contain("7 failed test(s):");
        var failed = session.TestRuns[0].FailedIdentities;

        failed.Should().OnlyHaveUniqueItems();
        failed.Select(test => (test.Assembly, test.Method, test.Name, HasCase: test.Case.Length > 0)).Should().BeEquivalentTo(
        [
            (assembly, "App.Tests.FirstTests.Plain", "App.Tests.FirstTests.Plain", false),
            (assembly, "App.Tests.FirstTests.Works", "It works", true),
            (assembly, "App.Tests.SecondTests.Works", "It works", true),
            (assembly, "App.Tests.FirstTests.Shortened", shortened, true),
            (assembly, "App.Tests.FirstTests.Shortened", shortened, true),
            (assembly, "App.Tests.FirstTests.Late", "App.Tests.FirstTests.Late(row: \"a\")", false),
            (assembly, "App.Tests.FirstTests.Late", "App.Tests.FirstTests.Late(row: \"b\")", false)
        ]);
        session.TestRuns[0].FailedTests.Should().HaveCount(5);

        // The code changes, and the theory gets a sentence in front of the others. Both projects are built again.
        await writeAsync("src/Switch.cs", switchOf(isOn: true), timeout.Token);
        await writeAsync("tests/Tests.cs", testsWith("[Xunit.InlineData(\"A sentence in front of the others\")]"), timeout.Token);
        session.RecordChange("src/Switch.cs");
        session.RecordChange("tests/Tests.cs");

        // The run of the project shows that the same tests pass, and so does the run of the whole workspace.
        foreach (var target in new[] { testProject, string.Empty })
        {
            var verification = await runAsync(target, timeout.Token);

            verification.Status.Should().Be(ToolStatus.Succeeded, verification.Content);
            session.TestTarget.Should().Be(target);
            session.PassedIdentities.Should().HaveCount(8);
            EngineeringEvidence.FixedTests(session).Should().Equal(failed);
        }
    }

    private async Task<ToolResult> runAsync(string target, CancellationToken token)
    {
        // The agent asks for result files together with the coverage of the changes, which has no meaning here.
        var changes = Substitute.For<IReviewChangeInputCollector>();
        changes.CollectAsync(workspace, Arg.Any<CancellationToken>()).Returns(new ReviewChangeInput(string.Empty, string.Empty, []));
        var tool = new RunTestsTool(
            new WorkspacePathPolicy(workspace),
            new ProcessCommandRunner(),
            new StubApprovalService(approved: true),
            workspace,
            session,
            new TestFailureParser(),
            new BuildDiagnosticParser(),
            changes);

        return await tool.ExecuteAsync(CreateCall("run_tests", JsonSerializer.Serialize(new { target })), token);
    }

    private async Task createWorkspaceAsync(CancellationToken token)
    {
        var packages = Environment.GetEnvironmentVariable("NUGET_PACKAGES");

        if (string.IsNullOrWhiteSpace(packages))
        {
            packages = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".nuget", "packages");
        }

        var config = new XDocument(new XElement("configuration", new XElement("packageSources", new XElement("clear"),
            new XElement("add", new XAttribute("key", "cache"), new XAttribute("value", packages))),
            new XElement("auditSources", new XElement("clear"))));

        await writeAsync("NuGet.Config", config.ToString(), token);
        await writeAsync("App.slnx", """<Solution><Project Path="src/App.csproj" /><Project Path="tests/App.Tests.csproj" /></Solution>""", token);
        await writeAsync(
            "src/App.csproj",
            """<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><TargetFramework>net10.0</TargetFramework></PropertyGroup></Project>""",
            token);
        await writeAsync(
            testProject,
            """
            <Project Sdk="Microsoft.NET.Sdk">
              <PropertyGroup>
                <TargetFramework>net10.0</TargetFramework>
                <IsTestProject>true</IsTestProject>
              </PropertyGroup>
              <ItemGroup>
                <PackageReference Include="Microsoft.NET.Test.Sdk" Version="18.12.0" />
                <PackageReference Include="xunit.v3" Version="3.2.2" />
                <PackageReference Include="xunit.runner.visualstudio" Version="3.1.4" />
                <PackageReference Include="coverlet.collector" Version="10.1.1" />
                <ProjectReference Include="../src/App.csproj" />
              </ItemGroup>
            </Project>
            """,
            token);
        await writeAsync("src/Switch.cs", switchOf(isOn: false), token);
        await writeAsync("tests/Tests.cs", testsWith(string.Empty), token);
    }

    private async Task writeAsync(string relativePath, string content, CancellationToken token)
    {
        var path = Path.Combine(workspace, relativePath);

        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        await File.WriteAllTextAsync(path, content, token);
    }

    private static string switchOf(bool isOn) =>
        $"namespace App; public static class Switch {{ public static bool IsOn => {(isOn ? "true" : "false")}; }}";

    // A method that is a test, two tests to which their author gave one name, rows that are shown alike, and rows that are found only while the
    // theory runs.
    private static string testsWith(string row) =>
        $$"""
        namespace App.Tests;

        public class FirstTests
        {
            public static System.Collections.Generic.IEnumerable<object[]> Rows => [["a"], ["b"]];

            [Xunit.Fact]
            public void Plain() => Xunit.Assert.True(Switch.IsOn);

            [Xunit.Fact(DisplayName = "It works")]
            public void Works() => Xunit.Assert.True(Switch.IsOn);

            [Xunit.Theory]
            {{row}}
            [Xunit.InlineData("The quick brown fox jumps over the lazy dog and sleeps well")]
            [Xunit.InlineData("The quick brown fox jumps over the lazy dog and sleeps badly")]
            public void Shortened(string sentence) => Xunit.Assert.True(Switch.IsOn, sentence);

            [Xunit.Theory]
            [Xunit.MemberData(nameof(Rows), DisableDiscoveryEnumeration = true)]
            public void Late(string row) => Xunit.Assert.True(Switch.IsOn, row);
        }

        public class SecondTests
        {
            [Xunit.Fact(DisplayName = "It works")]
            public void Works() => Xunit.Assert.True(Switch.IsOn);
        }
        """;
}
