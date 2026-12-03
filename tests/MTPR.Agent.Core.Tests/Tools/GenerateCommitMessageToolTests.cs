using MTPR.Agent.Core.Models;
using MTPR.Agent.Core.Tools;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Core.Tests.Tools;

public sealed partial class GenerateCommitMessageToolTests : WorkspaceTestBase
{
    [Fact]
    public async Task ExecuteAsync_Should_ReturnGeneratedMessage()
    {
        var runner = new StubCommandRunner
        {
            Output = """
                 src/MTPR.Agent.Core/Tools/GitTool.cs | 10 ++++++++--
                 1 file changed, 8 insertions(+), 2 deletions(-)
                 """
        };
        var tool = new GenerateCommitMessageTool(runner, Root);
        var call = CreateCall("generate_commit_message", "{}");

        var actual = await tool.ExecuteAsync(call, TestContext.Current.CancellationToken);

        actual.Status.Should().Be(ToolStatus.Succeeded);
        actual.Content.Should().MatchRegex(@"^(feat|fix|test|docs|refactor|chore|perf|style)\([\w.\-]+\): \S.*$");
    }

    [Fact]
    public async Task ExecuteAsync_Should_ReturnDefault_When_NoChanges()
    {
        var runner = new StubCommandRunner { Output = "" };
        var tool = new GenerateCommitMessageTool(runner, Root);
        var call = CreateCall("generate_commit_message", "{}");

        var actual = await tool.ExecuteAsync(call, TestContext.Current.CancellationToken);

        actual.Status.Should().Be(ToolStatus.Succeeded);
        actual.Content.Should().Be("chore(repo): update files");
    }

    [Fact]
    public void Definition_Should_HaveCorrectName()
    {
        var tool = new GenerateCommitMessageTool(new StubCommandRunner(), Root);

        tool.Definition.Name.Should().Be("generate_commit_message");
    }
}
