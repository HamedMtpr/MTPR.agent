using MTPR.Agent.Core.Exceptions;
using MTPR.Agent.Core.Policies;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Core.Tests.Policies;

public sealed class WorkspacePathPolicyTests : UnitTest
{
    private readonly string root = Path.Combine(Path.GetTempPath(), "workspace");
    private readonly WorkspacePathPolicy policy;

    public WorkspacePathPolicyTests()
    {
        policy = new(root);
    }

    [Fact]
    public void Constructor_Should_Throw_When_RootIsBlank()
    {
        var act = () => new WorkspacePathPolicy(" ");

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Resolve_Should_Throw_When_PathIsNull()
    {
        var act = () => policy.Resolve(null!);

        act.Should().Throw<ArgumentNullException>();
    }

    [Theory]
    [InlineData("file.txt")]
    [InlineData("src/app/file.txt")]
    [InlineData("src/../file.txt")]
    [InlineData("..file.txt")]
    public void Resolve_Should_ReturnAbsolutePath_When_PathIsInsideWorkspace(string path)
    {
        var actual = policy.Resolve(path);

        actual.Should().StartWith(Path.GetFullPath(root));
        Path.IsPathRooted(actual).Should().BeTrue();
    }

    [Fact]
    public void Resolve_Should_ReturnRoot_When_PathIsEmpty()
    {
        var actual = policy.Resolve(string.Empty);

        actual.Should().Be(Path.GetFullPath(root));
    }

    [Fact]
    public void Resolve_Should_AcceptAbsolutePath_When_InsideWorkspace()
    {
        var path = Path.Combine(root, "a.txt");

        var actual = policy.Resolve(path);

        actual.Should().Be(Path.GetFullPath(path));
    }

    [Theory]
    [InlineData("..")]
    [InlineData("../other.txt")]
    [InlineData("src/../../other.txt")]
    public void Resolve_Should_Throw_When_PathEscapesWorkspace(string path)
    {
        var act = () => policy.Resolve(path);

        act.Should().
            Throw<PolicyViolationException>().
            WithMessage($"*'{path}'*");
    }

    [Fact]
    public void Resolve_Should_Throw_When_ThePathHoldsANullCharacter()
    {
        var act = () => policy.Resolve("notes\0.txt");

        act.Should().Throw<PolicyViolationException>().WithMessage("Path 'notes<U+0000>.txt' holds a character that the name of a file cannot have.");
    }

    [Theory]
    [InlineData("notes.txt:hidden")]
    [InlineData("notes.txt::$DATA")]
    [InlineData(".git::$INDEX_ALLOCATION/config")]
    public void Resolve_Should_RefuseAColon_OnlyWhereItNamesAStream(string path)
    {
        // Windows reaches the content of a file and the entries of a directory through such a name. Elsewhere it is the name of a file of its own.
        var act = () => policy.Resolve(path);

        if (OperatingSystem.IsWindows())
        {
            act.Should().Throw<PolicyViolationException>().WithMessage($"Path '{path}' holds a character that the name of a file cannot have.");
        }
        else
        {
            act().Should().Be(Path.Combine(Path.GetFullPath(root), path));
        }
    }

    [Fact]
    public void Resolve_Should_Throw_When_AbsolutePathIsOutsideWorkspace()
    {
        var path = Path.Combine(Path.GetTempPath(), "workspace-other", "a.txt");

        var act = () => policy.Resolve(path);

        act.Should().Throw<PolicyViolationException>();
    }

    [Fact]
    public async Task Resolve_Should_Throw_When_ThePathLeadsToADirectoryWhoseNameDiffersOnlyInItsCase()
    {
        var parent = Path.Combine(Path.GetTempPath(), $"mtpr-policy-{Guid.NewGuid():N}");

        try
        {
            var (workspace, other) = await TestDirectory.CreateTwinsAsync(parent, TestContext.Current.CancellationToken);
            var target = new WorkspacePathPolicy(workspace);

            foreach (var path in new[] { "../project/secret.txt", "../project", Path.Combine(other, "secret.txt") })
            {
                target.Invoking(policy => policy.Resolve(path)).Should().Throw<PolicyViolationException>().WithMessage($"Path '{path}' is outside the workspace.");
            }

            target.Resolve("../Project/notes.txt").Should().Be(Path.Combine(workspace, "notes.txt"));
        }
        finally
        {
            TestDirectory.Delete(parent);
        }
    }
}
