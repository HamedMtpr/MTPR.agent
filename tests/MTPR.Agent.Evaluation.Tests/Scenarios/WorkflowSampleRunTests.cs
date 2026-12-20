using MTPR.Agent.Core.Models.Agents;
using MTPR.Agent.Evaluation.CommandLine;
using MTPR.Agent.Evaluation.Results;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Evaluation.Tests.Scenarios;

/// <summary>
/// The workflow of a scenario of the repository, which does its routine without a model: it builds and tests two modules for real,
/// and tells the module whose tests pass from the module with a test that fails.
/// </summary>
[Trait("Category", "EndToEnd")]
public sealed class WorkflowSampleRunTests : ScenarioReplayTest
{
    [Fact]
    [Trait("Category", "RealDotnet")]
    public async Task VerifyModules_Should_ReportARealSuccessAndARealFailure_WithoutAProviderAndWithoutAModelCall()
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(Token);

        timeout.CancelAfter(TestTimeLimits.RealDotnet);

        var packages = Environment.GetEnvironmentVariable("NUGET_PACKAGES");
        var environment = EnvironmentOf(packages is null ? [] : [("NUGET_PACKAGES", packages)]) with { CurrentDirectory = AppContext.BaseDirectory };

        var actual = await RunAsync(environment, timeout.Token, ["run", "verify-modules", "--workflow", "--output", Runs]);

        actual.Code.Should().Be(EvaluationCommandLine.Succeeded, actual.Output + actual.Error);

        var result = ResultOf("run-1");

        result.Model.Should().Be(ModelDescription.OfWorkflow);
        result.Status.Should().Be(AgentStatus.Succeeded);
        result.Checks.Select(check => (check.Name, check.Passed)).Should().Equal(
            ("workflow", true),
            ("no model call", true),
            ("nothing was changed", true),
            ("the failing test of Stock is named, and Billing is reported", true),
            ("audit log", true));
        result.Summary.Should().StartWith("Billing: Succeeded. The module 'Billing' passed: 'tests/Billing.Tests/Billing.Tests.csproj' was built and its 3 test(s) passed.");
        result.Summary.Should().Contain("Stock: Failed. The module 'Stock' did not pass: run_tests of 'tests/Stock.Tests/Stock.Tests.csproj' ended as Failed.")
            .And.Contain("Stock.Tests.StockLedgerTests.Ship_Should_LeaveTheRest");
        result.Usage.ModelCalls.Should().Be(0);
        result.Usage.Cost.Should().Be(0m);
        result.Tools.Should().Equal(new ToolCount("build_project", 2, 0, 0), new ToolCount("run_tests", 2, 1, 0));
    }
}
