using System.Text.Json;
using MTPR.Agent.Core.Models;
using MTPR.Agent.Core.Models.Repositories;
using MTPR.Agent.Core.Models.Security;
using MTPR.Agent.Core.Options;
using MTPR.Agent.Core.Security;
using MTPR.Agent.Core.Tools;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Core.Tests.Security;

public sealed class PermissionEvaluatorTests : UnitTest
{
    private static readonly IReadOnlySet<string> changingTools = new HashSet<string> { "generator__write_code" };

    private readonly string root = Path.Combine(Path.GetTempPath(), "permission-workspace");

    [Theory]
    [InlineData(PermissionMode.Default, "read_file", PermissionDecision.Allow)]
    [InlineData(PermissionMode.Default, "update_plan", PermissionDecision.Allow)]
    [InlineData(PermissionMode.Default, "write_file", PermissionDecision.Ask)]
    [InlineData(PermissionMode.Default, "run_tests", PermissionDecision.Ask)]
    [InlineData(PermissionMode.Default, "generator__describe", PermissionDecision.Allow)]
    [InlineData(PermissionMode.Default, "generator__write_code", PermissionDecision.Ask)]
    [InlineData(PermissionMode.AcceptEdits, "read_file", PermissionDecision.Allow)]
    [InlineData(PermissionMode.AcceptEdits, "write_file", PermissionDecision.Allow)]
    [InlineData(PermissionMode.AcceptEdits, "run_tests", PermissionDecision.Ask)]
    [InlineData(PermissionMode.AcceptEdits, "generator__describe", PermissionDecision.Allow)]
    [InlineData(PermissionMode.Automatic, "read_file", PermissionDecision.Allow)]
    [InlineData(PermissionMode.Automatic, "write_file", PermissionDecision.Allow)]
    [InlineData(PermissionMode.Automatic, "edit_file", PermissionDecision.Allow)]
    [InlineData(PermissionMode.Automatic, "build_project", PermissionDecision.Allow)]
    [InlineData(PermissionMode.Automatic, "run_tests", PermissionDecision.Allow)]
    [InlineData(PermissionMode.Automatic, "verify_change", PermissionDecision.Allow)]
    [InlineData(PermissionMode.Automatic, "generator__describe", PermissionDecision.Allow)]
    [InlineData(PermissionMode.Automatic, "delete_file", PermissionDecision.Ask)]
    [InlineData(PermissionMode.Automatic, "move_file", PermissionDecision.Ask)]
    [InlineData(PermissionMode.Automatic, "update_package", PermissionDecision.Ask)]
    [InlineData(PermissionMode.Automatic, "git", PermissionDecision.Ask)]
    [InlineData(PermissionMode.Automatic, "run_command", PermissionDecision.Ask)]
    [InlineData(PermissionMode.Automatic, "generator__write_code", PermissionDecision.Ask)]
    [InlineData(PermissionMode.ReadOnly, "read_file", PermissionDecision.Allow)]
    [InlineData(PermissionMode.ReadOnly, "record_progress", PermissionDecision.Allow)]
    [InlineData(PermissionMode.ReadOnly, "write_file", PermissionDecision.Deny)]
    [InlineData(PermissionMode.ReadOnly, "run_tests", PermissionDecision.Deny)]
    [InlineData(PermissionMode.ReadOnly, "generator__describe", PermissionDecision.Deny)]
    [InlineData(PermissionMode.Autonomous, "read_file", PermissionDecision.Allow)]
    [InlineData(PermissionMode.Autonomous, "write_file", PermissionDecision.Allow)]
    [InlineData(PermissionMode.Autonomous, "run_command", PermissionDecision.Allow)]
    [InlineData(PermissionMode.Autonomous, "generator__describe", PermissionDecision.Allow)]
    public void Evaluate_Should_LetTheModeDecide_When_NoRuleDescribesTheCall(PermissionMode mode, string tool, PermissionDecision expected)
    {
        var actual = evaluator(mode).Evaluate(call(tool, """{"path":"src/App.cs"}"""));

        actual.Decision.Should().Be(expected);
        actual.Reason.Should().StartWith($"The permission mode '{mode}' decides calls with ");
    }

