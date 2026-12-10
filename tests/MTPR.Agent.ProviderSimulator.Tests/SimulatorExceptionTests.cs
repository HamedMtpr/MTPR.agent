using Mtpr.TestUtilities;

namespace MTPR.Agent.ProviderSimulator.Tests;

public sealed class SimulatorExceptionTests : UnitTest
{
    [Fact]
    public void Exception_Should_KeepWhatCausedIt()
    {
        InvalidOperationException cause = new("cause");

        var actual = new SimulatorException(SimulatorProblem.Unreachable, "Nothing answers.", cause);

        actual.Problem.Should().Be(SimulatorProblem.Unreachable);
        actual.Message.Should().Be("Nothing answers.");
        actual.InnerException.Should().BeSameAs(cause);
        ((int)SimulatorProblem.Invalid, (int)SimulatorProblem.Refused, (int)SimulatorProblem.NotFound, (int)SimulatorProblem.Conflict, (int)SimulatorProblem.Unreachable)
            .Should().Be((400, 403, 404, 409, 503));
    }
}
