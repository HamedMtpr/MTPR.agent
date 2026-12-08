using System.Text.Json;
using MTPR.Agent.Core.Models;
using MTPR.Agent.Core.Models.Coding;
using MTPR.Agent.Core.Tools;

namespace MTPR.Agent.Core.Tests.Tools;

public sealed class RecordProgressToolTests : WorkspaceTestBase
{
    private readonly CodingSession session = new();

    [Fact]
    public async Task ExecuteAsync_Should_ReplaceTheNotesOfTheSession()
    {
        session.SetProgressNotes("old");

        var actual = await execute("  The model is done.\nThe service remains.  ");

        actual.Should().Be(new ToolResult("call-1", ToolStatus.Succeeded, "Progress recorded (39 characters)."));
        session.ProgressNotes.Should().Be("The model is done.\nThe service remains.");
    }

    [Fact]
    public async Task ExecuteAsync_Should_KeepTheVerificationOfTheSession()
    {
        session.RecordBuild(true);
        session.RecordTests(true, 3);

        await execute("The cause is the rounding.");

        session.Build.Should().Be(VerificationState.Passed);
        session.Tests.Should().Be(VerificationState.Passed);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(4001)]
    public async Task ExecuteAsync_Should_Fail_AndKeepTheNotes_When_TextIsMissingOrTooLong(int length)
    {
        session.SetProgressNotes("kept");

        var actual = await execute(new string('x', length));

        actual.Should().Be(new ToolResult(
            "call-1",
            ToolStatus.Failed,
            "The notes need text of at most 4000 characters. Keep what matters for continuing the task."));
        session.ProgressNotes.Should().Be("kept");
    }

    [Fact]
    public async Task ExecuteAsync_Should_AcceptTheLongestNotes()
    {
        var actual = await execute(new string('x', 4000));

        actual.Status.Should().Be(ToolStatus.Succeeded);
        session.ProgressNotes.Should().HaveLength(4000);
    }

    [Fact]
    public void Definition_Should_RequireTheNotes()
    {
        var definition = new RecordProgressTool(session).Definition;

        definition.Name.Should().Be("record_progress");
        definition.ParametersSchema.GetProperty("required").EnumerateArray().Select(name => name.GetString()).Should().Equal("notes");
    }

    private Task<ToolResult> execute(string notes) =>
        new RecordProgressTool(session)
            .ExecuteAsync(CreateCall("record_progress", JsonSerializer.Serialize(new { notes })), TestContext.Current.CancellationToken);
}
