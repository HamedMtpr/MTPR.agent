namespace MTPR.Agent.Service.Tests.TestDoubles;

/// <summary>
/// Keeps what is written, and lets a test wait for the first line, which the service writes once it listens.
/// </summary>
public sealed class LineWriter : StringWriter
{
    private readonly TaskCompletionSource<string> first = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public Task<string> FirstLine => first.Task;

    public override void WriteLine(string? value)
    {
        base.WriteLine(value);
        first.TrySetResult(value ?? string.Empty);
    }
}