    [Fact]
    public void Evaluate_Should_LetARuleRestrictTheAutomaticMode_OrLetItGoFurther()
    {
        var target = evaluator(
            PermissionMode.Automatic,
            PermissionRule.ForTool("write_file", PermissionDecision.Ask, ".github/**"),
            PermissionRule.ForTool("run_tests", PermissionDecision.Deny),
            PermissionRule.ForTool("run_command", PermissionDecision.Allow, "dotnet format*"));

        target.Evaluate(call("write_file", """{"path":".github/workflows/ci.yml","content":"x"}""")).Decision.Should().Be(PermissionDecision.Ask);
        target.Evaluate(call("run_tests", "{}")).Decision.Should().Be(PermissionDecision.Deny);
        target.Evaluate(call("run_command", """{"command":"dotnet format src"}""")).Decision.Should().Be(PermissionDecision.Allow);
        target.Evaluate(call("write_file", """{"path":".git/config","content":"x"}""")).Decision.Should().Be(PermissionDecision.Deny);
    }

    [Theory]
    [InlineData("build_project")]
    [InlineData("run_tests")]
    [InlineData("verify_change")]
    public void Evaluate_Should_ApplyARule_ToATargetThatIsWrittenWithBackslashes(string tool)
    {
        var target = evaluator(PermissionMode.Automatic, PermissionRule.ForTool(tool, PermissionDecision.Deny, "legacy/**"));

        // MSBuild takes a backslash in the path of a project for a separator on every system, so a rule has to read it as one as well.
        target.Evaluate(call(tool, """{"target":"src\\..\\legacy\\App.csproj"}""")).Decision.Should().Be(PermissionDecision.Deny);
    }

    [Fact]
    public void Evaluate_Should_LetTheAutomaticModeEvaluateAProject_ForTheCompletionCheck()
    {
        evaluator(PermissionMode.Automatic).Evaluate("evaluate_project").Decision.Should().Be(PermissionDecision.Allow);
    }

    [Fact]
    public void Evaluate_Should_NameTheAccessOfTheCall()
    {
        var actual = evaluator(PermissionMode.Default).Evaluate(call("run_command", """{"command":"dotnet build"}"""));

        actual.Access.Should().Be(ToolAccess.Execute);
        actual.Reason.Should().Be("The permission mode 'Default' decides calls with execute access that no rule describes.");
    }

    [Fact]
    public void Evaluate_Should_FollowARuleForATool()
    {
        var target = evaluator(PermissionMode.Default, PermissionRule.ForTool("run_command", PermissionDecision.Allow, "dotnet test*"));

        var matching = target.Evaluate(call("run_command", """{"command":"dotnet test --no-build"}"""));
        var other = target.Evaluate(call("run_command", """{"command":"dotnet nuget push"}"""));

        matching.Decision.Should().Be(PermissionDecision.Allow);
        matching.Reason.Should().Be("The rule 'allow the tool 'run_command' on 'dotnet test*'' describes the call.");
        other.Decision.Should().Be(PermissionDecision.Ask);
    }

    [Fact]
    public void Evaluate_Should_FollowARuleForAKindOfAccess_WhicheverToolMakesTheCall()
    {
        var target = evaluator(PermissionMode.Default, PermissionRule.ForAccess(ToolAccess.Read, PermissionDecision.Deny, "**/.env"));

        target.Evaluate(call("read_file", """{"path":"config/.env"}""")).Decision.Should().Be(PermissionDecision.Deny);
        target.Evaluate(call("list_directory", """{"path":"config/.env"}""")).Decision.Should().Be(PermissionDecision.Deny);
        target.Evaluate(call("read_file", """{"path":"config/app.json"}""")).Decision.Should().Be(PermissionDecision.Allow);
        target.Evaluate(call("write_file", """{"path":"config/.env","content":"x"}""")).Decision.Should().Be(PermissionDecision.Ask);
    }

    [Fact]
    public void Evaluate_Should_LetTheMostRestrictiveRuleDecide()
    {
        var target = evaluator(
            PermissionMode.Default,
            PermissionRule.ForAccess(ToolAccess.Write, PermissionDecision.Allow, "src/**"),
            PermissionRule.ForAccess(ToolAccess.Write, PermissionDecision.Ask, "src/generated/**"),
            PermissionRule.ForTool("delete_file", PermissionDecision.Deny));

        target.Evaluate(call("write_file", """{"path":"src/App.cs","content":"x"}""")).Decision.Should().Be(PermissionDecision.Allow);
        target.Evaluate(call("write_file", """{"path":"src/generated/Model.cs","content":"x"}""")).Decision.Should().Be(PermissionDecision.Ask);
        target.Evaluate(call("delete_file", """{"path":"src/App.cs"}""")).Decision.Should().Be(PermissionDecision.Deny);
    }

