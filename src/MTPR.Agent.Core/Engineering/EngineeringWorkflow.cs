using MTPR.Agent.Core.Models.Engineering;

namespace MTPR.Agent.Core.Engineering;

/// <summary>
/// The workflow that the agent follows for each kind of engineering task, in addition to the coding workflow.
/// A workflow says how to work and which evidence the completion of the task needs.
/// </summary>
internal static class EngineeringWorkflow
{
    private const string feature =
        """
        Engineering workflow for a feature that spans several files:
        1. Find the place of the feature. describe_architecture and get_dependency_graph show the structure;
           find_symbols and search_code show the code that the feature touches.
        2. Plan the feature with update_plan as small steps in dependency order: what other code needs comes first.
           Every step leaves the code in a state that builds.
        3. Implement one step at a time with edit_file and write_file, together with its tests, and mark the step as done.
        4. Record what was decided and what remains with record_progress after every step.
        5. Completion needs every step of the plan to be done.
        """;

    private const string refactoring =
        """
        Engineering workflow for a refactoring. A refactoring changes the structure of the code and keeps its behavior:
        1. The tests passed before the first change. That run is the baseline, so do not change what the tests expect.
        2. Find every use of what you change with find_references and search_files before you change it.
        3. Change the structure in small steps with edit_file, move_file and delete_file, and build after every step.
        4. Run all tests after the last step. Completion needs them to pass and to be at least as many as in the baseline.
        """;

    private const string bugFix =
        """
        Engineering workflow for a bug:
        1. Reproduce the bug first. Write or find a test that fails because of it and run it with run_tests; a filter runs a single test.
           Completion needs a test that failed during the task and passes at the end.
        2. Find the cause, not only the place where the failure shows. Read the code on the path of the failing test,
           follow its uses with find_references, and read the history of the lines with git log and git blame.
        3. Record the cause with record_progress before you change the code.
        4. Fix the cause with the smallest change, keep the reproducing test, and run all tests.
        """;

    private const string regressionFix =
        """
        Engineering workflow for a regression, something that worked before:
        1. Reproduce it first with a test that fails, as for a bug.
           Completion needs a test that failed during the task and passes at the end.
        2. Find the change that broke it. git log lists the commits of the affected files, git show shows what a commit changed,
           git blame names the commit of a line, and git diff with a revision compares with a version that worked.
        3. Record the breaking change and the cause with record_progress.
        4. Fix the cause without undoing what the breaking change was made for, keep the reproducing test, and run all tests.
        """;

    private const string testGeneration =
        """
        Engineering workflow for test generation:
        1. The tests passed before the first change. That run is the baseline.
        2. Find what is not tested with find_untested_code. It lists the lines that the last test run did not execute.
        3. Write tests for behavior: one test per case, named after what it shows, in the style of the tests that exist.
           Do not change production code to make a test pass; report a defect that a new test finds.
        4. Run all tests. Completion needs more executed tests than in the baseline.
        """;

    private const string migration =
        """
        Engineering workflow for a migration:
        1. The tests passed before the first change. That run is the baseline.
        2. Take stock of what has to move with search_files, find_references and list_packages,
           and get the order of the projects from get_dependency_graph.
        3. Plan the migration with update_plan, one step per project or component, dependencies first.
        4. Migrate one step at a time, build and run the tests after each step, and record the progress with record_progress.
        5. Completion needs every step of the plan to be done and no test of the baseline to be lost.
        """;

    private const string dependencyUpgrade =
        """
        Engineering workflow for a dependency upgrade:
        1. The tests passed before the first change. That run is the baseline.
        2. List the packages and the files that define their versions with list_packages.
        3. Change a version with update_package, one package or one family of packages at a time, and build and run the tests after each change.
        4. When the new version breaks the build or a test, read the error, adapt the code, and record what changed with record_progress.
        5. Completion needs a version that was changed with update_package and no test of the baseline to be lost.
        """;

    private const string missingTools =
        "A tool that is not listed above is not available; use search_files and read_file instead.";

    /// <summary>
    /// Returns the name of a kind of task as it is written in a sentence, such as 'bug fix'.
    /// </summary>
    public static string NameOf(EngineeringTaskKind kind) =>
        kind switch
        {
            EngineeringTaskKind.Feature => "feature",
            EngineeringTaskKind.Refactoring => "refactoring",
            EngineeringTaskKind.BugFix => "bug fix",
            EngineeringTaskKind.RegressionFix => "regression fix",
            EngineeringTaskKind.TestGeneration => "test generation",
            EngineeringTaskKind.Migration => "migration",
            EngineeringTaskKind.DependencyUpgrade => "dependency upgrade",
            _ => "general"
        };

    /// <summary>
    /// Returns the workflow of a kind of task, or an empty string for a task without a workflow of its own.
    /// </summary>
    public static string Describe(EngineeringTaskKind kind)
    {
        var workflow = kind switch
        {
            EngineeringTaskKind.Feature => feature,
            EngineeringTaskKind.Refactoring => refactoring,
            EngineeringTaskKind.BugFix => bugFix,
            EngineeringTaskKind.RegressionFix => regressionFix,
            EngineeringTaskKind.TestGeneration => testGeneration,
            EngineeringTaskKind.Migration => migration,
            EngineeringTaskKind.DependencyUpgrade => dependencyUpgrade,
            _ => string.Empty
        };

        return workflow.Length == 0 ? workflow : $"{workflow}{Environment.NewLine}{missingTools}";
    }
}
