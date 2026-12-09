using MTPR.Agent.Core.Exceptions;
using MTPR.Agent.Core.Policies;
using MTPR.Agent.Core.Tests.TestDoubles;
using MTPR.Agent.Core.Tests.Tools;

namespace MTPR.Agent.Core.Tests.Policies;

public sealed class WorkspacePathPolicyLinkTests : WorkspaceTestBase
{
    private string workspace => PathOf("workspace");

    private string outside => PathOf("outside");

    [Fact]
    public async Task Resolve_Should_Throw_When_ALinkInsideTheWorkspaceLeadsOutOfIt()
    {
        Directory.CreateDirectory(workspace);
        Directory.CreateDirectory(outside);
        var link = Path.Combine(workspace, "shared");
        await linkAsync(link, outside);

        try
        {
            var policy = new WorkspacePathPolicy(workspace);

            var act = () => policy.Resolve("shared/secret.txt");

            act.Should().Throw<PolicyViolationException>().WithMessage("Path 'shared/secret.txt' leads outside the workspace through a link.");
        }
        finally
        {
            Directory.Delete(link);
        }
    }

    [Fact]
    public async Task Resolve_Should_Throw_When_TheLinkItselfIsNamed()
    {
        Directory.CreateDirectory(workspace);
        Directory.CreateDirectory(outside);
        var link = Path.Combine(workspace, "shared");
        await linkAsync(link, outside);

        try
        {
            var act = () => new WorkspacePathPolicy(workspace).Resolve("shared");

            act.Should().Throw<PolicyViolationException>().WithMessage("*through a link*");
        }
        finally
        {
            Directory.Delete(link);
        }
    }

    [Fact]
    public async Task Resolve_Should_ReturnThePathAsItWasNamed_When_ALinkStaysInsideTheWorkspace()
    {
        Directory.CreateDirectory(Path.Combine(workspace, "real"));
        var link = Path.Combine(workspace, "alias");
        await linkAsync(link, Path.Combine(workspace, "real"));

        try
        {
            var actual = new WorkspacePathPolicy(workspace).Resolve("alias/file.txt");

            actual.Should().Be(Path.Combine(workspace, "alias", "file.txt"));
        }
        finally
        {
            Directory.Delete(link);
        }
    }

    [Fact]
    public async Task Resolve_Should_AcceptThePathsOfAWorkspace_ThatIsReachedThroughALink()
    {
        var physical = PathOf("physical");
        Directory.CreateDirectory(Path.Combine(physical, "src"));
        await linkAsync(workspace, physical);

        try
        {
            var policy = new WorkspacePathPolicy(workspace);

            policy.Resolve("src/App.cs").Should().Be(Path.Combine(workspace, "src", "App.cs"));
            policy.Resolve(string.Empty).Should().Be(workspace);
        }
        finally
        {
            Directory.Delete(workspace);
        }
    }

    [Fact]
    public void Resolve_Should_Throw_When_ALinkToAFileLeadsOutOfTheWorkspace()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Creating a link to a file needs a privilege on Windows.");

        Directory.CreateDirectory(workspace);
        Directory.CreateDirectory(outside);
        File.WriteAllText(Path.Combine(outside, "secret.txt"), "secret");
        File.CreateSymbolicLink(Path.Combine(workspace, "notes.txt"), Path.Combine(outside, "secret.txt"));
        File.CreateSymbolicLink(Path.Combine(workspace, "new.txt"), Path.Combine(outside, "not-there-yet.txt"));
        var policy = new WorkspacePathPolicy(workspace);

        var existing = () => policy.Resolve("notes.txt");
        var missing = () => policy.Resolve("new.txt");

        existing.Should().Throw<PolicyViolationException>().WithMessage("*through a link*");
        missing.Should().Throw<PolicyViolationException>().WithMessage("*through a link*");
    }

    private static Task linkAsync(string link, string target) =>
        DirectoryLink.CreateAsync(link, target, TestContext.Current.CancellationToken);
}
