using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using MTPR.Agent.Presentation.Chat;

namespace MTPR.Agent.Desktop.Views;

/// <summary>
/// The view of the chat: the conversation, the requests for approval below it, and the message that the user writes. The view keeps the end
/// of the conversation in sight while the agent works, unless the user reads something further up.
/// </summary>
public sealed partial class ChatView : UserControl
{
    // The layout rounds, so the end is reached a little before the last point of it.
    private const double nearEnd = 8;

    // The requests for approval take at most this share of the view, and leave the rest of it to the conversation and to the message.
    private const double largestShareOfApprovals = 0.55;

    private bool follows = true;

    /// <summary>
    /// Initializes the view.
    /// </summary>
    public ChatView()
    {
        InitializeComponent();

        // Whoever moves the conversation says whether the end of it shall stay in sight. When it grows, nobody moved it yet, and when it
        // shrinks, or gets more room, it is moved no further than to its end.
        Conversation.PropertyChanged += (_, change) =>
        {
            if (change.Property == ScrollViewer.OffsetProperty)
            {
                follows = isAtEnd();
            }
        };

        // The box would take the key as a new line, so it is asked for before the box gets it.
        Message.AddHandler(KeyDownEvent, onMessageKey, RoutingStrategies.Tunnel);
        Conversation.AddHandler(Button.ClickEvent, onOpened);
        AddHandler(GotFocusEvent, onFocused);
    }

    /// <summary>
    /// Leaves room for the conversation when a request for approval is long. The request scrolls then.
    /// </summary>
    /// <param name="e">The change of the size of the view.</param>
    protected override void OnSizeChanged(SizeChangedEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);

        base.OnSizeChanged(e);
        Approvals.MaxHeight = e.NewSize.Height * largestShareOfApprovals;
    }

    private double endOfConversation() => Math.Max(0, Conversation.Extent.Height - Conversation.Viewport.Height);

    private bool isAtEnd() => Conversation.Offset.Y >= endOfConversation() - nearEnd;

    // The scroll viewer has a method for this, after which it goes on to every new end by itself, also when the user opened something.
    private void moveToEnd() => Conversation.Offset = Conversation.Offset.WithY(endOfConversation());

    // The conversation was laid out: something was added to it, the room for it changed, or it was moved.
    private void onScrolled(object? sender, ScrollChangedEventArgs e)
    {
        if (follows)
        {
            moveToEnd();
        }

        ToEnd.IsVisible = !follows;
    }

    // What the user opens stays where it is, and what is below it moves down. Whether the end is in sight after that shows the next layout.
    private void onOpened(object? sender, RoutedEventArgs e)
    {
        follows = false;
        Dispatcher.UIThread.Post(
            () =>
            {
                follows = isAtEnd();
                ToEnd.IsVisible = !follows;
            },
            DispatcherPriority.Background);
    }

    // The keyboard can reach what is out of sight. What the user clicks is in sight already, and does not move.
    private static void onFocused(object? sender, FocusChangedEventArgs e)
    {
        if (e.NavigationMethod is NavigationMethod.Tab or NavigationMethod.Directional && e.Source is Control reached)
        {
            reached.BringIntoView();
        }
    }

    private void onMessageKey(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter || e.KeyModifiers.HasFlag(KeyModifiers.Shift))
        {
            return;
        }

        e.Handled = true;

        if (DataContext is ChatViewModel chat && chat.SendCommand.CanExecute(null))
        {
            chat.SendCommand.Execute(null);
            follow();
        }
    }

    private void onSend(object? sender, RoutedEventArgs e)
    {
        follow();
        Message.Focus();
    }

    private void onToEnd(object? sender, RoutedEventArgs e) => follow();

    private void follow()
    {
        follows = true;
        moveToEnd();
    }
}
