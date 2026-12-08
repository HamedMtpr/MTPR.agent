using MTPR.Agent.Core.Engineering;
using MTPR.Agent.Core.Models.Engineering;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Core.Tests.Engineering;

public sealed class EngineeringWorkflowTests : UnitTest
{
    [Theory]
    [InlineData(EngineeringTaskKind.Feature, "Engineering workflow for a feature", "update_plan", "every step of the plan")]
    [InlineData(EngineeringTaskKind.Refactoring, "Engineering workflow for a refactoring", "find_references", "at least as many as in the baseline")]
    [InlineData(EngineeringTaskKind.BugFix, "Engineering workflow for a bug", "run_tests", "failed during the task and passes at the end")]
    [InlineData(EngineeringTaskKind.RegressionFix, "Engineering workflow for a regression", "git blame", "failed during the task and passes at the end")]
    [InlineData(EngineeringTaskKind.TestGeneration, "Engineering workflow for test generation", "find_untested_code", "more executed tests")]
    [InlineData(EngineeringTaskKind.Migration, "Engineering workflow for a migration", "get_dependency_graph", "no test of the baseline")]
    [InlineData(EngineeringTaskKind.DependencyUpgrade, "Engineering workflow for a dependency upgrade", "update_package", "changed with update_package")]
    public void Describe_Should_NameTheStepsTheToolsAndTheEvidenceOfTheKind(
        EngineeringTaskKind kind,
        string heading,
        string tool,
        string evidence)
    {
        var actual = EngineeringWorkflow.Describe(kind);

        actual.Should().StartWith(heading).And.Contain(tool).And.Contain(evidence);
        actual.Should().EndWith("A tool that is not listed above is not available; use search_files and read_file instead.");
    }

    [Theory]
    [InlineData(EngineeringTaskKind.General)]
    [InlineData((EngineeringTaskKind)99)]
    public void Describe_Should_ReturnNothing_When_KindHasNoWorkflowOfItsOwn(EngineeringTaskKind kind)
    {
        EngineeringWorkflow.Describe(kind).Should().BeEmpty();
    }

    [Theory]
    [InlineData(EngineeringTaskKind.General, "general")]
    [InlineData(EngineeringTaskKind.Feature, "feature")]
    [InlineData(EngineeringTaskKind.Refactoring, "refactoring")]
    [InlineData(EngineeringTaskKind.BugFix, "bug fix")]
    [InlineData(EngineeringTaskKind.RegressionFix, "regression fix")]
    [InlineData(EngineeringTaskKind.TestGeneration, "test generation")]
    [InlineData(EngineeringTaskKind.Migration, "migration")]
    [InlineData(EngineeringTaskKind.DependencyUpgrade, "dependency upgrade")]
    public void NameOf_Should_NameTheKindAsItIsWrittenInASentence(EngineeringTaskKind kind, string expected)
    {
        EngineeringWorkflow.NameOf(kind).Should().Be(expected);
    }

    [Fact]
    public void NameOf_Should_GiveEveryKindANameOfItsOwn()
    {
        var names = Enum.GetValues<EngineeringTaskKind>().Select(EngineeringWorkflow.NameOf).ToList();

        names.Should().OnlyHaveUniqueItems();
    }

    [Fact]
    public void Describe_Should_HaveAWorkflowForEveryKindButTheGeneralOne()
    {
        var withoutWorkflow = Enum.GetValues<EngineeringTaskKind>().Where(kind => EngineeringWorkflow.Describe(kind).Length == 0);

        withoutWorkflow.Should().Equal(EngineeringTaskKind.General);
    }
}
