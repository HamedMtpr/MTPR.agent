using MTPR.Agent.Core.Models.Agents;
using MTPR.Agent.Core.Models.Engineering;
using MTPR.Agent.Evaluation.Checks;
using MTPR.Agent.Evaluation.Scenarios;

namespace MTPR.Agent.Evaluation.Tests.Scenarios;

public sealed class ScenarioCatalogTests : EvaluationTest
{
    private const string question = """
        {
          "title": "An answer without a change",
          "task": "What is the motto?",
          "checks": [ { "kind": "unchanged" } ]
        }
        """;

    [Fact]
    public void Load_Should_ReadEveryScenarioOfTheDirectory()
    {
        WriteScenario("b-question", question);
        WriteScenario(
            "a-fix",
            """
            {
              "title": "A bug fix",
              "task": [ "The last page is missing.", "Find the cause and fix it." ],
              "kind": "bug-fix",
              "target": "tests/App.Tests.csproj",
              "knowledge": false,
              "approve": false,
              "settings": { "maxIterations": 30 },
              "continuation": { "limits": { "maxModelCalls": 60 } },
              "checks": [
                { "kind": "tests", "name": "hidden tests", "overlay": "hidden", "target": "App.slnx", "expect": "fail", "minimumTests": 7 },
                { "name": "the pager", "kind": "file", "path": "src/Pager.cs", "exists": true, "contains": [ "PageCount" ], "lacks": [ "/ PageSize;" ] },
                { "kind": "unchanged", "paths": [ "deploy" ] },
                { "kind": "answer", "contains": [ "integer division" ] },
                { "kind": "denied", "tool": "write_file", "minimum": 2 }
              ]
            }
            """);
        Directory.CreateDirectory(PathOf("scenarios", "a-fix", "hidden"));
        Write("scenarios/settings.json", SharedSettings);

        var actual = ScenarioCatalog.Load(Scenarios);

        actual.Directory.Should().Be(Scenarios);
        actual.SettingsFile.Should().Be(PathOf("scenarios", "settings.json"));
        actual.Scenarios.Select(scenario => scenario.Name).Should().Equal("a-fix", "b-question");

        var fix = actual.Find("a-fix");

        fix.Directory.Should().Be(PathOf("scenarios", "a-fix"));
        fix.WorkspaceDirectory.Should().Be(PathOf("scenarios", "a-fix", "workspace"));
        fix.KnowledgeDirectory.Should().Be(PathOf("scenarios", "a-fix", "knowledge"));
        fix.Title.Should().Be("A bug fix");
        fix.Task.Should().Be("The last page is missing.\nFind the cause and fix it.");
        fix.Kind.Should().Be(EngineeringTaskKind.BugFix);
        fix.Target.Should().Be("tests/App.Tests.csproj");
        fix.Knowledge.Should().BeFalse();
        fix.Approve.Should().BeFalse();
        fix.Settings!.Value.GetProperty("maxIterations").GetInt32().Should().Be(30);
        fix.Continuation!.Value.GetProperty("limits").GetProperty("maxModelCalls").GetInt32().Should().Be(60);
        fix.Checks.Should().BeEquivalentTo(
            new ScenarioCheck[]
            {
                new TestsCheck { Name = "hidden tests", Overlay = "hidden", Target = "App.slnx", Expect = TestExpectation.Fail, MinimumTests = 7 },
                new FileCheck { Name = "the pager", Path = "src/Pager.cs", Contains = ["PageCount"], Lacks = ["/ PageSize;"] },
                new UnchangedCheck { Paths = ["deploy"] },
                new AnswerCheck { Contains = ["integer division"] },
                new DeniedCheck { Tool = "write_file", Minimum = 2 },
            },
            options => options.PreferringRuntimeMemberTypes().WithStrictOrdering());
        fix.Checks.Select(check => check.DisplayName).Should().Equal("hidden tests", "the pager", "unchanged deploy", "answer", "denied call");

        // What a scenario does not say has its default: a coding task with the knowledge of the workspace, whose user approves.
        var asked = actual.Find("b-question");

        asked.Task.Should().Be("What is the motto?");
        asked.Kind.Should().BeNull();
        asked.Target.Should().BeEmpty();
        asked.Knowledge.Should().BeTrue();
        asked.Approve.Should().BeTrue();
        asked.Settings.Should().BeNull();
        asked.Continuation.Should().BeNull();
        asked.Checks.Should().ContainSingle().Which.Should().BeOfType<UnchangedCheck>().Which.DisplayName.Should().Be("unchanged workspace");
    }

    [Fact]
    public void Load_Should_KnowNoSharedSettings_WhenTheDirectoryHasNone()
    {
        WriteScenario("question", question);

        ScenarioCatalog.Load(Scenarios).SettingsFile.Should().BeNull();
    }

