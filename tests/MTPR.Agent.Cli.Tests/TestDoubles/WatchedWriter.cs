namespace MTPR.Agent.Cli.Tests.TestDoubles;

/// <summary>
/// Keeps what is written, and lets a test wait until a text was written.
/// </summary>
public sealed class WatchedWriter : StringWriter
{
    private readonly Lock gate = new();
    private readonly List<(string Text, TaskCompletionSource Seen)> watches = [];

    /// <summary>
    /// Waits until the text was written.
    /// </summary>
    public Task WaitForAsync(string text)
    {
        TaskCompletionSource seen = new(TaskCreationOptions.RunContinuationsAsynchronously);

        lock (gate)
        {
            watches.Add((text, seen));
        }

        check();

        return seen.Task.WaitAsync(TimeSpan.FromMinutes(2), TestContext.Current.CancellationToken);
    }

    public override void Write(char value)
    {
        lock (gate)
        {
            base.Write(value);
        }

        check();
    }

    public override void Write(string? value)
    {
        lock (gate)
        {
            base.Write(value);
        }

        check();
    }

    public override void WriteLine(string? value)
    {
        lock (gate)
        {
            base.WriteLine(value);
        }

        check();
    }

    public override string ToString()
    {
        lock (gate)
        {
            return base.ToString();
        }
    }

    private void check()
    {
        lock (gate)
        {
            var text = base.ToString();

            foreach (var watch in watches.Where(watch => text.Contains(watch.Text, StringComparison.Ordinal)).ToList())
            {
                watch.Seen.TrySetResult();
                watches.Remove(watch);
            }
        }
    }
}
