using MTPR.Agent.Core.Tests.Tools;

namespace MTPR.Agent.Core.Tests.Repositories;

public abstract class RepositoryTestBase : WorkspaceTestBase
{
    protected void WriteFile(string relative, string content)
    {
        var path = PathOf(relative);

        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content);
    }
}
