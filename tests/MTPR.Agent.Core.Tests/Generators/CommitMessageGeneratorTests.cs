using MTPR.Agent.Core.Generators;
using MTPR.Agent.Core.Tests.Tools;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Core.Tests.Generators;

public sealed partial class CommitMessageGeneratorTests : WorkspaceTestBase
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task GenerateAsync_Should_ReportGitErrors(bool staged)
    {
        var runner = new StubCommandRunner
        {
            Outputs = staged ? ["git error"] : ["", "git error"],
            ExitCodes = staged ? [1] : [0, 1]
        };
        var generator = new CommitMessageGenerator(runner, Root);

        var act = () => generator.GenerateAsync(TestContext.Current.CancellationToken);

        await act.Should().ThrowAsync<InvalidOperationException>().WithMessage("*git error*");
    }

    [Fact]
    public async Task GenerateAsync_Should_UseValidFallback_When_ScopeHasNoAllowedCharacters()
    {
        var runner = new StubCommandRunner { Output = "docs/@@@/file.md | 1 +\n 1 file changed, 1 insertion(+)" };
        var generator = new CommitMessageGenerator(runner, Root);

        var result = await generator.GenerateAsync(TestContext.Current.CancellationToken);

        result.Should().Be("docs(repo): add file");
        MTPR.Agent.Core.Validators.CommitMessageValidator.IsValid(result).Should().BeTrue();
    }
    [Fact]
    public async Task GenerateAsync_Should_ReturnMessage_When_StagedChangesExist()
    {
        var runner = new StubCommandRunner
        {
            Output = """
                 src/MTPR.Agent.Core/Tools/GitTool.cs | 10 ++++++++--
                 1 file changed, 8 insertions(+), 2 deletions(-)
                 """
        };
        var generator = new CommitMessageGenerator(runner, Root);

        var result = await generator.GenerateAsync(TestContext.Current.CancellationToken);

        result.Should().MatchRegex(@"^(feat|fix|test|docs|refactor|chore|perf|style)\([\w.\-]+\): \S.*$");
        runner.Arguments.Should().Equal("diff", "--cached", "--stat");
    }

    [Fact]
    public async Task GenerateAsync_Should_CheckUnstagedChanges_When_NoStagedChanges()
    {
        var runner = new StubCommandRunner
        {
            Outputs = new()
            {
                "",
                """
                 tests/MTPR.Agent.Core.Tests/Tools/GitToolTests.cs | 20 ++++++++++++++++++++
                 1 file changed, 20 insertions(+)
                 """
            }
        };
        var generator = new CommitMessageGenerator(runner, Root);

        var result = await generator.GenerateAsync(TestContext.Current.CancellationToken);

        result.Should().MatchRegex(@"^(feat|fix|test|docs|refactor|chore|perf|style)\([\w.\-]+\): \S.*$");
        runner.RunCount.Should().Be(2);
    }

    [Fact]
    public async Task GenerateAsync_Should_ReturnDefault_When_NoChanges()
    {
        var runner = new StubCommandRunner { Output = "" };
        var generator = new CommitMessageGenerator(runner, Root);

        var result = await generator.GenerateAsync(TestContext.Current.CancellationToken);

        result.Should().Be("chore(repo): update files");
    }

    [Fact]
    public async Task GenerateAsync_Should_InferTestType_When_OnlyTestFilesChanged()
    {
        var runner = new StubCommandRunner
        {
            Output = """
                 tests/MTPR.Agent.Core.Tests/Generators/CommitMessageGeneratorTests.cs | 50 ++++++++++++++++++++++++++++++++++++++++++++++++++
                 1 file changed, 50 insertions(+)
                 """
        };
        var generator = new CommitMessageGenerator(runner, Root);

        var result = await generator.GenerateAsync(TestContext.Current.CancellationToken);

        result.Should().StartWith("test(");
    }

    [Fact]
    public async Task GenerateAsync_Should_InferDocsType_When_OnlyDocFilesChanged()
    {
        var runner = new StubCommandRunner
        {
            Output = """
                 docs/coding/m6_git_integration.md | 15 ++++++++++-----
                 README.md                          |  2 +-
                 2 files changed, 11 insertions(+), 6 deletions(-)
                 """
        };
        var generator = new CommitMessageGenerator(runner, Root);

        var result = await generator.GenerateAsync(TestContext.Current.CancellationToken);

        result.Should().StartWith("docs(");
    }

    [Fact]
    public async Task GenerateAsync_Should_InferRefactor_When_MoreDeletionsThanInsertions()
    {
        var runner = new StubCommandRunner
        {
            Output = """
                 src/MTPR.Agent.Core/Tools/GitTool.cs | 25 +++++--------------------
                 1 file changed, 5 insertions(+), 20 deletions(-)
                 """
        };
        var generator = new CommitMessageGenerator(runner, Root);

        var result = await generator.GenerateAsync(TestContext.Current.CancellationToken);

        result.Should().StartWith("refactor(");
    }

    [Fact]
    public async Task GenerateAsync_Should_InferScope_When_MultipleFilesInSameDirectory()
    {
        var runner = new StubCommandRunner
        {
            Output = """
                 src/MTPR.Agent.Core/Tools/GitTool.cs           | 10 ++++++++++
                 src/MTPR.Agent.Core/Tools/ChangeTrackingTool.cs |  5 +++++
                 2 files changed, 15 insertions(+)
                 """
        };
        var generator = new CommitMessageGenerator(runner, Root);

        var result = await generator.GenerateAsync(TestContext.Current.CancellationToken);

        result.Should().Contain("(tools)");
    }

    [Fact]
    public async Task GenerateAsync_Should_HandleSingleFileAddition()
    {
        var runner = new StubCommandRunner
        {
            Output = """
                 src/MTPR.Agent.Core/Generators/CommitMessageGenerator.cs | 180 ++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++
                 1 file changed, 180 insertions(+)
                 """
        };
        var generator = new CommitMessageGenerator(runner, Root);

        var result = await generator.GenerateAsync(TestContext.Current.CancellationToken);

        result.Should().Contain("add ");
    }

    [Fact]
    public async Task GenerateAsync_Should_HandleSingleFileDeletion()
    {
        var runner = new StubCommandRunner
        {
            Output = """
                 src/MTPR.Agent.Core/Generators/OldGenerator.cs | 100 --------------------------------------------------------------------------------------------------------------------------------
                 1 file changed, 100 deletions(-)
                 """
        };
        var generator = new CommitMessageGenerator(runner, Root);

        var result = await generator.GenerateAsync(TestContext.Current.CancellationToken);

        result.Should().Contain("remove ");
    }

    [Fact]
    public async Task GenerateAsync_Should_HandleFileWithoutSlash()
    {
        var runner = new StubCommandRunner
        {
            Output = """
                 README.md | 5 +++++
                 1 file changed, 5 insertions(+)
                 """
        };
        var generator = new CommitMessageGenerator(runner, Root);

        var result = await generator.GenerateAsync(TestContext.Current.CancellationToken);

        result.Should().MatchRegex(@"^(feat|fix|test|docs|refactor|chore|perf|style)\([\w.\-]+\): \S.*$");
    }

    [Fact]
    public async Task GenerateAsync_Should_SanitizeScope_When_DirectoryContainsSpaces()
    {
        var runner = new StubCommandRunner
        {
            Output = """
                 docs/my section/file.md | 10 ++++++++++
                 1 file changed, 10 insertions(+)
                 """
        };
        var generator = new CommitMessageGenerator(runner, Root);

        var result = await generator.GenerateAsync(TestContext.Current.CancellationToken);

        result.Should().Contain("(my-section)");
    }

    [Fact]
    public async Task GenerateAsync_Should_SanitizeScope_When_DirectoryContainsSpecialCharacters()
    {
        var runner = new StubCommandRunner
        {
            Output = """
                 src/My_Component@v2/Tool.cs | 15 +++++++++++++++
                 1 file changed, 15 insertions(+)
                 """
        };
        var generator = new CommitMessageGenerator(runner, Root);

        var result = await generator.GenerateAsync(TestContext.Current.CancellationToken);

        result.Should().Contain("(my-componentv2)");
    }

    [Fact]
    public async Task GenerateAsync_Should_HandleMultipleFilesWithMajorRefactor()
    {
        var runner = new StubCommandRunner
        {
            Output = """
                 src/MTPR.Agent.Core/Tools/GitTool.cs | 100 ++++++----------------------------------------------------
                 src/MTPR.Agent.Core/Tools/CommitTool.cs | 50 +++++++---------------------------
                 2 files changed, 20 insertions(+), 130 deletions(-)
                 """
        };
        var generator = new CommitMessageGenerator(runner, Root);

        var result = await generator.GenerateAsync(TestContext.Current.CancellationToken);

        result.Should().StartWith("refactor(");
        result.Should().Contain("refactor code structure");
    }

    [Fact]
    public async Task GenerateAsync_Should_HandleMultipleFilesWithMajorAdditions()
    {
        var runner = new StubCommandRunner
        {
            Output = """
                 src/MTPR.Agent.Core/Tools/NewTool.cs | 200 ++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++
                 src/MTPR.Agent.Core/Tools/AnotherTool.cs | 150 +++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++
                 2 files changed, 350 insertions(+), 10 deletions(-)
                 """
        };
        var generator = new CommitMessageGenerator(runner, Root);

        var result = await generator.GenerateAsync(TestContext.Current.CancellationToken);

        result.Should().Contain("add new functionality");
    }

    [Fact]
    public async Task GenerateAsync_Should_HandleOnlyInsertionsInSummary()
    {
        var runner = new StubCommandRunner
        {
            Output = """
                 src/MTPR.Agent.Core/Tools/GitTool.cs | 10 ++++++++++
                 1 file changed, 10 insertions(+)
                 """
        };
        var generator = new CommitMessageGenerator(runner, Root);

        var result = await generator.GenerateAsync(TestContext.Current.CancellationToken);

        result.Should().Be("feat(tools): add GitTool");
    }

    [Fact]
    public async Task GenerateAsync_Should_HandleOnlyDeletionsInSummary()
    {
        var runner = new StubCommandRunner
        {
            Output = """
                 src/MTPR.Agent.Core/Tools/GitTool.cs | 25 -------------------------
                 1 file changed, 25 deletions(-)
                 """
        };
        var generator = new CommitMessageGenerator(runner, Root);

        var result = await generator.GenerateAsync(TestContext.Current.CancellationToken);

        result.Should().Be("refactor(tools): remove GitTool");
    }

    [Fact]
    public async Task GenerateAsync_Should_ReturnDefault_When_DiffHasNoFileEntries()
    {
        var runner = new StubCommandRunner { Output = "1 file changed, 1 insertion(+)" };
        var generator = new CommitMessageGenerator(runner, Root);

        var result = await generator.GenerateAsync(TestContext.Current.CancellationToken);

        result.Should().Be("chore(repo): update files");
    }

    [Fact]
    public async Task GenerateAsync_Should_DescribeBalancedChangesAcrossDirectories()
    {
        var runner = new StubCommandRunner
        {
            Output = """
                 alpha/First.cs | 2 +-
                 beta/Second.cs | 2 +-
                 2 files changed, 2 insertions(+), 2 deletions(-)
                 """
        };
        var generator = new CommitMessageGenerator(runner, Root);

        var result = await generator.GenerateAsync(TestContext.Current.CancellationToken);

        result.Should().Be("chore(repo): update 2 files");
    }

    [Theory]
    [InlineData("alpha", "alphabet")]
    [InlineData("alphabet", "alpha")]
    public async Task GenerateAsync_Should_HandlePathsWhereOneIsPrefixOfAnother(string first, string second)
    {
        var runner = new StubCommandRunner { Output = $"{first} | 2 +-\n{second} | 2 +-\n2 files changed, 2 insertions(+), 2 deletions(-)" };
        var generator = new CommitMessageGenerator(runner, Root);

        var result = await generator.GenerateAsync(TestContext.Current.CancellationToken);

        result.Should().Be("chore(repo): update 2 files");
    }

    [Fact]
    public async Task GenerateAsync_Should_DescribeSingleFileWithMixedChanges()
    {
        var runner = new StubCommandRunner
        {
            Output = """
                 src/Feature.cs | 2 +-
                 1 file changed, 1 insertion(+), 1 deletion(-)
                 """
        };
        var generator = new CommitMessageGenerator(runner, Root);

        var result = await generator.GenerateAsync(TestContext.Current.CancellationToken);

        result.Should().Be("chore(src): update Feature");
    }
}
