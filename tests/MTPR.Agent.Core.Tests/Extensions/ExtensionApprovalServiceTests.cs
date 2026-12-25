using MTPR.Agent.Core.Extensions;
using MTPR.Agent.Core.Tests.TestDoubles;
using MTPR.Agent.Core.Tools;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Core.Tests.Extensions;

public sealed class ExtensionApprovalServiceTests : UnitTest
{
    private readonly RecordingApprovalService user = new();

    [Fact]
    public async Task RequestApprovalAsync_Should_NameTheExtension()
    {
        await create().RequestApprovalAsync("generate", "Write 3 files.", TestContext.Current.CancellationToken);

        user.Requests.Should().Equal(("generate", "Extension 'sample': Write 3 files."));
    }

    [Fact]
    public async Task RequestApprovalAsync_Should_NameTheExtension_AndShowItsChanges()
    {
        var change = FileChanges.Added("src/A.cs", "class A;\n");

        await create().RequestApprovalAsync("generate", "Write 1 file.", [change], TestContext.Current.CancellationToken);

        user.Requests.Should().Equal(("generate", "Extension 'sample': Write 1 file."));
        user.Changes.Should().ContainSingle().Which.Should().Equal(change);
    }

    private ExtensionApprovalService create() => new(user, "sample");
}
