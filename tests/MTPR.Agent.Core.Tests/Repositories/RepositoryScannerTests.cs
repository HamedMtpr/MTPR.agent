using MTPR.Agent.Core.Scanners;

namespace MTPR.Agent.Core.Tests.Repositories;

public sealed class RepositoryScannerTests : RepositoryTestBase
{
    [Fact]
    public void Scan_Should_SkipIgnoredDirectories_And_ReturnRelativePaths()
    {
        WriteFile("a.txt", "");
        WriteFile("src/b.cs", "");
        WriteFile("src/bin/c.dll", "");
        WriteFile("obj/d.cs", "");
        WriteFile(".git/config", "");

        var actual = new RepositoryScanner().Scan(Root);

        actual.Should().Equal("a.txt", "src/b.cs");
    }
}
