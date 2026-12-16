namespace Temperatures;

/// <summary>
/// Converts temperatures between scales.
/// </summary>
public static class TemperatureConverter
{
    /// <summary>
    /// Converts degrees Celsius to degrees Fahrenheit.
    /// </summary>
    public static double CelsiusToFahrenheit(double celsius) => celsius * 9 / 5 + 32;

    /// <summary>
    /// Converts degrees Fahrenheit to degrees Celsius.
    /// </summary>
    public static double FahrenheitToCelsius(double fahrenheit) => (fahrenheit - 32) * 5 / 9;
}
