using MTPR.Agent.Client;
using MTPR.Agent.Presentation.Chat;
using MTPR.Agent.Presentation.Tests.TestDoubles;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Presentation.Tests.Chat;

public sealed class ApprovalViewModelTests : UnitTest
{
    private static readonly ChangeInfo change = new("src/Greeter.cs", "modified", 1, 1, "@@ -1 +1 @@\n-Hello\n+Good day\n");

    [Fact]
    public async Task Approval_Should_ShowWhatTheUserApproves_AndSendTheAnswer()
    {
        List<(string Id, bool Approved)> answers = [];
        ApprovalInfo asked = new("run-1-approval-1", "run-1", "write_file", "Replace the text of src/Greeter.cs.", Events.Moment, Events.Moment.AddMinutes(10)) { Changes = [change] };

        ApprovalViewModel approval = new(asked, (answered, approved) =>
        {
            answers.Add((answered.Id, approved));

            return Task.CompletedTask;
        });

        approval.Id.Should().Be("run-1-approval-1");
        approval.Run.Should().Be("run-1");
        approval.Title.Should().Be("The agent asks for your approval: Write file");
        approval.Details.Should().Be("Replace the text of src/Greeter.cs.");
        approval.Changes.Should().ContainSingle().Which.Lines.Should().HaveCount(3);
        approval.Waits.Should().Be($"Without an answer it counts as denied at {Wording.TimeOf(Events.Moment.AddMinutes(10))}.");

        await approval.ApproveCommand.ExecuteAsync(null);
        await approval.DenyCommand.ExecuteAsync(null);

        answers.Should().Equal(("run-1-approval-1", true), ("run-1-approval-1", false));
    }

    [Fact]
    public void Approval_Should_ShowOnlyTheNamesOfManyFiles_AndSayThatItWaitsAsLongAsTheRun()
    {
        ApprovalInfo asked = new("run-1-approval-1", "run-1", "run_command", "Run 'dotnet format'.", Events.Moment, ExpiresAt: null) { Changes = [.. Enumerable.Repeat(change, 6)] };

        ApprovalViewModel approval = new(asked, (_, _) => Task.CompletedTask);

        approval.Changes.Should().HaveCount(6).And.OnlyContain(shown => !shown.IsExpanded);
        approval.Waits.Should().Be("It waits for an answer until the run stops.");
    }
}
