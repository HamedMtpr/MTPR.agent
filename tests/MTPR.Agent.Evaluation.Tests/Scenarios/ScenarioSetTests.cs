using System.Xml.Linq;
using MTPR.Agent.Evaluation.Scenarios;
using MTPR.Agent.ProviderSimulator.Recordings;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Evaluation.Tests.Scenarios;

/// <summary>
/// The scenarios of the repository, as they are checked in.
/// </summary>
public sealed class ScenarioSetTests : UnitTest
{
    private static readonly ScenarioCatalog catalog = ScenarioCatalog.Load(ScenarioCatalog.Locate(null, AppContext.BaseDirectory));

    private static string repository => Path.GetFullPath(Path.Combine(catalog.Directory, "..", ".."));

    [Fact]
    public void Set_Should_CoverWhatTheValidationAsksFor()
    {
        catalog.Scenarios.Select(scenario => (scenario.Name, scenario.Title)).Should().Equal(
            ("add-feature", "A feature with its tests"),
            ("answer-question", "An answer without a change"),
            ("change-several-files", "A change in several files"),
            ("continued-task", "A task that is continued after a limit"),
            ("conversation-changes", "A conversation that changes the code twice"),
            ("conversation-questions", "A conversation of questions"),
            ("denied-call", "A call that the permissions deny"),
            ("fix-bug", "A bug fix"),
            ("generate-tests", "Test generation"),
            ("refactor", "A refactoring"),
            ("use-knowledge", "A task that needs the knowledge tools"),
            ("verify-modules", "A routine check of two modules"));
        catalog.SettingsFile.Should().NotBeNull("the scenarios share the settings of an agent that changes, builds and tests without asking");

        // What a user of the chat does: a question that builds on the answer before it, and a change that goes on with the change before it.
        catalog.Scenarios.Where(scenario => scenario.IsConversation).Select(scenario => (scenario.Name, scenario.Messages.Count)).Should().Equal(
            ("conversation-changes", 3),
            ("conversation-questions", 3));

        // The routine of the check of two modules can also be done without a model, by the workflow that the comparison of M17 measures.
        catalog.Scenarios.Where(scenario => scenario.Workflow is not null).Select(scenario => scenario.Name).Should().Equal("verify-modules");
    }

    [Fact]
    public void EveryScenario_Should_HaveASample_ThatIsAScriptOfAnswers()
    {
        var samples = Path.Combine(repository, "evaluation", "samples");

        Directory.GetFiles(samples).Select(Path.GetFileNameWithoutExtension).Should().BeEquivalentTo(catalog.Scenarios.Select(scenario => scenario.Name));

        foreach (var file in Directory.GetFiles(samples))
        {
            // A sample answers in order whatever is asked: it holds no request, so it says nothing about a model.
            var sample = Recording.Load(file);

            sample.Exchanges.Should().NotBeEmpty(file);
            sample.Exchanges.Should().OnlyContain(exchange => exchange.Added.Count == 0 && exchange.Answer!.Failure == null, file);
        }
    }

    [Fact]
    public void EveryScenario_Should_UseThePackagesOfThisRepository()
    {
        // A run takes its packages from the cache of the machine, which the build of this repository fills with exactly these versions.
        var versions = XDocument.Load(Path.Combine(repository, "Directory.Packages.props"))
            .Descendants("PackageVersion")
            .ToDictionary(package => package.Attribute("Include")!.Value, package => package.Attribute("Version")!.Value);
        var projects = Directory.GetFiles(catalog.Directory, "*.csproj", SearchOption.AllDirectories);

        projects.Should().HaveCount(26, "every scenario has a library and its tests, and the check of two modules has two of each");

        foreach (var project in projects)
        {
            foreach (var reference in XDocument.Load(project).Descendants("PackageReference"))
            {
                var name = reference.Attribute("Include")!.Value;

                versions.Should().ContainKey(name, project);
                reference.Attribute("Version")!.Value.Should().Be(versions[name], $"{project} references {name}");
            }
        }
    }
}
