using Avalonia;

namespace MTPR.Agent.Desktop;

/// <summary>
/// The entry point of the desktop application.
/// </summary>
internal static class Program
{
    /// <summary>
    /// Runs the application until its window is closed.
    /// </summary>
    /// <param name="arguments">The arguments of the process.</param>
    /// <returns>The exit code of the process.</returns>
    [STAThread]
    public static int Main(string[] arguments) => BuildAvaloniaApp().StartWithClassicDesktopLifetime(arguments);

    /// <summary>
    /// Configures the application for the desktop of the machine.
    /// </summary>
    /// <returns>The builder of the application.</returns>
    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .WithInterFont()
            .LogToTrace();
}
