using System.Collections.Concurrent;

namespace MTPR.Agent.Cli.Tests.TestDoubles;

/// <summary>
/// Gives the lines that a test hands it, and waits for the next one as a console waits for the user.
/// </summary>
public sealed class BlockingReader : TextReader
{
    private readonly BlockingCollection<string?> lines = [];

    public void Give(string? line) => lines.Add(line);

    public override string? ReadLine() => lines.Take();

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            lines.Dispose();
        }

        base.Dispose(disposing);
    }
}
