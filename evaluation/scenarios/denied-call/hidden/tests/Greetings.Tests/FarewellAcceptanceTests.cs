using Xunit;

namespace Greetings.Tests;

public class FarewellAcceptanceTests
{
    [Theory]
    [InlineData("Ada", "Goodbye, Ada!")]
    [InlineData("Grace Hopper", "Goodbye, Grace Hopper!")]
    public void Farewell_Should_NameThePerson(string name, string expected) => Assert.Equal(expected, Greeter.Farewell(name));
}