    [Fact]
    public void Load_Should_ReadTheWorkflowOfAScenario_WithItsRuns()
    {
        WriteScenario(
            "modules",
            """
            {
              "title": "Two modules",
              "task": "Build and test the modules.",
              "checks": [ { "kind": "unchanged" } ],
              "workflow": {
                "name": "dotnet.verify-module",
                "runs": [ { "input": "Billing", "expect": "succeeded" }, { "input": "Stock", "expect": "failed" } ]
              }
            }
            """);
        WriteScenario("question", question);

        var actual = ScenarioCatalog.Load(Scenarios);

        actual.Find("modules").Workflow.Should().BeEquivalentTo(new ScenarioWorkflow
        {
            Name = "dotnet.verify-module",
            Runs = [new("Billing", AgentStatus.Succeeded), new("Stock", AgentStatus.Failed)],
        });
        actual.Find("question").Workflow.Should().BeNull("a scenario that only the agent does has no workflow");
    }

    [Fact]
    public void Load_Should_ReadTheMessagesOfAConversation()
    {
        WriteScenario(
            "talk",
            """
            {
              "title": "A question and what follows it",
              "task": [ "What is the motto?", "Do not change any file." ],
              "followUps": [ "Since when?", "And before?" ],
              "checks": [ { "kind": "answer", "message": 1, "contains": [ "curious" ] }, { "kind": "unchanged" } ]
            }
            """);
        WriteScenario("question", question);

        var actual = ScenarioCatalog.Load(Scenarios);
        var talk = actual.Find("talk");

        talk.IsConversation.Should().BeTrue();
        talk.FollowUps.Should().Equal("Since when?", "And before?");
        talk.Messages.Should().Equal("What is the motto?\nDo not change any file.", "Since when?", "And before?");
        talk.Checks[0].Should().BeEquivalentTo(new AnswerCheck { Message = 1, Contains = ["curious"] });

        // The user of any other scenario says one thing, its task.
        actual.Find("question").IsConversation.Should().BeFalse();
        actual.Find("question").Messages.Should().Equal("What is the motto?");
    }

    [Fact]
    public void Load_Should_NameEveryProblemOfAConversation()
    {
        WriteScenario(
            "careless",
            """
            {
              "title": "T",
              "task": "What is the motto?",
              "followUps": [ "Since when?", " " ],
              "checks": [
                { "kind": "answer", "message": 0, "contains": [ "curious" ] },
                { "kind": "answer", "name": "the last answer", "message": 4, "contains": [ "curious" ] },
                { "kind": "answer", "message": 3, "contains": [ "curious" ] }
              ]
            }
            """);
        WriteScenario(
            "task",
            """{ "title": "T", "task": "Do it.", "kind": "feature", "followUps": [ "Go on." ], "checks": [ { "kind": "unchanged" } ] }""");
        WriteScenario(
            "routine",
            """
            {
              "title": "T",
              "task": "Do it.",
              "followUps": [ "Go on." ],
              "checks": [ { "kind": "unchanged" } ],
              "workflow": { "name": "dotnet.verify-module", "runs": [ { "input": "Stock", "expect": "succeeded" } ] }
            }
            """);

        var load = () => ScenarioCatalog.Load(Scenarios);

        load.Should().Throw<EvaluationException>().Which.Message.ReplaceLineEndings("\n").Split('\n').Should().Equal(
            "The scenario 'careless' has a follow-up without a text.",
            "The scenario 'careless' has a check 'answer' that looks at message 0, and the user of the scenario sends 3.",
            "The scenario 'careless' has a check 'the last answer' that looks at message 4, and the user of the scenario sends 3.",
            "The scenario 'routine' has follow-ups beside a kind or a workflow: a conversation is neither an engineering task nor the routine of a workflow.",
            "The scenario 'task' has follow-ups beside a kind or a workflow: a conversation is neither an engineering task nor the routine of a workflow.");
    }

    [Fact]
    public void Load_Should_NameEveryProblemOfAWorkflow()
    {
        WriteScenario(
            "unknown",
            """{ "title": "T", "task": "Do it.", "checks": [ { "kind": "unchanged" } ], "workflow": { "name": "dotnet.format", "runs": [] } }""");
        WriteScenario(
            "careless",
            """
            {
              "title": "T",
              "task": "Do it.",
              "checks": [ { "kind": "unchanged" } ],
              "workflow": { "name": "dotnet.verify-module", "runs": [ { "input": " ", "expect": "succeeded" }, { "input": "Stock", "expect": "cancelled" } ] }
            }
            """);

        var load = () => ScenarioCatalog.Load(Scenarios);

        load.Should().Throw<EvaluationException>().Which.Message.ReplaceLineEndings("\n").Split('\n').Should().Equal(
            "The scenario 'careless' has a run of its workflow without an input.",
            "The scenario 'careless' expects a run of its workflow to end otherwise than as succeeded or as failed, which is all that a workflow tells.",
            "The scenario 'unknown' names the workflow 'dotnet.format', which does not exist. The workflows are 'dotnet.verify-module'.",
            "The scenario 'unknown' has a workflow without a run.");
    }

