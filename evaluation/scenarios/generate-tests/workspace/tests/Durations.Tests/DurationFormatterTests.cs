using Xunit;

namespace Durations.Tests;

public class DurationFormatterTests
{
    [Fact]
    public void Format_Should_WriteSeconds() => Assert.Equal("45s", DurationFormatter.Format(TimeSpan.FromSeconds(45)));
}
