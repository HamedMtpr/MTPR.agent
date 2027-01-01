using System.Globalization;
using System.Text.Json;
using MTPR.Agent.Core.Models;
using MTPR.Agent.Core.Models.Repositories;
using MTPR.Agent.Core.Models.Security;
using MTPR.Agent.Core.Options;

namespace MTPR.Agent.Core.Security;

/// <summary>
/// Decides whether a tool call runs, runs after the user approved it, or does not run.
/// Of the rules that describe the call the most restrictive one decides; without such a rule the mode decides by what the call does.
/// </summary>
internal sealed class PermissionEvaluator
{
    private const string repositoryData = ".git";
    private const string readTool = "read_file";

    private static readonly JsonElement noArguments = JsonElement.Parse("{}");

    private readonly PermissionMode mode;
    private readonly List<CompiledRule> rules;
    private readonly string workspaceRoot;
    private readonly IReadOnlySet<string> workspaceChangingTools;

    /// <param name="options">The mode and the rules.</param>
    /// <param name="workspaceRoot">The workspace root that the paths of a call are relative to.</param>
    /// <param name="workspaceChangingTools">The names of the tools of extensions that can change files in the workspace.</param>
    public PermissionEvaluator(PermissionOptions options, string workspaceRoot, IReadOnlySet<string> workspaceChangingTools)
    {
        mode = options.Mode;
        rules = [.. options.Rules.Select(rule => new CompiledRule(rule))];
        this.workspaceRoot = Path.GetFullPath(workspaceRoot);
        this.workspaceChangingTools = workspaceChangingTools;
    }

    /// <summary>
    /// Decides an approval request that does not belong to the running tool call. It has a name and no arguments.
    /// Whoever asks under a name that the permissions do not know wants an answer, so such a request is decided like the start of a program
    /// and not approved like a call that only reads.
    /// </summary>
    public PermissionEvaluation Evaluate(string action)
    {
        var access = ToolAccessCatalog.Classify(action, noArguments, workspaceChangingTools);

        return decide(
            action,
            access == ToolAccess.Extension ? ToolAccess.Execute : access,
            ToolAccessCatalog.SubjectsOf(action, noArguments, workspaceRoot));
    }

    public PermissionEvaluation Evaluate(ToolCall call) => evaluate(call.Name, call.Arguments);

    /// <summary>
    /// Determines whether the call asks the user for approval by itself when it is allowed to run after approval.
    /// </summary>
    public static bool AsksItself(ToolCall call, PermissionEvaluation evaluation) =>
        ToolAccessCatalog.AsksItself(call.Name, evaluation.Access);

    /// <summary>
    /// Determines whether the permissions let the file tools read a file. A search skips the files that they do not.
    /// </summary>
    public bool AllowsReading(string path) =>
        decide(readTool, ToolAccess.Read, new(true, [ToolAccessCatalog.RelativePath(workspaceRoot, path)])).Decision != PermissionDecision.Deny;

    /// <summary>
    /// Finds the rule that restricts what a call is about to change. A tool can find the files of its change by itself, such as those that define
    /// the version of a package. The arguments of its call do not name them, so the rules for their paths are compared with the files here.
    /// </summary>
    /// <param name="tool">The tool of the call.</param>
    /// <param name="changes">The changes that the call makes when they are approved.</param>
    /// <returns>The most restrictive decision about one of the files, or <see langword="null"/> when no rule for a path restricts any of them.</returns>
    public PermissionEvaluation? FindRestriction(string tool, IReadOnlyList<FileChange> changes) =>
        changes.SelectMany(change => restrictionsOf(tool, change)).MaxBy(restriction => restriction.Decision);

    private IEnumerable<PermissionEvaluation> restrictionsOf(string tool, FileChange change)
    {
        var subjects = ToolAccessCatalog.SubjectsOf(change, workspaceRoot);

        return rules
            .Where(rule => rule.RestrictsPlaces && rule.Describes(tool, ToolAccess.Write, subjects))
            .Select(rule => new PermissionEvaluation(
                rule.Rule.Decision,
                ToolAccess.Write,
                $"The rule '{rule.Rule.Describe()}' describes '{change.Path}', which the call would change."));
    }

