using System.Collections.Specialized;
using System.ComponentModel;
using Avalonia.Controls;
using Avalonia.Threading;
using MTPR.Agent.Presentation;

namespace MTPR.Agent.Desktop.Views;

/// <summary>
/// The view of a run: the task, what the run does, its requests for approval, and how it ended.
/// </summary>
public sealed partial class RunView : UserControl
{
    private RunViewModel? shown;

    /// <summary>
    /// Initializes the view.
    /// </summary>
    public RunView() => InitializeComponent();

    /// <summary>
    /// Keeps the newest line of the live display in sight.
    /// </summary>
    /// <param name="e">The change of what the view shows.</param>
    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);

        if (shown is not null)
        {
            shown.Events.CollectionChanged -= onEventsChanged;
            shown.PropertyChanged -= onRunChanged;
        }

        shown = DataContext as RunViewModel;

        if (shown is not null)
        {
            shown.Events.CollectionChanged += onEventsChanged;
            shown.PropertyChanged += onRunChanged;
        }
    }

    private void onEventsChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.Action == NotifyCollectionChangedAction.Add)
        {
            scrollToEnd();
        }
    }

    private void onRunChanged(object? sender, PropertyChangedEventArgs e)
    {
        // The outcome takes room from the live display when it appears.
        if (e.PropertyName == nameof(RunViewModel.Outcome))
        {
            scrollToEnd();
        }
    }

    // The line is brought into sight after the layout, in the room that the live display has then.
    private void scrollToEnd() =>
        Dispatcher.UIThread.Post(
            () =>
            {
                if (shown is { Events.Count: > 0 } run)
                {
                    Events.ScrollIntoView(run.Events.Count - 1);
                }
            },
            DispatcherPriority.Background);
}