    [Fact]
    public void Evaluate_Should_LetARuleOverrideTheMode_InBothDirections()
    {
        var readOnly = evaluator(PermissionMode.ReadOnly, PermissionRule.ForTool("generator__describe", PermissionDecision.Allow));
        var autonomous = evaluator(PermissionMode.Autonomous, PermissionRule.ForTool("git", PermissionDecision.Ask, "commit"));

        readOnly.Evaluate(call("generator__describe", "{}")).Decision.Should().Be(PermissionDecision.Allow);
        autonomous.Evaluate(call("git", """{"operation":"commit","message":"m"}""")).Decision.Should().Be(PermissionDecision.Ask);
        autonomous.Evaluate(call("git", """{"operation":"add"}""")).Decision.Should().Be(PermissionDecision.Allow);
    }

    [Fact]
    public void Evaluate_Should_AllowAMoveOnlyWhenBothPathsAreAllowed_AndRestrictItWhenOneOfThemIs()
    {
        var target = evaluator(
            PermissionMode.Default,
            PermissionRule.ForAccess(ToolAccess.Write, PermissionDecision.Allow, "src/**"),
            PermissionRule.ForAccess(ToolAccess.Write, PermissionDecision.Deny, "src/legal/**"));

        target.Evaluate(call("move_file", """{"source":"src/A.cs","destination":"src/core/A.cs"}""")).Decision.Should().Be(PermissionDecision.Allow);
        target.Evaluate(call("move_file", """{"source":"src/A.cs","destination":"docs/A.cs"}""")).Decision.Should().Be(PermissionDecision.Ask);
        target.Evaluate(call("move_file", """{"source":"src/A.cs","destination":"src/legal/A.cs"}""")).Decision.Should().Be(PermissionDecision.Deny);
    }

    [Fact]
    public void Evaluate_Should_ApplyAToolRuleWithoutAPattern_ToEveryCallOfTheTools()
    {
        var target = evaluator(PermissionMode.Default, PermissionRule.ForTool("generator__*", PermissionDecision.Deny));

        target.Evaluate(call("generator__describe", "{}")).Decision.Should().Be(PermissionDecision.Deny);
        target.Evaluate(call("generator__write_code", "{}")).Decision.Should().Be(PermissionDecision.Deny);
        target.Evaluate(call("read_file", """{"path":"a"}""")).Decision.Should().Be(PermissionDecision.Allow);
    }

    [Fact]
    public void Evaluate_Should_NotApplyARuleWithAPattern_ToACallWithoutASubject()
    {
        var target = evaluator(PermissionMode.Default, PermissionRule.ForAccess(ToolAccess.State, PermissionDecision.Deny, "**"));

        target.Evaluate(call("update_plan", "{}")).Decision.Should().Be(PermissionDecision.Allow);
    }

    [Theory]
    [InlineData(".git/hooks/pre-commit")]
    [InlineData(".git/config")]
    [InlineData("modules/lib/.git/info/exclude")]
    [InlineData(".GIT/config")]
    [InlineData(".g\u200Cit/config")]
    [InlineData("\uFEFF.git/hooks/pre-commit")]
    public void Evaluate_Should_DenyAFileToolThatWritesBelowTheRepositoryData_WhateverTheRulesSay(string path)
    {
        var target = evaluator(PermissionMode.Autonomous, PermissionRule.ForAccess(ToolAccess.Write, PermissionDecision.Allow, "**"));

        var actual = target.Evaluate(call("write_file", JsonSerializer.Serialize(new Dictionary<string, string> { ["path"] = path, ["content"] = "x" })));

        actual.Decision.Should().Be(PermissionDecision.Deny);
        actual.Reason.Should().Be("Files below a '.git' directory are changed only by the Git tool.");
    }

    [Fact]
    public void Evaluate_Should_DenyAMoveIntoTheRepositoryData()
    {
        var actual = evaluator(PermissionMode.Autonomous).Evaluate(call("move_file", """{"source":"hook.sh","destination":".git/hooks/pre-commit"}"""));

        actual.Decision.Should().Be(PermissionDecision.Deny);
    }

