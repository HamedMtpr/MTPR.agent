using System.Text.Json;
using MTPR.Agent.Core.Executors;
using MTPR.Agent.Core.Factories;
using MTPR.Agent.Core.Loggers;
using MTPR.Agent.Core.Models;
using MTPR.Agent.Core.Models.Agents;
using MTPR.Agent.Core.Options;
using MTPR.Agent.Core.Policies;
using MTPR.Agent.Core.Tests.TestDoubles;
using MTPR.Agent.Core.Validators;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Core.Tests.Knowledge;

/// <summary>
/// Measures how well the search finds the answer to a question in a fixed workspace.
/// Every question is labelled with the section or the declaration that answers it. The questions are worded as a user asks them:
/// they use other forms of the words than the answers do, and they name an action where the code names what performs it.
/// The measure is the place of the answer in the results: every answer must be among the first results that the model looks at,
/// and most answers must be the first result.
/// </summary>
public sealed partial class RetrievalQualityTests : IntegrationTest, IDisposable
{
    private const int answersShownToTheModel = 3;
    private const double requiredShareOfFirstPlaces = 0.8;

    private readonly string root = Path.Combine(Path.GetTempPath(), "mtpr-retrieval-" + Guid.NewGuid().ToString("N"));

    public RetrievalQualityTests()
    {
        createCorpus();
    }

    public void Dispose()
    {
        Directory.Delete(root, recursive: true);
    }

    [Fact]
    public async Task SearchDocumentation_FindsTheSectionThatAnswersAQuestion()
    {
        var places = await measureAsync("search_documentation", documentationQuestions);

        assertQuality(places);
    }

    [Fact]
    public async Task SearchCode_FindsTheDeclarationThatADescriptionMeans()
    {
        var places = await measureAsync("search_code", codeQuestions);

        assertQuality(places);
    }

    [Fact]
    public async Task RetrievalForATask_AddsTheSectionsThatAnswerIt_ToTheInstructionsOfTheRun()
    {
        var knowledge = WorkspaceKnowledgeFactory.Create(
            root,
            new KnowledgeOptions(retrieveKnowledgeForTask: true, maxRetrievedSections: answersShownToTheModel),
            new NullAgentLogger());

        foreach (var (question, answer) in documentationQuestions)
        {
            var context = await knowledge.ContextBuilder.BuildAsync(new AgentTask(question), TestContext.Current.CancellationToken);

            context.Should().Contain($"## Documentation: {titleOf(answer)}", $"the instructions for '{question}' need the section that answers it");
        }
    }

    // 'docs/payments.md:5: Payments > Refunds' is shown to the model as 'docs/payments.md > Payments > Refunds' in the instructions.
    private static string titleOf(string answer)
    {
        var parts = answer.Split(": ", 2);

        return $"{parts[0][..parts[0].LastIndexOf(':')]} > {parts[1]}";
    }

    private static void assertQuality(IReadOnlyList<(string Question, int Place)> places)
    {
        var report = string.Join(Environment.NewLine, places.Select(entry => $"{entry.Place}: {entry.Question}"));
        var firstPlaces = places.Count(entry => entry.Place == 1) / (double)places.Count;

        places.Should().OnlyContain(
            entry => entry.Place >= 1 && entry.Place <= answersShownToTheModel,
            $"every answer must be among the first {answersShownToTheModel} results; the places were:{Environment.NewLine}{report}");
        firstPlaces.Should().BeGreaterThanOrEqualTo(
            requiredShareOfFirstPlaces,
            $"most answers must be the first result; the places were:{Environment.NewLine}{report}");
    }

    /// <returns>The place of the answer in the results of every question; 0 when the answer was not found.</returns>
    private async Task<IReadOnlyList<(string Question, int Place)>> measureAsync(string tool, IReadOnlyList<(string Question, string Answer)> questions)
    {
        var knowledge = WorkspaceKnowledgeFactory.Create(root, new KnowledgeOptions(), new NullAgentLogger());
        var executor = new ToolExecutor(
            AgentToolRegistryFactory.Create(
                root,
                new StubCommandRunner(),
                new CommandAllowListPolicy(["git"]),
                new StubApprovalService(approved: true),
                knowledge: knowledge),
            new JsonSchemaValidator());
        List<(string Question, int Place)> places = [];

        foreach (var (question, answer) in questions)
        {
            var result = await executor.ExecuteAsync(
                new ToolCall("call-1", tool, JsonElement.Parse(JsonSerializer.Serialize(new { query = question }))),
                TestContext.Current.CancellationToken);

            result.Status.Should().Be(ToolStatus.Succeeded, result.Content);

            // The first line of a result names its place in the workspace; the lines of its text never start with a path of the corpus.
            var results = result.Content
                .ReplaceLineEndings("\n")
                .Split('\n')
                .Where(line => line.StartsWith("docs/", StringComparison.Ordinal) || line.StartsWith("src/", StringComparison.Ordinal) || line.StartsWith("tests/", StringComparison.Ordinal))
                .ToList();

            places.Add((question, results.FindIndex(line => line.StartsWith(answer, StringComparison.Ordinal)) + 1));
        }

        return places;
    }
}
