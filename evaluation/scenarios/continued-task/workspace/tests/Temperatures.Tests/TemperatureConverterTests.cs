using Xunit;

namespace Temperatures.Tests;

public class TemperatureConverterTests
{
    [Fact]
    public void CelsiusToFahrenheit_Should_ConvertTheBoilingPoint() =>
        Assert.Equal(212, TemperatureConverter.CelsiusToFahrenheit(100), precision: 6);

    [Fact]
    public void FahrenheitToCelsius_Should_ConvertTheFreezingPoint() =>
        Assert.Equal(0, TemperatureConverter.FahrenheitToCelsius(32), precision: 6);
}
