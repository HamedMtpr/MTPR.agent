using MTPR.Agent.Presentation.Tests.TestDoubles;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Presentation.Tests;

public sealed class RequestSequenceTests : UnitTest
{
    private readonly RequestSequence requests = new();

    // What was sent, the first request first. A run that is not started says why.
    private readonly List<string> sent = [];

    [Fact]
    public Task Requests_Should_BeSentOneAfterTheOther_AsTheUserAskedForThem() => UiThread.RunAsync(async () =>
    {
        TaskCompletionSource reading = new();
        TaskCompletionSource<string?> changing = new();

        var read = requests.ReadAsync(() =>
        {
            sent.Add("read");

            return reading.Task;
        });
        var change = requests.ChangeAsync(() =>
        {
            sent.Add("change");

            return changing.Task;
        });
        var run = startAsync();

        // Nothing is on its way before the first request, so that one is sent at once, and the others wait.
        sent.Should().Equal("read");

        reading.SetResult();
        await read;

        sent.Should().Equal("read", "change");

        changing.SetResult(null);

        (await change).Should().BeTrue();

        await run;

        sent.Should().Equal("read", "change", "run");
    });

    [Fact]
    public Task Run_Should_NotStart_WhenAChangeBeforeItIsRefused() => UiThread.RunAsync(async () =>
    {
        TaskCompletionSource<string?> answer = new();

        var refused = requests.ChangeAsync(() => answer.Task);
        var refusedAsWell = requests.ChangeAsync(() => Task.FromResult<string?>("Another reason."));
        var taken = requests.ChangeAsync(() => Task.FromResult<string?>(null));
        var run = startAsync();
        var next = startAsync();

        answer.SetResult("A reason.");
        await next;

        // A change that the service takes makes up for none that it refused. A refusal keeps one message back, and its user learns why.
        sent.Should().Equal("no run: A reason.", "run");
        run.IsCompletedSuccessfully.Should().BeTrue();
        (await refused).Should().BeFalse();
        (await refusedAsWell).Should().BeFalse();
        (await taken).Should().BeTrue();
    });

    [Fact]
    public Task Run_Should_Start_WhenTheRefusalWasThereToReadBefore() => UiThread.RunAsync(async () =>
    {
        await requests.ChangeAsync(() => Task.FromResult<string?>("A reason."));
        await startAsync();

        sent.Should().Equal("run");
    });

    [Fact]
    public Task Run_Should_NotStart_WhenNobodyKnowsWhatBecameOfAChangeBeforeIt() => UiThread.RunAsync(async () =>
    {
        TaskCompletionSource<string?> answer = new();

        var change = requests.ChangeAsync(() => answer.Task);
        var run = startAsync();
        var failed = () => change;

        answer.SetException(new InvalidOperationException("Something went wrong."));
        await run;

        sent.Should().Equal("no run: The change did not come to its end.");
        await failed.Should().ThrowAsync<InvalidOperationException>();
    });

    [Fact]
    public Task Requests_Should_BeSent_WhenTheOneBeforeThemFails() => UiThread.RunAsync(async () =>
    {
        TaskCompletionSource answer = new();

        var read = requests.ReadAsync(() => answer.Task);
        var run = startAsync();
        var failed = () => read;

        answer.SetException(new InvalidOperationException("Something went wrong."));
        await run;

        sent.Should().Equal("run");
        await failed.Should().ThrowAsync<InvalidOperationException>();
    });

    [Fact]
    public async Task Sequence_Should_NeedRequests()
    {
        var withoutReading = () => requests.ReadAsync(null!);
        var withoutChange = () => requests.ChangeAsync(null!);
        var withoutRun = () => requests.StartRunAsync(null!);

        await withoutReading.Should().ThrowAsync<ArgumentNullException>();
        await withoutChange.Should().ThrowAsync<ArgumentNullException>();
        await withoutRun.Should().ThrowAsync<ArgumentNullException>();
    }

    private Task startAsync() =>
        requests.StartRunAsync(refusal =>
        {
            sent.Add(refusal is null ? "run" : $"no run: {refusal}");

            return Task.CompletedTask;
        });
}
