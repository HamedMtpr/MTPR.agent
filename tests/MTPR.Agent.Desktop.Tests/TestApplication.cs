using Avalonia;
using Avalonia.Headless;
using MTPR.Agent.Desktop.Tests;

[assembly: AvaloniaTestApplication(typeof(TestApplication))]

// The windows of all tests live on the one thread of the user interface, so one test works with it at a time.
[assembly: CollectionBehavior(DisableTestParallelization = true)]

namespace MTPR.Agent.Desktop.Tests;

/// <summary>
/// The application of the tests: the desktop application on the headless platform, which needs no display.
/// </summary>
public static class TestApplication
{
    /// <summary>
    /// The environment variable that names a directory for pictures of the windows. With it the windows are drawn as on a display.
    /// </summary>
    public const string PicturesVariable = "MTPR_DESKTOP_PICTURES";

    /// <summary>
    /// Gets the directory of the pictures, or <see langword="null"/> when none are taken.
    /// </summary>
    public static string? Pictures => Environment.GetEnvironmentVariable(PicturesVariable) is { Length: > 0 } directory ? directory : null;

    public static AppBuilder BuildAvaloniaApp()
    {
        var builder = AppBuilder.Configure<App>();

        return Pictures is null
            ? builder.UseHeadless(new AvaloniaHeadlessPlatformOptions())
            : builder.UseSkia().UseHarfBuzz().WithInterFont().UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false });
    }
}