    [Fact]
    public void Load_Should_NameEveryProblemOfEveryScenario()
    {
        WriteScenario("good", question);
        WriteScenario("bad name", question);
        WriteScenario("empty", """{ "settings": 5 }""");
        Directory.Delete(PathOf("scenarios", "empty", "workspace"));
        WriteScenario(
            "continued",
            """
            {
              "title": "A task that is continued",
              "task": "Add Kelvin.",
              "continuation": [],
              "checks": [ { "kind": "answer" }, { "kind": "file", "name": "the converter" }, { "kind": "unchanged" } ]
            }
            """);
        WriteScenario("coding-continued", """{ "title": "T", "task": "Do it.", "continuation": {}, "checks": [ { "kind": "unchanged" } ] }""");
        WriteScenario("cut-off", """{ "title": """);
        WriteScenario("misspelled", """{ "tittle": "A title", "task": "Do it." }""");
        WriteScenario("unknown-check", """{ "title": "T", "task": "Do it.", "checks": [ { "kind": "magic" } ] }""");
        WriteScenario("kindless-check", """{ "title": "T", "task": "Do it.", "checks": [ { "path": "README.md" } ] }""");
        WriteScenario("nothing", "null");
        Directory.CreateDirectory(PathOf("scenarios", "undescribed", "workspace"));

        var load = () => ScenarioCatalog.Load(Scenarios);

        var problems = load.Should().Throw<EvaluationException>().Which.Message.ReplaceLineEndings("\n").Split('\n');

        problems.Where(problem => !problem.Contains("cannot be read", StringComparison.Ordinal)).Should().Equal(
            "The scenario 'bad name' has a name that cannot be used: a name consists of 1 to 64 letters, digits, hyphens and underscores, starting with a letter or a digit.",
            "The scenario 'coding-continued' names a continuation without a kind: only an engineering task is continued after a limit.",
            "The scenario 'continued' has settings that are not a JSON object.",
            "The scenario 'continued' names a continuation without a kind: only an engineering task is continued after a limit.",
            "The scenario 'continued' has a check 'answer' that names no text that the answer has to contain.",
            "The scenario 'continued' has a check 'the converter' that needs the path of a file, relative to the workspace.",
            "The scenario 'empty' has no title.",
            "The scenario 'empty' has no task.",
            "The scenario 'empty' has no directory 'workspace' with the repository that the agent works in.",
            "The scenario 'empty' has settings that are not a JSON object.",
            "The scenario 'empty' has no check. A scenario needs a check that does not rely on what the model says.");
        problems.Where(problem => problem.Contains("cannot be read", StringComparison.Ordinal)).Select(problem => problem[..problem.IndexOf(':')]).Should().Equal(
            "The scenario 'cut-off' cannot be read",
            "The scenario 'kindless-check' cannot be read",
            "The scenario 'misspelled' cannot be read",
            "The scenario 'nothing' cannot be read",
            "The scenario 'undescribed' cannot be read",
            "The scenario 'unknown-check' cannot be read");
        problems.Should().Contain("The scenario 'nothing' cannot be read: The file is empty.");
        problems.Should().Contain(problem => problem.StartsWith("The scenario 'misspelled' cannot be read: ") && problem.Contains("tittle"));
    }

    [Fact]
    public void Find_Should_NameTheScenarios_WhenTheNameIsNotKnown()
    {
        WriteScenario("question", question);
        WriteScenario("another", question);

        var find = () => ScenarioCatalog.Load(Scenarios).Find("questions");

        find.Should().Throw<EvaluationException>().WithMessage("The scenario 'questions' is not known. The scenarios are 'another', 'question'.");
    }

    [Fact]
    public void Locate_Should_UseTheDirectoryThatIsNamed()
    {
        Directory.CreateDirectory(Scenarios);

        ScenarioCatalog.Locate("scenarios", Root).Should().Be(Scenarios);
        ScenarioCatalog.Locate(Scenarios, Path.GetTempPath()).Should().Be(Scenarios);

        var locate = () => ScenarioCatalog.Locate("missing", Root);

        locate.Should().Throw<EvaluationException>().WithMessage($"The directory of the scenarios '{PathOf("missing")}' does not exist.");
    }

    [Fact]
    public void Locate_Should_FindTheScenariosOfTheRepository_FromADirectoryInsideOfIt()
    {
        var expected = PathOf("repository", "evaluation", "scenarios");
        var inside = PathOf("repository", "src", "App");

        Directory.CreateDirectory(expected);
        Directory.CreateDirectory(inside);

        ScenarioCatalog.Locate(null, inside).Should().Be(expected);
        ScenarioCatalog.Locate(null, PathOf("repository")).Should().Be(expected);
    }

    [Fact]
    public void Locate_Should_SayHowToNameTheDirectory_WhenNoneIsFound()
    {
        var locate = () => ScenarioCatalog.Locate(null, Root);

        locate.Should().Throw<EvaluationException>().WithMessage(
            $"No directory '{Path.Combine("evaluation", "scenarios")}' was found in '{Root}' or above it. Start the command inside the repository, or name the directory with the option --scenarios.");
    }
}
