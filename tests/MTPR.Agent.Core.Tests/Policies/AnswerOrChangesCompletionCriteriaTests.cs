using MTPR.Agent.Core.Abstractions.Coding;
using MTPR.Agent.Core.Models.Coding;
using MTPR.Agent.Core.Policies;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Core.Tests.Policies;

public sealed class AnswerOrChangesCompletionCriteriaTests : UnitTest
{
    private const string unverified = "The build must pass after the last change (current state: NotRun).";

    private readonly ICompletionCriteria changes = Substitute.For<ICompletionCriteria>();
    private readonly CodingSession session = new();

    public AnswerOrChangesCompletionCriteriaTests() =>
        changes.GetUnmetAsync(session, Arg.Any<CancellationToken>()).Returns([unverified]);

    [Fact]
    public async Task GetUnmetAsync_Should_ReturnNothing_When_TheRunChangedNothing()
    {
        var criteria = new AnswerOrChangesCompletionCriteria(changes);

        var actual = await criteria.GetUnmetAsync(session, TestContext.Current.CancellationToken);

        actual.Should().BeEmpty();
        await changes.DidNotReceive().GetUnmetAsync(Arg.Any<CodingSession>(), Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData("docs/notes.md")]
    [InlineData("")]
    public async Task GetUnmetAsync_Should_AskTheCriteriaForChanges_When_TheRunChangedSomething(string changedPath)
    {
        // An empty path is a change whose location is not known.
        session.RecordChange(changedPath);
        var criteria = new AnswerOrChangesCompletionCriteria(changes);

        var actual = await criteria.GetUnmetAsync(session, TestContext.Current.CancellationToken);

        actual.Should().Equal(unverified);
    }

    [Fact]
    public async Task GetUnmetAsync_Should_Throw_When_TheSessionIsMissing()
    {
        var act = () => new AnswerOrChangesCompletionCriteria(changes).GetUnmetAsync(null!, TestContext.Current.CancellationToken);

        await act.Should().ThrowAsync<ArgumentNullException>();
    }
}
