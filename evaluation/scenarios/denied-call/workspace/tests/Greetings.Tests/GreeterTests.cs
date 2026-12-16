using Xunit;

namespace Greetings.Tests;

public class GreeterTests
{
    [Fact]
    public void Greet_Should_NameThePerson() => Assert.Equal("Hello, Ada!", Greeter.Greet("Ada"));
}