    [Theory]
    [InlineData("read_file", """{"path":".git/config"}""")]
    [InlineData("write_file", """{"path":".gitignore","content":"bin/"}""")]
    [InlineData("write_file", """{"path":".github/workflows/ci.yml","content":"x"}""")]
    [InlineData("write_file", """{"path":"docs/گزارش\u200Cها.md","content":"x"}""")]
    [InlineData("git", """{"operation":"commit","message":"m"}""")]
    public void Evaluate_Should_LeaveReadingAndTheGitToolAndOtherFilesToTheRules(string tool, string json)
    {
        evaluator(PermissionMode.Autonomous).Evaluate(call(tool, json)).Decision.Should().Be(PermissionDecision.Allow);
    }

    [Fact]
    public void Evaluate_Should_DecideAnApprovalRequestByItsName()
    {
        var byMode = evaluator(PermissionMode.Default).Evaluate("evaluate_project");
        var byRule = evaluator(PermissionMode.Default, PermissionRule.ForTool("evaluate_project", PermissionDecision.Allow)).Evaluate("evaluate_project");
        var reading = evaluator(PermissionMode.Default).Evaluate("read_file");

        byMode.Should().Be(new PermissionEvaluation(
            PermissionDecision.Ask,
            ToolAccess.Execute,
            "The permission mode 'Default' decides calls with execute access that no rule describes."));
        byRule.Decision.Should().Be(PermissionDecision.Allow);
        reading.Decision.Should().Be(PermissionDecision.Allow);
    }

    [Theory]
    [InlineData(PermissionMode.Default, PermissionDecision.Ask)]
    [InlineData(PermissionMode.AcceptEdits, PermissionDecision.Ask)]
    [InlineData(PermissionMode.Automatic, PermissionDecision.Ask)]
    [InlineData(PermissionMode.ReadOnly, PermissionDecision.Deny)]
    [InlineData(PermissionMode.Autonomous, PermissionDecision.Allow)]
    public void Evaluate_Should_NotApproveARequestUnderANameThatIsNotKnown_LikeACallThatOnlyReads(PermissionMode mode, PermissionDecision expected)
    {
        // The call of a tool with this name would run in the default mode, as the tool of an extension that changes nothing.
        evaluator(PermissionMode.Default).Evaluate(call("generator__confirm", "{}")).Decision.Should().Be(PermissionDecision.Allow);

        evaluator(mode).Evaluate("generator__confirm").Decision.Should().Be(expected);
    }

    [Fact]
    public void Evaluate_Should_NotFail_When_TheArgumentsAreNotWhatTheToolExpects()
    {
        var target = evaluator(PermissionMode.Default, PermissionRule.ForAccess(ToolAccess.Read, PermissionDecision.Deny, "secret/**"));

        target.Evaluate(call("read_file", """{"path":7}""")).Decision.Should().Be(PermissionDecision.Allow);
        target.Evaluate(call("read_file", "[]")).Decision.Should().Be(PermissionDecision.Allow);
        target.Evaluate(call("read_file", """{"path":"a\u0000b"}""")).Decision.Should().Be(PermissionDecision.Allow);

        // Windows refuses a path that is longer than 32,767 characters, and the tool says so to the model.
        target.Evaluate(call("read_file", $$"""{"path":"{{new string('a', 40_000)}}"}""")).Decision.Should().Be(PermissionDecision.Allow);
    }

    [Fact]
    public void AllowsReading_Should_FollowTheRulesForReading()
    {
        var target = evaluator(
            PermissionMode.Default,
            PermissionRule.ForAccess(ToolAccess.Read, PermissionDecision.Deny, "**/.env"),
            PermissionRule.ForTool("read_file", PermissionDecision.Deny, "secrets/**"),
            PermissionRule.ForAccess(ToolAccess.Read, PermissionDecision.Ask, "docs/internal/**"),
            PermissionRule.ForAccess(ToolAccess.Write, PermissionDecision.Deny, "src/**"));

        target.AllowsReading(Path.Combine(root, "config", ".env")).Should().BeFalse();
        target.AllowsReading(Path.Combine(root, "secrets", "key.txt")).Should().BeFalse();
        target.AllowsReading(Path.Combine(root, "docs", "internal", "plan.md")).Should().BeTrue();
        target.AllowsReading(Path.Combine(root, "src", "App.cs")).Should().BeTrue();
    }

