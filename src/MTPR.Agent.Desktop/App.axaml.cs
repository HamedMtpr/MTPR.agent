using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using MTPR.Agent.Desktop.Views;
using MTPR.Agent.Presentation;

namespace MTPR.Agent.Desktop;

/// <summary>
/// The desktop application.
/// </summary>
public sealed class App : Application
{
    /// <inheritdoc />
    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    /// <inheritdoc />
    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            desktop.MainWindow = new MainWindow { DataContext = new ShellViewModel() };
        }

        base.OnFrameworkInitializationCompleted();
    }
}
