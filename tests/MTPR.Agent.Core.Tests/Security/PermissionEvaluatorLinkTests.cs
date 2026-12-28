using System.Text.Json;
using MTPR.Agent.Core.Exceptions;
using MTPR.Agent.Core.Models;
using MTPR.Agent.Core.Models.Security;
using MTPR.Agent.Core.Options;
using MTPR.Agent.Core.Paths;
using MTPR.Agent.Core.Policies;
using MTPR.Agent.Core.Security;
using MTPR.Agent.Core.Tests.Tools;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Core.Tests.Security;

/// <summary>
/// A link gives a directory a second name. The permissions know both.
/// </summary>
public sealed class PermissionEvaluatorLinkTests : WorkspaceTestBase
{
    [Theory]
    [InlineData("write_file", """{"path":"docs/shared/pre-commit","content":"x"}""")]
    [InlineData("edit_file", """{"path":"docs/shared/pre-commit","edits":[{"old_text":"a","new_text":"b"}]}""")]
    [InlineData("delete_file", """{"path":"docs/shared/pre-commit"}""")]
    [InlineData("move_file", """{"source":"hook.sh","destination":"docs/shared/pre-commit"}""")]
    [InlineData("move_file", """{"source":"docs/shared/pre-commit","destination":"hook.sh"}""")]
    public async Task Evaluate_Should_DenyAFileToolThatWritesIntoTheDataOfGit_ThroughALink(string tool, string json)
    {
        await withLinkAsync(".git/hooks", () =>
        {
            var target = evaluator(PermissionMode.Autonomous, PermissionRule.ForAccess(ToolAccess.Write, PermissionDecision.Allow, "**"));

            var actual = target.Evaluate(CreateCall(tool, json));

            actual.Decision.Should().Be(PermissionDecision.Deny);
            actual.Reason.Should().Be("Files below a '.git' directory are changed only by the Git tool.");
        });
    }

    [Theory]
    [InlineData("read_file", """{"path":"docs/shared/key.txt"}""", PermissionDecision.Deny)]
    [InlineData("search_files", """{"query":"x","path":"docs/shared"}""", PermissionDecision.Deny)]
    [InlineData("list_directory", """{"path":"docs/shared"}""", PermissionDecision.Deny)]
    [InlineData("read_file", """{"path":"docs/index.md"}""", PermissionDecision.Allow)]
    public async Task Evaluate_Should_ApplyARuleThatRestricts_ToThePlaceBehindALink(string tool, string json, PermissionDecision expected)
    {
        await withLinkAsync("secrets", () =>
        {
            var target = evaluator(PermissionMode.Default, PermissionRule.ForAccess(ToolAccess.Read, PermissionDecision.Deny, "secrets/**"));

            target.Evaluate(CreateCall(tool, json)).Decision.Should().Be(expected);
        });
    }

    [Fact]
    public async Task Evaluate_Should_ApplyARuleThatAllows_OnlyWhenItDescribesThePlaceBehindALinkAsWell()
    {
        await withLinkAsync("secrets", () =>
        {
            var target = evaluator(PermissionMode.Default, PermissionRule.ForAccess(ToolAccess.Write, PermissionDecision.Allow, "docs/**"));

            target.Evaluate(CreateCall("write_file", """{"path":"docs/index.md","content":"x"}""")).Decision.Should().Be(PermissionDecision.Allow);
            target.Evaluate(CreateCall("write_file", """{"path":"docs/shared/key.txt","content":"x"}""")).Decision.Should().Be(PermissionDecision.Ask);
        });
    }

    [Fact]
    public async Task Evaluate_Should_CompareTheNameOfAPath_When_ItsLinksLeadInACircle()
    {
        var first = PathOf("first");
        var second = PathOf("second");
        await DirectoryLink.CreateAsync(first, second, TestContext.Current.CancellationToken);
        await DirectoryLink.CreateAsync(second, first, TestContext.Current.CancellationToken);

        try
        {
            var place = () => PhysicalPath.Resolve(first);
            var target = evaluator(PermissionMode.Default, PermissionRule.ForAccess(ToolAccess.Read, PermissionDecision.Deny, "first/**"));

            place.Should().Throw<IOException>();
            target.Evaluate(CreateCall("read_file", """{"path":"first/a.txt"}""")).Decision.Should().Be(PermissionDecision.Deny);
            target.Evaluate(CreateCall("read_file", """{"path":"second/a.txt"}""")).Decision.Should().Be(PermissionDecision.Allow);
        }
        finally
        {
            DirectoryLink.Delete(first);
            DirectoryLink.Delete(second);
        }
    }

    [Fact]
    public async Task Evaluate_Should_CompareOnlyTheName_OfAPathOutsideTheWorkspace()
    {
        // The tools refuse the path for its name, wherever its link leads. Before that nobody asks a server or a drive that a model names.
        var workspace = PathOf("workspace");
        var link = PathOf("link");
        Directory.CreateDirectory(Path.Combine(workspace, "secrets"));
        await DirectoryLink.CreateAsync(link, Path.Combine(workspace, "secrets"), TestContext.Current.CancellationToken);
        var outside = Path.Combine(link, "key.txt");
        PermissionOptions options = new(PermissionMode.Default, [PermissionRule.ForAccess(ToolAccess.Read, PermissionDecision.Deny, "secrets/**")]);
        PermissionEvaluator target = new(options, workspace, new HashSet<string>());

        var refused = () => new WorkspacePathPolicy(workspace).Resolve(outside);

        target.Evaluate(callFor(outside)).Decision.Should().Be(PermissionDecision.Allow);
        refused.Should().Throw<PolicyViolationException>().WithMessage($"Path '{outside}' is outside the workspace.");
        target.Evaluate(callFor("secrets/key.txt")).Decision.Should().Be(PermissionDecision.Deny);

        static ToolCall callFor(string path) => CreateCall("read_file", JsonSerializer.Serialize(new Dictionary<string, string> { ["path"] = path }));
    }

    // The link 'docs/shared' leads to another directory of the same workspace.
    private async Task withLinkAsync(string place, Action check)
    {
        var link = PathOf(Path.Combine("docs", "shared"));
        Directory.CreateDirectory(PathOf(place));
        Directory.CreateDirectory(PathOf("docs"));
        await DirectoryLink.CreateAsync(link, Path.GetFullPath(PathOf(place)), TestContext.Current.CancellationToken);

        try
        {
            check();
        }
        finally
        {
            DirectoryLink.Delete(link);
        }
    }

    private PermissionEvaluator evaluator(PermissionMode mode, params PermissionRule[] rules) =>
        new(new PermissionOptions(mode, rules), Root, new HashSet<string>());
}