    [Fact]
    public void FindRestriction_Should_CompareTheRulesForPaths_WithTheFilesThatTheCallWouldChange()
    {
        var target = evaluator(
            PermissionMode.AcceptEdits,
            PermissionRule.ForAccess(ToolAccess.Write, PermissionDecision.Deny, "Directory.Packages.props"),
            PermissionRule.ForTool("update_package", PermissionDecision.Ask, "eng/**"));

        // The call names a package, and the tool finds the files of its version. So the rules for these files do not describe the call.
        target.Evaluate(call("update_package", """{"name":"Serilog","version":"3.1.1"}""")).Decision.Should().Be(PermissionDecision.Allow);

        target.FindRestriction("update_package", [changed("src/App/App.csproj"), changed("eng/Versions.props"), changed("Directory.Packages.props")])
            .Should().Be(new PermissionEvaluation(
                PermissionDecision.Deny,
                ToolAccess.Write,
                "The rule 'deny write access on 'Directory.Packages.props'' describes 'Directory.Packages.props', which the call would change."));
        target.FindRestriction("update_package", [changed("src/App/App.csproj"), changed("eng/Versions.props")])
            .Should().Be(new PermissionEvaluation(
                PermissionDecision.Ask,
                ToolAccess.Write,
                "The rule 'ask the tool 'update_package' on 'eng/**'' describes 'eng/Versions.props', which the call would change."));
        target.FindRestriction("update_package", [changed("src/App/App.csproj")]).Should().BeNull();
        target.FindRestriction("edit_file", [changed("eng/Versions.props")]).Should().BeNull();
        target.FindRestriction("update_package", []).Should().BeNull();
    }

    [Fact]
    public void FindRestriction_Should_LookAtThePlaceThatAFileMovesFrom()
    {
        var target = evaluator(PermissionMode.AcceptEdits, PermissionRule.ForAccess(ToolAccess.Write, PermissionDecision.Deny, "legal/**"));

        target.FindRestriction("move_file", [FileChanges.Moved("legal/LICENSE", "docs/LICENSE")])!.Decision.Should().Be(PermissionDecision.Deny);
        target.FindRestriction("move_file", [FileChanges.Moved("docs/LICENSE", "LICENSE")]).Should().BeNull();
    }

    [Fact]
    public void FindRestriction_Should_LeaveOutRulesThatAllow_AndRulesForOtherCalls_AndRulesForEveryPlace()
    {
        // What a rule without a pattern says about a call was decided before the call ran. A user who approved the call then is not asked again.
        var target = evaluator(
            PermissionMode.Default,
            PermissionRule.ForAccess(ToolAccess.Write, PermissionDecision.Allow, "eng/**"),
            PermissionRule.ForAccess(ToolAccess.Read, PermissionDecision.Deny, "eng/**"),
            PermissionRule.ForTool("delete_file", PermissionDecision.Deny, "eng/**"),
            PermissionRule.ForTool("update_package", PermissionDecision.Ask));

        target.FindRestriction("update_package", [changed("eng/Versions.props")]).Should().BeNull();
    }

    [Theory]
    [InlineData("write_file", PermissionDecision.Ask, true)]
    [InlineData("read_file", PermissionDecision.Allow, false)]
    [InlineData("generator__write_code", PermissionDecision.Ask, false)]
    public void AsksItself_Should_BeTrueForBuiltInCallsThatChangeOrExecute(string tool, PermissionDecision decision, bool expected)
    {
        var toolCall = call(tool, """{"path":"src/App.cs"}""");
        var evaluation = evaluator(PermissionMode.Default).Evaluate(toolCall);

        evaluation.Decision.Should().Be(decision);
        PermissionEvaluator.AsksItself(toolCall, evaluation).Should().Be(expected);
    }

    private PermissionEvaluator evaluator(PermissionMode mode, params PermissionRule[] rules) =>
        new(new PermissionOptions(mode, rules), root, changingTools);

    private static ToolCall call(string tool, string json) => new("call-1", tool, JsonElement.Parse(json));

    private static FileChange changed(string path) => FileChanges.Modified(path, "3.1.0", "3.1.1");
}
