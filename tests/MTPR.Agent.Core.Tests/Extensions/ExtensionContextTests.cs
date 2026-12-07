using MTPR.Agent.Core.Models.Extensions;
using MTPR.Agent.Core.Policies;
using MTPR.Agent.Core.Tests.TestDoubles;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Core.Tests.Extensions;

public sealed class ExtensionContextTests : UnitTest
{
    [Fact]
    public void Constructor_Should_KeepWhatTheHostGives()
    {
        var manifest = ExtensionTestData.CreateManifest("sample");
        var configuration = JsonTestData.Parse("""{ "greeting": "Hi" }""");
        var pathPolicy = new WorkspacePathPolicy(Path.GetTempPath());
        var approvalService = new StubApprovalService(approved: true);
        var commandRunner = new StubCommandRunner();
        var commandPolicy = new CommandAllowListPolicy(["dotnet"]);

        var actual = new ExtensionContext(
            manifest,
            "extensions/sample",
            "workspace",
            configuration,
            pathPolicy,
            approvalService,
            commandRunner,
            commandPolicy);

        actual.Manifest.Should().BeSameAs(manifest);
        actual.Directory.Should().Be("extensions/sample");
        actual.WorkspaceRoot.Should().Be("workspace");
        actual.Configuration.GetProperty("greeting").GetString().Should().Be("Hi");
        actual.PathPolicy.Should().BeSameAs(pathPolicy);
        actual.ApprovalService.Should().BeSameAs(approvalService);
        actual.CommandRunner.Should().BeSameAs(commandRunner);
        actual.CommandPolicy.Should().BeSameAs(commandPolicy);
    }

    [Fact]
    public void None_Should_ContributeNothing()
    {
        var actual = ExtensionContributions.None;

        actual.Tools.Should().BeEmpty();
        actual.ContextProviders.Should().BeEmpty();
    }
}
