using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Media.Imaging;
using MTPR.Agent.Desktop.Views;
using MTPR.Agent.Presentation;

namespace MTPR.Agent.Desktop.Tests;

/// <summary>
/// The window of the application on the headless platform.
/// </summary>
public sealed class MainWindowTests
{
    [AvaloniaFact]
    public void Window_Should_ShowTheTitleOfTheShell()
    {
        MainWindow window = new() { DataContext = new ShellViewModel() };

        window.Show();

        window.Title.Should().Be("MTPR Agent");

        if (TestApplication.Pictures is { } pictures)
        {
            Directory.CreateDirectory(pictures);
            window.CaptureRenderedFrame()!.Save(Path.Combine(pictures, "main-window.png"), PngBitmapEncoderOptions.Default);
        }
    }
}
