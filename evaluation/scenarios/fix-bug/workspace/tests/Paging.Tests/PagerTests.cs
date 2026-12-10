using Xunit;

namespace Paging.Tests;

public class PagerTests
{
    private static readonly IReadOnlyList<int> twenty = [.. Enumerable.Range(1, 20)];

    [Fact]
    public void PageCount_Should_BeTheNumberOfFullPages() =>
        Assert.Equal(2, new Pager<int>(twenty, 10).PageCount);

    [Fact]
    public void Page_Should_ReturnTheItemsOfThePage() =>
        Assert.Equal(Enumerable.Range(11, 10), new Pager<int>(twenty, 10).Page(2));

    [Fact]
    public void Page_Should_RejectANumberBehindTheLastPage() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new Pager<int>(twenty, 10).Page(3));
}
