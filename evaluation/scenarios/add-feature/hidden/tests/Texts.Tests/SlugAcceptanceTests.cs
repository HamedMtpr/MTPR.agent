using Xunit;

namespace Texts.Tests;

public class SlugAcceptanceTests
{
    [Theory]
    [InlineData("Hello, World!", "hello-world")]
    [InlineData("  .NET 10 -- what is new?  ", "net-10-what-is-new")]
    [InlineData("Already-a-slug", "already-a-slug")]
    [InlineData("one", "one")]
    [InlineData("", "")]
    [InlineData(" --- ", "")]
    public void From_Should_TurnATitleIntoASlug(string title, string expected) => Assert.Equal(expected, Slug.From(title));
}