    private PermissionEvaluation evaluate(string tool, JsonElement arguments)
    {
        var access = ToolAccessCatalog.Classify(tool, arguments, workspaceChangingTools);
        var subjects = ToolAccessCatalog.SubjectsOf(tool, arguments, workspaceRoot);

        // What Git keeps about the repository includes programs that Git runs, so a file there is never written by a file tool.
        if (access == ToolAccess.Write && subjects.ArePaths && subjects.Values.Any(isRepositoryData))
        {
            return new(
                PermissionDecision.Deny,
                access,
                $"Files below a '{repositoryData}' directory are changed only by the Git tool.");
        }

        return decide(tool, access, subjects);
    }

    private PermissionEvaluation decide(string tool, ToolAccess access, ToolSubjects subjects)
    {
        var decisive = rules
            .Where(rule => rule.Describes(tool, access, subjects))
            .MaxBy(rule => rule.Rule.Decision);

        return decisive is null
            ? new(defaultOf(tool, access), access, $"The permission mode '{mode}' decides calls with {nameOf(access)} access that no rule describes.")
            : new(decisive.Rule.Decision, access, $"The rule '{decisive.Rule.Describe()}' describes the call.");
    }

    private PermissionDecision defaultOf(string tool, ToolAccess access) =>
        (mode, access) switch
        {
            (_, ToolAccess.Read or ToolAccess.State) => PermissionDecision.Allow,
            (PermissionMode.Autonomous, _) => PermissionDecision.Allow,
            (PermissionMode.ReadOnly, _) => PermissionDecision.Deny,
            (_, ToolAccess.Extension) => PermissionDecision.Allow,
            (PermissionMode.AcceptEdits, ToolAccess.Write) => PermissionDecision.Allow,
            (PermissionMode.Automatic, _) when ToolAccessCatalog.IsRoutine(tool) => PermissionDecision.Allow,
            _ => PermissionDecision.Ask
        };

    private static string nameOf(ToolAccess access) => access.ToString().ToLowerInvariant();

    // A file system of macOS overlooks characters without a width, such as a joiner, so a name with one of them is the name without it there.
    private static bool isRepositoryData(string path) =>
        path.
            Split('/').
            Select(name => string.Concat(name.Where(character => char.GetUnicodeCategory(character) != UnicodeCategory.Format))).
            Contains(repositoryData, StringComparer.OrdinalIgnoreCase);

    private sealed class CompiledRule(PermissionRule rule)
    {
        private readonly GlobPattern? tool = rule.Tool is null ? null : GlobPattern.ForText(rule.Tool);
        private readonly GlobPattern? path = rule.Pattern is null ? null : GlobPattern.ForPath(rule.Pattern);
        private readonly GlobPattern? text = rule.Pattern is null ? null : GlobPattern.ForText(rule.Pattern);

        public PermissionRule Rule => rule;

        /// <summary>
        /// Gets whether the rule restricts what its pattern describes. A rule without a pattern restricts calls, whatever they change.
        /// </summary>
        public bool RestrictsPlaces => path is not null && rule.Decision != PermissionDecision.Allow;

        public bool Describes(string toolName, ToolAccess access, ToolSubjects subjects)
        {
            if (tool is null ? rule.Access != access : !tool.IsMatch(toolName))
            {
                return false;
            }

            if (path is null)
            {
                return true;
            }

            var pattern = subjects.ArePaths ? path : text!;

            // A rule that allows has to describe everything that a call touches; a rule that restricts applies as soon as it describes a part of it.
            return subjects.Values.Count > 0
                && (rule.Decision == PermissionDecision.Allow
                    ? subjects.Values.All(pattern.IsMatch)
                    : subjects.Values.Any(pattern.IsMatch));
        }
    }
}
