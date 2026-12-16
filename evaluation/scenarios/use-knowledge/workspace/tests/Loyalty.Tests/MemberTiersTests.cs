using Xunit;

namespace Loyalty.Tests;

public class MemberTiersTests
{
    [Fact]
    public void All_Should_ListTheTiers_TheLowestFirst() => Assert.Equal(["basic", "silver", "gold"], MemberTiers.All);
}
