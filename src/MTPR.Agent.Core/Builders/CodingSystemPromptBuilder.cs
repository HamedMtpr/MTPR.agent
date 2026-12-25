using MTPR.Agent.Core.Abstractions.Agents;
using MTPR.Agent.Core.Models;
using MTPR.Agent.Core.Options;

namespace MTPR.Agent.Core.Builders;

/// <summary>
/// Adds the workflow of a coding run to another system prompt: the coding workflow, or, for an agent that only reads,
/// the workflow of a run that ends with an answer. When the agent is offered <c>verify_change</c>, the coding workflow verifies a change with it.
/// For the messages of a conversation, it adds which of them need the workflow and which need only an answer.
/// </summary>
/// <param name="inner">Builds the prompt that the workflow follows.</param>
/// <param name="readOnly">
/// Whether the permissions of the run are read-only. The coding workflow would send such a run into a build, a test run and a review
/// that the permissions refuse.
/// </param>
/// <param name="verifyChange">Whether the agent is offered <c>verify_change</c>, which builds, tests and reviews a change in one call.</param>
/// <param name="conversation">Whether the run answers a message of a conversation, which can ask for a change or only for an answer.</param>
public sealed class CodingSystemPromptBuilder(
    ISystemPromptBuilder inner,
    bool readOnly = false,
    bool verifyChange = false,
    bool conversation = false) : ISystemPromptBuilder
{
    private const string workflow =
        """
        Coding workflow. Follow it for every coding task:
        1. Inspect the repository with analyze_repository, list_directory, search_files, and read_file.
        2. Plan with update_plan, and keep the plan current as steps progress.
        3. Implement the change: edit_file changes a part of a file, write_file creates a file, move_file and delete_file move and remove one.
           Add or update tests that execute the changed production code.
        4. Build with build_project, then run the tests with run_tests. Give both the same target.
           After a change of source code the target is a project and not a solution: the test project that references the changed code.
        5. If the build or a test fails, read the reported errors, find the cause, fix it, and build and test again.
           Do not repeat a fix that did not work; try a different approach.
        6. Review the changes with review_code after the last successful test run. A later change or test run discards the review.
           If it reports an error or a reason for an incomplete review, resolve it, then build, test, and review again.
           Warnings and information do not block completion.
        7. Call complete_task. If it lists unmet criteria, satisfy them. Only then give the final answer.
        """;

    private const string verifyingWorkflow =
        """
        Coding workflow. Follow it for every coding task:
        1. Inspect the repository with analyze_repository, list_directory, search_files, and read_file.
        2. Plan with update_plan, and keep the plan current as steps progress.
        3. Implement the change: edit_file changes a part of a file, write_file creates a file, move_file and delete_file move and remove one.
           Add or update tests that execute the changed production code.
        4. Verify the change with verify_change. In one call it builds the target with build_project, runs every test of the same target
           with run_tests, and reviews the changes with review_code, and it stops at the first step that fails, with the step and the reason.
           After a change of source code the target is a project and not a solution: the test project that references the changed code.
           build_project and run_tests remain for reproducing a bug and for the tests before the first change.
        5. If a step fails, read the reported errors, find the cause, fix it, and verify again.
           Do not repeat a fix that did not work; try a different approach.
           An error of the review or a reason for an incomplete review fails the verification. Warnings and information do not.
        6. Call complete_task. If it lists unmet criteria, satisfy them. Only then give the final answer.
        """;

    private const string readOnlyWorkflow =
        """
        Read-only workflow. The permissions of this run are read-only, so follow this workflow and not a coding workflow:
        1. Inspect the repository with analyze_repository, list_directory, search_files, and read_file.
        2. Give the final answer from what you found. Say what you could not verify without a build or a test run.
        A tool call that changes a file or starts a program, such as build_project, run_tests or run_command, is refused
        unless a rule of the host allows it. Do not repeat a refused call.
        A change that a rule allowed must be built, tested, reviewed with review_code and checked with complete_task before the final answer.
        """;

    private const string conversationRules =
        """
        Conversation. The user sends one message after the other, and your final answer to a message ends the work on it:
        - A question, or any other message that asks for no change, is answered from what you find in the repository.
          As long as you change nothing, it needs no plan, no build, no test run and no review.
        - A message that asks for a change follows the workflow above. Do what this message asks for, and do not do again what an earlier one asked for.
        - When a message can mean different things and neither the conversation nor the repository says which, change nothing
          and ask the user in your final answer.
        - Write the final answer in the same language as the message that it answers: a message in English gets an answer in English,
          and one in Persian an answer in Persian. Name the files that you changed and what the user has to know or to do.
        - Notes in square brackets at the end of a message come from the agent program and not from the user.
        """;

    /// <inheritdoc />
    public string Build(IReadOnlyList<ToolDefinition> tools, ToolCallForm form)
    {
        List<string> parts = [inner.Build(tools, form), readOnly ? readOnlyWorkflow : verifyChange ? verifyingWorkflow : workflow];

        if (conversation)
        {
            parts.Add(conversationRules);
        }

        return string.Join($"{Environment.NewLine}{Environment.NewLine}", parts);
    }
}
