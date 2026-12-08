using MTPR.Agent.Core.Abstractions.Repositories;

namespace MTPR.Agent.Core.Tests.TestDoubles;

public sealed class StubRepositoryScanner(params string[] files) : IRepositoryScanner
{
    public List<string> Roots { get; } = [];

    public IReadOnlyList<string> Scan(string root)
    {
        Roots.Add(root);

        return files;
    }
}
