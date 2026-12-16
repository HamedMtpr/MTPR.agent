using Xunit;

namespace Paging.Tests;

public class PagerAcceptanceTests
{
    [Theory]
    [InlineData(21, 10, 3)]
    [InlineData(1, 10, 1)]
    [InlineData(0, 10, 0)]
    [InlineData(20, 10, 2)]
    [InlineData(9, 3, 3)]
    public void PageCount_Should_CountALastPageThatIsNotFull(int items, int pageSize, int expected) =>
        Assert.Equal(expected, pagerOf(items, pageSize).PageCount);

    [Fact]
    public void Page_Should_ReturnTheItemsOfALastPageThatIsNotFull() =>
        Assert.Equal([21], pagerOf(21, 10).Page(3));

    [Fact]
    public void Page_Should_RejectANumberBehindTheLastPage() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => pagerOf(21, 10).Page(4));

    private static Pager<int> pagerOf(int items, int pageSize) => new([.. Enumerable.Range(1, items)], pageSize);
}
