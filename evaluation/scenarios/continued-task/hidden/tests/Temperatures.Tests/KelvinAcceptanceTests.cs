using Xunit;

namespace Temperatures.Tests;

public class KelvinAcceptanceTests
{
    [Fact]
    public void CelsiusToKelvin_Should_ConvertTheFreezingPoint() =>
        Assert.Equal(273.15, TemperatureConverter.CelsiusToKelvin(0), precision: 6);

    [Fact]
    public void KelvinToCelsius_Should_ConvertAbsoluteZero() =>
        Assert.Equal(-273.15, TemperatureConverter.KelvinToCelsius(0), precision: 6);

    [Fact]
    public void FahrenheitToKelvin_Should_ConvertTheFreezingPoint() =>
        Assert.Equal(273.15, TemperatureConverter.FahrenheitToKelvin(32), precision: 6);

    [Fact]
    public void KelvinToFahrenheit_Should_ConvertTheFreezingPoint() =>
        Assert.Equal(32, TemperatureConverter.KelvinToFahrenheit(273.15), precision: 6);

    [Fact]
    public void CelsiusToKelvin_Should_RefuseATemperatureBelowAbsoluteZero() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => TemperatureConverter.CelsiusToKelvin(-300));

    [Fact]
    public void KelvinToCelsius_Should_RefuseATemperatureBelowAbsoluteZero() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => TemperatureConverter.KelvinToCelsius(-1));

    [Fact]
    public void FahrenheitToKelvin_Should_RefuseATemperatureBelowAbsoluteZero() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => TemperatureConverter.FahrenheitToKelvin(-500));

    [Fact]
    public void KelvinToFahrenheit_Should_RefuseATemperatureBelowAbsoluteZero() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => TemperatureConverter.KelvinToFahrenheit(-1));

    [Fact]
    public void CelsiusToFahrenheit_Should_RefuseATemperatureBelowAbsoluteZero() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => TemperatureConverter.CelsiusToFahrenheit(-300));

    [Fact]
    public void FahrenheitToCelsius_Should_RefuseATemperatureBelowAbsoluteZero() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => TemperatureConverter.FahrenheitToCelsius(-500));
}
